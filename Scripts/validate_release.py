#!/usr/bin/env python3
"""Validate Sandevistan source/config synchronization and Thunderstore ZIP layout."""

import argparse
import json
import re
import sys
import struct
import zipfile
from pathlib import Path
import xml.etree.ElementTree as ET

EXPECTED_VERSION = "3.4.0"
EXPECTED_GUID = "com.sadevgod.sandevistan"
TEMPLATE_NAME = f"{EXPECTED_GUID}.cfg"
OLD_TEMPLATE_NAME = "com.example.ultrakill.sandevistan.cfg"
AUDIO_NAMES = (
    "sandevistan_start.wav",
    "sandevistan_active.wav",
    "sandevistan_end.wav",
    "cyberpsichosis.wav",
)
ROOT_PACKAGE_FILES = (
    "manifest.json",
    "icon.png",
    "README.md",
    "CHANGELOG.md",
    "THIRD_PARTY.md",
)
EXPECTED_ZIP_FILES = frozenset(
    ROOT_PACKAGE_FILES
    + tuple(
        f"plugins/Sandevistan/{name}" for name in ("Sandevistan.dll",) + AUDIO_NAMES
    )
)


class ReleaseValidationError(Exception):
    pass


def require(condition, message):
    if not condition:
        raise ReleaseValidationError(message)


def read_text(path):
    return path.read_text(encoding="utf-8")


