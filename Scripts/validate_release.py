#!/usr/bin/env python3
"""Validate Sandevistan 2.38.1 source metadata and Thunderstore ZIP layout."""

import argparse
import json
import re
import sys
import zipfile
from pathlib import Path
import xml.etree.ElementTree as ET

EXPECTED_VERSION = "3.1.0"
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


def validate_source(root):
    plugin_path = root / "source/UltrakillSandevistan/SandevistanPlugin.cs"
    manifest_path = root / "manifest.json"
    project_path = root / "source/Sandevistan.csproj"
    settings_path = root / "source/UltrakillSandevistan/SandevistanSettingsModule.cs"
    template_path = root / "source/UltrakillSandevistan" / TEMPLATE_NAME

    plugin = read_text(plugin_path)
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
        "1 = same size as the player, 2 = double size, 3 = triple size" in template,
        "Template AfterimageScale description is not the required linear text.",
    )
    require(
        "AfterimageScale = 1" in template,
        "Template AfterimageScale default must remain 1.",
    )

    settings = read_text(settings_path)
    setting_keys_match = re.search(r"SettingKeys\s*=\s*\{(.*?)\};", settings, re.DOTALL)
    require(setting_keys_match is not None, "Thorn SettingKeys array was not found.")
    require(
        len(re.findall(r'"[^"]+"', setting_keys_match.group(1))) == 37,
        "Thorn must expose exactly 37 settings.",
    )
    require(
        len(re.findall(r'TrackConfigEntry\("', plugin)) == 48,
        "The plugin must track exactly 48 BepInEx entries.",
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
        "CyberpsychosisPlayerSpeedRatio",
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
        require(
            (root / "assets" / name).is_file(), f"Missing runtime audio: assets/{name}"
        )

    print(
        f"[OK] Source metadata: {EXPECTED_GUID} {EXPECTED_VERSION}; template {TEMPLATE_NAME}"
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