def validate_wav_payload(data, label):
    """Reject Git LFS pointer stubs and malformed/non-supported WAV payloads."""
    require(
        not data.startswith(b"version https://git-lfs.github.com/spec/v1"),
        f"{label} is a Git LFS pointer, not audio. Run `git lfs pull` before building or packaging.",
    )
    require(
        len(data) >= 44 and data[:4] == b"RIFF" and data[8:12] == b"WAVE",
        f"{label} is not a valid RIFF/WAVE file.",
    )

    audio_format = None
    channels = 0
    sample_rate = 0
    bits_per_sample = 0
    has_data = False
    offset = 12
    while offset + 8 <= len(data):
        chunk_id = data[offset : offset + 4]
        chunk_size = struct.unpack_from("<I", data, offset + 4)[0]
        chunk_start = offset + 8
        require(
            chunk_start + chunk_size <= len(data),
            f"{label} contains a truncated WAV chunk.",
        )
        if chunk_id == b"fmt ":
            require(chunk_size >= 16, f"{label} has a truncated WAV format chunk.")
            audio_format, channels, sample_rate, _, block_align, bits_per_sample = (
                struct.unpack_from("<HHIIHH", data, chunk_start)
            )
            if audio_format == 0xFFFE and chunk_size >= 40:
                audio_format = struct.unpack_from("<H", data, chunk_start + 24)[0]
            expected_align = channels * (bits_per_sample // 8)
            require(
                block_align == expected_align,
                f"{label} has an inconsistent WAV block alignment.",
            )
        elif chunk_id == b"data":
            has_data = chunk_size > 0
        offset = chunk_start + chunk_size + (chunk_size & 1)

    supported_pcm = audio_format == 1 and bits_per_sample in (8, 16, 24, 32)
    supported_float = audio_format == 3 and bits_per_sample == 32
    require(
        (supported_pcm or supported_float)
        and 1 <= channels <= 8
        and 8000 <= sample_rate <= 384000
        and has_data,
        f"{label} uses an unsupported or incomplete WAV format.",
    )


def parse_config_template(path):
    """Return [(section, key)] metadata for the generated BepInEx config template."""
    entries = {}
    section = None
    setting_type = None
    acceptable_range = None
    comment_default = None

    for raw_line in read_text(path).splitlines():
        line = raw_line.strip()
        if not line:
            continue
        if line.startswith("[") and line.endswith("]"):
            section = line[1:-1]
            setting_type = None
            acceptable_range = None
            comment_default = None
            continue
        if line.startswith("# Setting type:"):
            setting_type = line.split(":", 1)[1].strip()
            continue
        if line.startswith("# Default value:"):
            comment_default = line.split(":", 1)[1].strip()
            continue
        if line.startswith("# Acceptable value range: From "):
            match = re.search(r"From\s+([-\d.]+)\s+to\s+([-\d.]+)", line)
            acceptable_range = tuple(map(float, match.groups())) if match else None
            continue
        if line.startswith("#") or "=" not in line or section is None:
            continue

        key, value = (part.strip() for part in line.split("=", 1))
        entries[(section, key)] = {
            "value": value,
            "type": setting_type,
            "range": acceptable_range,
            "comment_default": comment_default,
        }
        setting_type = None
        acceptable_range = None
        comment_default = None

    return entries


def parse_config_bindings(plugin):
    """Read the BepInEx Bind calls without depending on hard-coded entry counts."""
    pattern = re.compile(
        r"(?P<variable>\w+)\s*=\s*SandevistanConfig\.Bind<(?P<type>\w+)>\("
        r'\s*"(?P<section>[^"]+)"\s*,\s*"(?P<key>[^"]+)"\s*,'
        r"\s*(?P<default>[^,\r\n]+)(?P<tail>.*?)\);",
        re.DOTALL,
    )
    bindings = {}
    variables = {}

    for match in pattern.finditer(plugin):
        variable = match.group("variable")
        setting_type = match.group("type")
        section = match.group("section")
        key = match.group("key")
        default = match.group("default").strip()
        range_match = re.search(
            r"AcceptableValueRange<[^>]+>\(([-\d.]+)f?,\s*([-\d.]+)f?\)",
            match.group("tail"),
        )
        acceptable_range = (
            tuple(map(float, range_match.groups())) if range_match else None
        )
        record = {
            "variable": variable,
            "type": setting_type,
            "section": section,
            "key": key,
            "default": default,
            "range": acceptable_range,
        }
        definition = (section, key)
        require(
            definition not in bindings, f"Duplicate BepInEx binding: {section}.{key}."
        )
        require(
            variable not in variables,
            f"Duplicate BepInEx binding variable: {variable}.",
        )
        bindings[definition] = record
        variables[variable] = record

    return bindings, variables


def normalize_binding_default(setting_type, value):
    value = value.strip()
    if setting_type == "string":
        return json.loads(value)
    if setting_type == "bool":
        return value.lower()
    if setting_type == "KeyCode":
        return value.split(".")[-1]
    if setting_type in ("float", "int"):
        return float(value.rstrip("f"))
    raise ReleaseValidationError(f"Unsupported BepInEx setting type: {setting_type}.")


def split_call_arguments(source, opening_parenthesis):
    """Split a C# invocation's arguments while respecting nested expressions and strings."""
    arguments = []
    current = []
    stack = []
    quote = None
    escaped = False

    for character in source[opening_parenthesis + 1 :]:
        if quote is not None:
            current.append(character)
            if escaped:
                escaped = False
            elif character == "\\":
                escaped = True
            elif character == quote:
                quote = None
            continue

        if character in ('"', "'"):
            quote = character
            current.append(character)
        elif character in "([{":
            stack.append(character)
            current.append(character)
        elif character in ")]}":
            if character == ")" and not stack:
                arguments.append("".join(current).strip())
                return arguments
            require(
                bool(stack), "Malformed C# invocation while parsing Thorn settings."
            )
            stack.pop()
            current.append(character)
        elif character == "," and not stack:
            arguments.append("".join(current).strip())
            current = []
        else:
            current.append(character)

    raise ReleaseValidationError("Unterminated Register invocation in Thorn settings.")


def normalize_thorn_default(expression):
    expression = expression.strip()
    if expression.startswith("ParseColor("):
        match = re.search(r'"([^"]+)"', expression)
        require(
            match is not None, f"Could not parse Thorn color default: {expression}."
        )
        return match.group(1)
    if expression.startswith("SandevistanVisualPreset.") or expression.startswith(
        "KeyCode."
    ):
        return expression.rsplit(".", 1)[1]
    if expression.startswith('"'):
        return json.loads(expression)
    if expression.lower() in ("true", "false"):
        return expression.lower()
    try:
        return float(expression.rstrip("f"))
    except ValueError:
        return expression


def validate_source(root):
    plugin_path = root / "source/UltrakillSandevistan/SandevistanPlugin.cs"
    manifest_path = root / "manifest.json"
    project_path = root / "source/Sandevistan.csproj"
    settings_path = root / "source/UltrakillSandevistan/SandevistanSettingsModule.cs"
    template_path = root / "source/UltrakillSandevistan" / TEMPLATE_NAME

    plugin = read_text(plugin_path)
    for partial_path in sorted(
        path
        for path in plugin_path.parent.glob("SandevistanPlugin*.cs")
        if path != plugin_path
    ):
        plugin += "\n" + read_text(partial_path)
    manifest = json.loads(read_text(manifest_path))
    project = read_text(project_path)
    ET.parse(project_path)

    attribute_match = re.search(
        r'\[BepInPlugin\("([^"]+)",\s*"Sandevistan",\s*"([^"]+)"\)\]', plugin
    )
    require(attribute_match is not None, "BepInPlugin attribute was not found.")
    require(
        attribute_match.groups() == (EXPECTED_GUID, EXPECTED_VERSION),
        "BepInPlugin must use "
        f"{EXPECTED_GUID} and {EXPECTED_VERSION}; found {attribute_match.groups()}.",
    )

    for constant, expected in (
        ("PluginGuid", EXPECTED_GUID),
        ("PluginVersion", EXPECTED_VERSION),
    ):
        match = re.search(rf'{constant}\s*=\s*"([^"]+)"', plugin)
        require(match is not None, f"{constant} was not found.")
        require(
            match.group(1) == expected,
            f"{constant} must be {expected}; found {match.group(1)}.",
        )

    require(
        manifest.get("version_number") == EXPECTED_VERSION,
        f"manifest.json version_number must be {EXPECTED_VERSION}.",
    )
    require(template_path.is_file(), f"Missing configuration template: {template_path}")
    require(
        not (template_path.parent / OLD_TEMPLATE_NAME).exists(),
        f"Old configuration template still exists: {OLD_TEMPLATE_NAME}",
    )
    require(
        TEMPLATE_NAME in project,
        "The project does not reference the new configuration template.",
    )
    require(
        OLD_TEMPLATE_NAME not in project,
        "The project still references the old configuration template.",
    )
    require(
        "EmbeddedResource" not in project, "Audio must remain external to the assembly."
    )

    changelog = read_text(root / "CHANGELOG.md")
    require(
        f"## {EXPECTED_VERSION} " in changelog,
        f"CHANGELOG.md lacks a {EXPECTED_VERSION} entry.",
    )

    template = read_text(template_path)
    require(
        "Linear scale relative to the player: 1 = same size, 2 = double, 3 = triple."
        in template,
        "Template AfterimageScale description is not the required linear text.",
    )
    require(
        "AfterimageScale = 1" in template,
        "Template AfterimageScale default must remain 1.",
    )

    settings = read_text(settings_path)
    setting_keys_match = re.search(r"SettingKeys\s*=\s*\{(.*?)\};", settings, re.DOTALL)
    require(setting_keys_match is not None, "Thorn SettingKeys array was not found.")
    setting_keys = re.findall(r'"([^"]+)"', setting_keys_match.group(1))
    require(
        len(setting_keys) == len(set(setting_keys)),
        "Thorn SettingKeys contains duplicates.",
    )

    registered_keys = re.findall(r'\bRegister\("([^"]+)"', settings)
    require(
        len(registered_keys) == len(set(registered_keys)),
        "Thorn registers a setting more than once.",
    )
    require(
        set(registered_keys) == set(setting_keys),
        "Thorn SettingKeys and registered controls do not match.",
    )

    bind_entries, bind_variables = parse_config_bindings(plugin)
    template_entries = parse_config_template(template_path)

    lifetime_key = ("Trail", "AfterimageLifetime")
    lifetime_binding = bind_entries.get(lifetime_key)
    lifetime_template = template_entries.get(lifetime_key)
    require(
        lifetime_binding is not None
        and lifetime_binding["type"] == "float"
        and float(lifetime_binding["default"].rstrip("f")) == 1.2
        and lifetime_binding["range"] == (0.08, 2.0),
        "AfterimageLifetime must default to 1.2 seconds and allow 0.08–2 seconds in BepInEx.",
    )
    require(
        lifetime_template is not None
        and float(lifetime_template["value"]) == 1.2
        and lifetime_template["range"] == (0.08, 2.0),
        "The config template AfterimageLifetime default/range is out of sync.",
    )
    count_binding = bind_entries.get(("Trail", "AfterimageCount"))
    require(
        count_binding is not None
        and count_binding["type"] == "int"
        and int(count_binding["default"]) == 96
        and count_binding["range"] == (1.0, 150.0),
        "AfterimageCount must default to 96 and allow 1–150 snapshots.",
    )

    # Thorn uses shorter display identifiers for several BepInEx entries.
    thorn_config_keys = {
        "ToggleKey": ("Controls", "ToggleKey"),
        "VisualsEnabled": ("Visuals", "Enabled"),
        "AfterimagesEnabled": ("Trail", "Enabled"),
        "WorldEffectsEnabled": ("Visuals", "WorldEffects"),
        "TemporalFilterEnabled": ("Visuals", "TemporalFilterEnabled"),
        "EnemyWorldRatio": ("Time", "EnemyWorldRatio"),
        "PlayerSpeedRatio": ("Time", "PlayerSpeedRatio"),
        "CapacitySeconds": ("Energy", "CapacitySeconds"),
        "RechargeSeconds": ("Energy", "RechargeSeconds"),
        "SampleInterval": ("Trail", "SampleInterval"),
        "AfterimageLifetime": ("Trail", "AfterimageLifetime"),
        "AfterimageCount": ("Trail", "AfterimageCount"),
        "AfterimageSpacing": ("Trail", "AfterimageSpacing"),
        "AfterimageOpacity": ("Trail", "AfterimageOpacity"),
        "TrailIntensity": ("Trail", "Intensity"),
        "FadeExponent": ("Trail", "FadeExponent"),
        "AfterimageFadeDistance": ("Trail", "AfterimageFadeDistance"),
        "AfterimageOffsetX": ("Trail", "AfterimageOffsetX"),
        "AfterimageOffsetY": ("Trail", "AfterimageOffsetY"),
        "AfterimageOffsetZ": ("Trail", "AfterimageOffsetZ"),
        "AfterimagePitch": ("Trail", "AfterimagePitch"),
        "AfterimageYaw": ("Trail", "AfterimageYaw"),
        "AfterimageRoll": ("Trail", "AfterimageRoll"),
        "AfterimageScale": ("Trail", "AfterimageScale"),
        "TrailColor1": ("Trail", "Color1"),
        "TrailColor2": ("Trail", "Color2"),
        "TrailColor3": ("Trail", "Color3"),
        "TrailColor4": ("Trail", "Color4"),
        "TrailColor5": ("Trail", "Color5"),
        "TrailColor6": ("Trail", "Color6"),
        "VisualPreset": ("Trail", "VisualPreset"),
        "SfxVolume": ("Audio", "Volume"),
        "ActivationFlashIntensity": ("Visuals", "ActivationFlashIntensity"),
        "CameraFov": ("Camera", "SandevistanFov"),
        "VisualQuality": ("Performance", "Quality"),
        "TemporalFilterStrength": ("Visuals", "TemporalFilterStrength"),
        "CameraClearance": ("Camera", "AfterimageCameraClearance"),
        "TemporalFilterColor": ("Visuals", "TemporalFilterColor"),
        "WorldAmbientColor": ("Visuals", "WorldAmbientColor"),
        "ActivationFlashColor": ("Visuals", "ActivationFlashColor"),
        "GlitchChromaticAberration": ("Visuals", "GlitchChromaticAberration"),
        "ChromaticAberrationIntensity": ("Visuals", "ChromaticAberrationIntensity"),
        "ScreenTearIntensity": ("Visuals", "ScreenTearIntensity"),
        "AfterimageTrailMultiplier": ("Visuals", "AfterimageTrailMultiplier"),
        "DebugLog": ("Debug", "DebugLog"),
    }
    require(
        set(thorn_config_keys) == set(setting_keys),
        "Thorn-to-BepInEx key map does not cover every registered control exactly once.",
    )

    register_calls = []
    for call in re.finditer(r"(?<![\w])Register\s*\(", settings):
        arguments = split_call_arguments(settings, call.end() - 1)
        if arguments and arguments[0].startswith('"'):
            register_calls.append(arguments)
    require(
        len(register_calls) == len(setting_keys),
        "Could not parse every Thorn Register invocation.",
    )
    for arguments in register_calls:
        thorn_key = json.loads(arguments[0])
        definition = thorn_config_keys[thorn_key]
        binding = bind_entries.get(definition)
        require(
            binding is not None, f"Thorn control {thorn_key} has no BepInEx binding."
        )
        thorn_default = normalize_thorn_default(arguments[3])
        bep_default = normalize_binding_default(binding["type"], binding["default"])
        if isinstance(thorn_default, (int, float)) and isinstance(
            bep_default, (int, float)
        ):
            defaults_match = float(thorn_default) == float(bep_default)
        else:
            defaults_match = thorn_default == bep_default
        require(
            defaults_match,
            f"Thorn default mismatch for {thorn_key}: {thorn_default!r} != {bep_default!r}.",
        )

        if len(arguments) >= 7:
            try:
                thorn_range = (
                    float(arguments[4].rstrip("f")),
                    float(arguments[5].rstrip("f")),
                )
            except ValueError as exception:
                raise ReleaseValidationError(
                    f"Could not parse Thorn range for {thorn_key}."
                ) from exception
            require(
                thorn_range == binding["range"],
                f"Thorn numeric range mismatch for {thorn_key}: {thorn_range} != {binding['range']}.",
            )

    require(
        set(bind_entries) == set(template_entries),
        "BepInEx Bind calls and the config template have different section/key pairs. "
        f"Missing from template: {sorted(set(bind_entries) - set(template_entries))}; "
        f"extra in template: {sorted(set(template_entries) - set(bind_entries))}.",
    )

    config_type_names = {
        "KeyCode": "KeyCode",
        "bool": "Boolean",
        "float": "Single",
        "int": "Int32",
        "string": "String",
    }
    for definition, binding in bind_entries.items():
        template_entry = template_entries[definition]
        require(
            template_entry["type"] == config_type_names[binding["type"]],
            f"Config template type mismatch for {definition[0]}.{definition[1]}.",
        )
        expected_default = normalize_binding_default(
            binding["type"], binding["default"]
        )
        template_default = template_entry["value"]
        if binding["type"] in ("float", "int"):
            actual_default = float(template_default)
        elif binding["type"] == "bool":
            actual_default = template_default.lower()
        else:
            actual_default = template_default
        require(
            actual_default == expected_default,
            f"Config template default mismatch for {definition[0]}.{definition[1]}.",
        )
        require(
            template_entry["range"] == binding["range"],
            f"Config template acceptable range mismatch for {definition[0]}.{definition[1]}.",
        )
        comment_default = template_entry.get("comment_default")
        if comment_default is not None:
            try:
                if binding["type"] in ("float", "int"):
                    comment_matches = float(comment_default) == float(template_default)
                elif binding["type"] == "bool":
                    comment_matches = (
                        comment_default.lower() == template_default.lower()
                    )
                else:
                    comment_matches = comment_default == template_default
            except ValueError:
                comment_matches = False
            require(
                comment_matches,
                f"Config template '# Default value:' comment mismatch for "
                f"{definition[0]}.{definition[1]}: comment says {comment_default}, "
                f"value is {template_default}.",
            )

    tracked_pairs = re.findall(r'TrackConfigEntry\("([^"]+)"\s*,\s*(\w+)', plugin)
    tracked_keys = [key for key, _ in tracked_pairs]
    tracked_variables = [variable for _, variable in tracked_pairs]
    require(
        len(tracked_keys) == len(set(tracked_keys)),
        "TrackConfigEntry contains duplicate keys.",
    )
    require(
        len(tracked_variables) == len(set(tracked_variables)),
        "A BepInEx entry is tracked more than once.",
    )
    require(
        set(tracked_variables).issubset(bind_variables),
        "TrackConfigEntry references a variable that has no BepInEx Bind call.",
    )
    intentionally_untracked = {
        "_configMenuKey",
        "_cyberFxIntensity",
        "_screenDistortion",
        "_hallucinationBonus",
        "_maxHallucinations",
    }
    untracked_variables = set(bind_variables) - set(tracked_variables)
    require(
        untracked_variables == intentionally_untracked,
        f"Unexpected untracked BepInEx entries: {sorted(untracked_variables)}.",
    )

    get_config_body = plugin.split("internal static object GetConfigValue", 1)[1].split(
        "internal static void ApplyThornSetting", 1
    )[0]
    apply_thorn_body = plugin.split("internal static void ApplyThornSetting", 1)[
        1
    ].split("private static Color ParseColor", 1)[0]
    set_setting_body = settings.split("private void SetSetting", 1)[1]
    for key in tracked_keys:
        require(
            f'"{key}" =>' in get_config_body, f"GetConfigValue does not expose {key}."
        )
        require(
            f'case "{key}":' in apply_thorn_body,
            f"ApplyThornSetting does not handle {key}.",
        )
        require(
            f'case "{key}":' in set_setting_body,
            f"SetSetting does not handle tracked setting {key}.",
        )
    for key in setting_keys:
        require(
            key in tracked_keys,
            f"Thorn control {key} is not synchronized from BepInEx.",
        )

    # The in-game slider ranges must match the plugin's AcceptableValueRange metadata.
    menu_range_body = (
        read_text(root / "source/UltrakillSandevistan/SandevistanConfigMenu.cs")
        .split("private static void GetRange", 1)[1]
        .split("private float Slider", 1)[0]
    )
    menu_ranges = {
        (section, key): (float(minimum), float(maximum))
        for section, key, minimum, maximum in re.findall(
            r'case "([^"]+)\.([^"]+)": min = ([-\d.]+)f; max = ([-\d.]+)f;',
            menu_range_body,
        )
    }
    for definition, binding in bind_entries.items():
        if binding["type"] in ("float", "int"):
            require(
                binding["range"] is not None,
                f"Numeric BepInEx entry lacks a range: {definition}.",
            )
            require(
                menu_ranges.get(definition) == binding["range"],
                f"In-game menu range mismatch for {definition[0]}.{definition[1]}.",
            )

    require(
        "Range = Tuple.Create(min, max)" in settings
        and "Range = Tuple.Create((float)min, (float)max)" in settings,
        "Thorn numeric controls are not exposing their declared ranges.",
    )
    require(
        "return found.Count > 0 ? found[0].section : _section;"
        in read_text(root / "source/UltrakillSandevistan/SandevistanConfigMenu.cs"),
        "Config search preview must receive the matching section name.",
    )
    require(
        "Setting<SandevistanVisualPreset> VisualPreset" in settings
        and 'TrackConfigEntry("VisualPreset", _visualPreset, ApplySelectedVisualPreset)'
        in plugin
        and "Enum.IsDefined(typeof(SandevistanVisualPreset), preset)" in settings,
        "Visual preset controls are not using a validated enum and dedicated callback.",
    )
    require(
        "private bool _isSyncingFromConfig;" in settings
        and "if (!_isSyncingFromConfig)" in settings
        and "SetSettingValue(key, value);" in settings
        and "previousSyncState" in settings
        and "_isSyncingFromConfig = previousSyncState;" in settings,
        "Thorn config synchronization can echo values back as user edits.",
    )
    require(
        "SyncAllFromSandevistanConfig();" in settings,
        "Thorn settings do not pull current config values when the module is discovered late.",
    )
    visual_settings_body = plugin.split("private void ApplyVisualSettings()", 1)[
        1
    ].split("/// <summary>\n\t/// Applies a full visual preset profile.", 1)[0]
    require(
        "ApplyVisualPreset(" not in visual_settings_body,
        "Manual visual edits would be overwritten by reapplying the preset.",
    )
    require(
        "TrySetFromString(section, targetKey, value)" in plugin
        and "oldScale * oldScale / 9f" in plugin
        and "com.example.ultrakill.sandevistan.cfg" in plugin
        and "HasExistingConfigValues(SandevistanConfig.FilePath)" in plugin,
        "Legacy config migration is missing or no longer converts the old scale.",
    )
    require(
        "0.2f, 0f, 1f, visuals" in settings and "0.15f, 0f, 1f, visuals" in settings,
        "Thorn chromatic/screen-tear defaults do not match the BepInEx defaults.",
    )

    enemy_afterimage = read_text(
        root / "source/UltrakillSandevistan/SandevistanEnemyAfterimage.cs"
    )
    config_menu = read_text(
        root / "source/UltrakillSandevistan/SandevistanConfigMenu.cs"
    )
    config_preview = read_text(
        root / "source/UltrakillSandevistan/SandevistanConfigPreview.cs"
    )
    require(
        plugin.count("Mathf.Clamp(_fadeDuration.Value, 0.08f, 2f)") >= 2
        and "Mathf.Clamp(_maxGhosts.Value, 1, 150)" in plugin
        and "Mathf.Clamp(maxGhosts, 1, 150)" in plugin
        and "Mathf.Max(requestedInterval, lifetime / maxGhosts)" in plugin,
        "Player afterimage lifetime or pool limits do not support the configured 2-second/150-snapshot maximum.",
    )
    require(
        'case "Trail.AfterimageLifetime": min = 0.08f; max = 2f; return;' in config_menu
        and 'AfterimageLifetime = Register("AfterimageLifetime", "Lifetime", "How long each afterimage remains visible.", 1.2f, 0.08f, 2f, trail);'
        in settings
        and 'float lifetime = SandevistanConfig.Get("Trail", "AfterimageLifetime", 1.2f);'
        in config_preview,
        "AfterimageLifetime UI, Thorn, or preview defaults are out of sync.",
    )
    require(
        "internal float Lifetime = 1.2f;" in enemy_afterimage
        and "internal int SnapshotCount = 96;" in enemy_afterimage
        and "snapshotsForLifetime" in enemy_afterimage
        and "Mathf.Min(configuredSnapshots, snapshotsForLifetime), 4, 64"
        in enemy_afterimage,
        "Enemy afterimage snapshot pools are not bounded against the configured lifetime.",
    )
    require(
        'Path.Combine(directoryName, "assets", fileName)' in plugin
        and "IsGitLfsPointer(data)" in plugin
        and 'Encoding.ASCII.GetString(data, 8, 4) != "WAVE"' in plugin,
        "Audio loader must resolve both supported paths and reject non-audio LFS pointers.",
    )

    require(
        "com.sadevgod.sandevistan.settings" in settings,
        "Thorn module ID does not use the new GUID.",
    )
    require(
        "1 = same size, 2 = double size, 3 = triple size" in settings,
        "Thorn AfterimageScale description is not the required linear text.",
    )
    for color in ("#FFF45E", "#3DFF6E", "#17C8FF", "#B44BFF", "#3CE87C", "#0B2E1E"):
        require(
            color in settings,
            f"Thorn defaults are not aligned with plugin color {color}.",
        )

    for key in (
        "EnemySandevistanEnabled",
        "EnemySandevistanChance",
        "CyberpsychosisEnabled",
        "CyberpsychosisChance",
        "CyberpsychosisPlayerSpeed",
        "CyberpsychosisDurationSeconds",
        "CyberpsychosisKillOnEmpty",
        "CyberpsychosisLockoutSeconds",
        "CoinRedirectDelaySeconds",
    ):
        require(f'case "{key}":' in settings, f"SetSetting does not handle {key}.")

    power_shell_build = read_text(root / "build.ps1")
    require(
        "UnityEngine.AIModule.dll" in power_shell_build,
        "build.ps1 lacks UnityEngine.AIModule.dll.",
    )

    require(
        (root / "README.thunderstore.md").is_file(),
        "Missing player-facing Thunderstore README: README.thunderstore.md",
    )
    for name in ROOT_PACKAGE_FILES:
        require((root / name).is_file(), f"Missing package document/asset: {name}")
    for name in AUDIO_NAMES:
        audio_path = root / "assets" / name
        require(audio_path.is_file(), f"Missing runtime audio: assets/{name}")
        validate_wav_payload(audio_path.read_bytes(), f"assets/{name}")

    print(
        f"[OK] Source metadata: {EXPECTED_GUID} {EXPECTED_VERSION}; "
        f"{len(bind_entries)} BepInEx entries, {len(setting_keys)} Thorn controls, "
        f"template {TEMPLATE_NAME} synchronized"
    )


def validate_zip(zip_path):
    require(zip_path.is_file(), f"Package does not exist: {zip_path}")
    with zipfile.ZipFile(zip_path) as archive:
        names = archive.namelist()
        require(len(names) == len(set(names)), "ZIP contains duplicate file names.")
        actual = frozenset(names)

        for name in names:
            normalized = name.replace("\\", "/").lower()
            require(
                not normalized.endswith((".pdb", ".deps.json", ".cfg")),
                f"Forbidden build/configuration artifact in ZIP: {name}",
            )

        missing = sorted(EXPECTED_ZIP_FILES - actual)
        extra = sorted(actual - EXPECTED_ZIP_FILES)
        require(not missing, f"ZIP is missing required files: {missing}")
        require(not extra, f"ZIP contains unexpected files: {extra}")
        require(archive.testzip() is None, "ZIP CRC validation failed.")
        for name in AUDIO_NAMES:
            packaged_audio = f"plugins/Sandevistan/{name}"
            validate_wav_payload(archive.read(packaged_audio), packaged_audio)

    print(f"[OK] Thunderstore layout: {zip_path} ({len(EXPECTED_ZIP_FILES)} files)")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--root", type=Path, default=Path(__file__).resolve().parent.parent
    )
    parser.add_argument(
        "--zip", type=Path, help="Validate only the specified Thunderstore ZIP."
    )
    args = parser.parse_args()

    try:
        if args.zip:
            validate_zip(args.zip.resolve())
        else:
            validate_source(args.root.resolve())
    except (
        ReleaseValidationError,
        FileNotFoundError,
        json.JSONDecodeError,
        ET.ParseError,
        zipfile.BadZipFile,
    ) as error:
        print(f"[ERROR] {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
