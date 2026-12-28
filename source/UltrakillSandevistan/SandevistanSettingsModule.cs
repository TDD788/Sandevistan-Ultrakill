using System;
using ThornClient.Core;
using ThornClient.Core.ConfigurableElements;
using UnityEngine;

namespace UltrakillSandevistan;

public enum SandevistanVisualPreset
{
    Minima,
    Media,
    Alta,
    EdgeRunners
}

/// <summary>
/// Presents the Sandevistan BepInEx settings inside Thorn and keeps both configuration systems synchronized.
/// The in-game menu edits the same BepInEx ConfigEntry values used by the plugin.
/// </summary>
public sealed class SandevistanSettingsModule : Module
{
    private static readonly string[] SettingKeys =
    {
        "ToggleKey", "VisualsEnabled", "AfterimagesEnabled", "WorldEffectsEnabled", "TemporalFilterEnabled",
        "EnemyWorldRatio", "PlayerSpeedRatio", "CapacitySeconds", "RechargeSeconds",
        "SampleInterval", "AfterimageLifetime", "AfterimageCount", "AfterimageSpacing", "AfterimageOpacity",
        "TrailIntensity", "FadeExponent", "AfterimageFadeDistance", "AfterimageOffsetX", "AfterimageOffsetY", "AfterimageOffsetZ",
        "AfterimagePitch", "AfterimageYaw", "AfterimageRoll", "AfterimageScale",
        "TrailColor1", "TrailColor2", "TrailColor3", "TrailColor4", "TrailColor5", "TrailColor6",
        "VisualPreset",
        "SfxVolume", "ActivationFlashIntensity", "CameraFov", "VisualQuality", "TemporalFilterStrength",
        "CameraClearance", "TemporalFilterColor", "WorldAmbientColor", "ActivationFlashColor",
        "GlitchChromaticAberration", "ChromaticAberrationIntensity", "ScreenTearIntensity", "AfterimageTrailMultiplier",
        "DebugLog"
    };

    public static SandevistanSettingsModule Instance { get; private set; }

    // Config -> Thorn updates must not be sent back as user edits. In particular,
    // syncing VisualPreset must never apply a preset over custom visual values.
    private bool _isSyncingFromConfig;

    public Setting<KeyCode> ToggleKey { get; }
    public Setting<bool> VisualsEnabled { get; }
    public Setting<bool> AfterimagesEnabled { get; }
    public Setting<bool> WorldEffectsEnabled { get; }
    public Setting<bool> TemporalFilterEnabled { get; }
    public Setting<float> EnemyWorldRatio { get; }
    public Setting<float> PlayerSpeedRatio { get; }
    public Setting<float> CapacitySeconds { get; }
    public Setting<float> RechargeSeconds { get; }
    public Setting<float> SampleInterval { get; }
    public Setting<float> AfterimageLifetime { get; }
    public Setting<int> AfterimageCount { get; }
    public Setting<float> AfterimageSpacing { get; }
    public Setting<float> AfterimageOpacity { get; }
    public Setting<float> TrailIntensity { get; }
    public Setting<float> FadeExponent { get; }
    public Setting<float> AfterimageFadeDistance { get; }
    public Setting<float> AfterimageOffsetX { get; }
    public Setting<float> AfterimageOffsetY { get; }
    public Setting<float> AfterimageOffsetZ { get; }
    public Setting<float> AfterimagePitch { get; }
    public Setting<float> AfterimageYaw { get; }
    public Setting<float> AfterimageRoll { get; }
    public Setting<float> AfterimageScale { get; }
    public Setting<Color> TrailColor1 { get; }
    public Setting<Color> TrailColor2 { get; }
    public Setting<Color> TrailColor3 { get; }
    public Setting<Color> TrailColor4 { get; }
    public Setting<Color> TrailColor5 { get; }
    public Setting<Color> TrailColor6 { get; }
    public Setting<SandevistanVisualPreset> VisualPreset { get; }
    public Setting<float> SfxVolume { get; }
    public Setting<float> ActivationFlashIntensity { get; }
    public Setting<float> CameraFov { get; }
    public Setting<int> VisualQuality { get; }
    public Setting<float> TemporalFilterStrength { get; }
    public Setting<float> CameraClearance { get; }
    public Setting<Color> TemporalFilterColor { get; }
    public Setting<Color> WorldAmbientColor { get; }
    public Setting<Color> ActivationFlashColor { get; }
    public Setting<bool> GlitchChromaticAberration { get; }
    public Setting<float> ChromaticAberrationIntensity { get; }
    public Setting<float> ScreenTearIntensity { get; }
    public Setting<float> AfterimageTrailMultiplier { get; }
    public Setting<bool> DebugLog { get; }

    public override string[] Tags => new[] { "sandevistan", "sandy", "cyberpunk", "time slow", "afterimage", "trail", "visuals" };

    public SandevistanSettingsModule()
        : base("com.sadevgod.sandevistan.settings", "Sandevistan", "Configure Sandevistan's time effect, afterimage trail, camera effects, audio, and manual numeric trail values. Player physics keeps ULTRAKILL's defaults.", ModuleCategory.Utility, hasToggling: false)
    {
        Instance = this;

        SettingGroup controls = CreateGroup("controls", "Controls", "Activation key. This only changes the input binding.");
        ToggleKey = Register("ToggleKey", "Activation key", "Key used to activate and deactivate Sandevistan.", KeyCode.LeftShift, controls);

        SettingGroup time = CreateGroup("time", "Time", "Controls the temporal ratios. World and player time are independent; player physics keeps ULTRAKILL's defaults.");
        EnemyWorldRatio = Register("EnemyWorldRatio", "World time ratio", "How fast the world moves while Sandevistan is active. 0.01 is 1% speed.", 0.01f, 0.01f, 0.9f, time);
        PlayerSpeedRatio = Register("PlayerSpeedRatio", "Player time ratio", "Player speed ratio while Sandevistan is active. 1.0 = real-time speed; lower values make the player move and act slower.", 0.95f, 0.4f, 1f, time);

        SettingGroup energy = CreateGroup("energy", "Energy", "Activation capacity and recharge timing.");
        CapacitySeconds = Register("CapacitySeconds", "Capacity", "Maximum continuous activation time in seconds.", 6f, 1f, 60f, energy);
        RechargeSeconds = Register("RechargeSeconds", "Recharge duration", "Seconds required to fully recharge the energy reserve.", 8f, 1f, 120f, energy);

        SettingGroup trail = CreateGroup("trail", "Afterimage trail", "Density, lifetime, fade, appearance, and colors of the player afterimages.");
        AfterimagesEnabled = Register("AfterimagesEnabled", "Enable afterimages", "Show or hide the player afterimage trail.", true, trail);
        SampleInterval = Register("SampleInterval", "Sample interval", "Real-time seconds between afterimage samples. Lower values create a denser trail.", 0.03f, 0.02f, 0.2f, trail);
        AfterimageLifetime = Register("AfterimageLifetime", "Lifetime", "How long each afterimage remains visible.", 1.2f, 0.08f, 2f, trail);
        AfterimageCount = Register("AfterimageCount", "Maximum afterimages", "Maximum number of simultaneous afterimages before older snapshots are reused.", 96, 1, 150, trail);
        AfterimageSpacing = Register("AfterimageSpacing", "Minimum spacing", "Minimum movement distance required before another snapshot is created.", 0.2f, 0.05f, 2f, trail);
        AfterimageOpacity = Register("AfterimageOpacity", "Opacity", "Maximum opacity of a newly created afterimage.", 0.9f, 0f, 1f, trail);
        TrailIntensity = Register("TrailIntensity", "Brightness", "Brightness multiplier for the afterimage colors.", 1.6f, 0.5f, 3f, trail);
        FadeExponent = Register("FadeExponent", "Fade curve", "Controls the time-based fade curve. Higher values reduce opacity more quickly; lower values preserve opacity longer.", 2f, 0.5f, 4f, trail);
        AfterimageFadeDistance = Register("AfterimageFadeDistance", "Fade distance", "World distance at which afterimages fully disappear. 0 disables distance fading (only time-based fade applies).", 30f, 0f, 100f, trail);
        AfterimageOffsetX = Register("AfterimageOffsetX", "Model offset X", "Manual local right/left offset of the whole afterimage model.", 0f, -5f, 5f, trail);
        AfterimageOffsetY = Register("AfterimageOffsetY", "Model offset Y", "Manual local up/down offset of the whole afterimage model.", 0f, -5f, 5f, trail);
        AfterimageOffsetZ = Register("AfterimageOffsetZ", "Model offset Z", "Manual local forward/back offset of the whole afterimage model.", 0f, -5f, 5f, trail);
        AfterimagePitch = Register("AfterimagePitch", "Model pitch", "Manual pitch rotation of the whole afterimage model in degrees.", 0f, -45f, 45f, trail);
        AfterimageYaw = Register("AfterimageYaw", "Model yaw", "Manual yaw rotation of the whole afterimage model in degrees.", 0f, -45f, 45f, trail);
        AfterimageRoll = Register("AfterimageRoll", "Model roll", "Manual roll rotation of the whole afterimage model in degrees.", 0f, -45f, 45f, trail);
        AfterimageScale = Register("AfterimageScale", "Model scale", "Linear scale relative to the player: 1 = same size, 2 = double size, 3 = triple size.", 1f, 0.1f, 3f, trail);
        TrailColor1 = Register("TrailColor1", "Gradient color 1", "First afterimage gradient color. Thorn shows a color picker; the in-game menu accepts hex such as #FFF45E.", ParseColor("#FFF45E"), trail);
        TrailColor2 = Register("TrailColor2", "Gradient color 2", "Second afterimage gradient color.", ParseColor("#3DFF6E"), trail);
        TrailColor3 = Register("TrailColor3", "Gradient color 3", "Third afterimage gradient color.", ParseColor("#17C8FF"), trail);
        TrailColor4 = Register("TrailColor4", "Gradient color 4", "Final afterimage gradient color.", ParseColor("#B44BFF"), trail);
        TrailColor5 = Register("TrailColor5", "Gradient color 5", "Fifth afterimage gradient color.", ParseColor("#FF00FF"), trail);
        TrailColor6 = Register("TrailColor6", "Gradient color 6", "Sixth afterimage gradient color.", ParseColor("#00FFFF"), trail);

        VisualPreset = Register("VisualPreset", "Visual preset", "Preset visual profile. Selecting one applies its values once; individual settings remain editable afterward.", SandevistanVisualPreset.Media, trail);

        SettingGroup visuals = CreateGroup("visuals", "Visual effects", "Enable and tune the camera filter, world tint, and activation pulse.");
        VisualsEnabled = Register("VisualsEnabled", "Enable visual effects", "Master visual-effects switch. Does not affect time or gameplay physics.", true, visuals);
        WorldEffectsEnabled = Register("WorldEffectsEnabled", "Ambient world tint", "Enable the subtle color shift applied to the scene ambient lighting.", true, visuals);
        TemporalFilterEnabled = Register("TemporalFilterEnabled", "Temporal camera filter", "Enable the camera-space temporal perception overlay.", true, visuals);
        TemporalFilterStrength = Register("TemporalFilterStrength", "Filter strength", "Opacity/strength of the temporal camera filter. Set to zero for a very subtle filter.", 0.32f, 0f, 0.5f, visuals);
        TemporalFilterColor = Register("TemporalFilterColor", "Filter color", "Camera filter tint. Thorn shows a color picker; the in-game menu accepts hex.", ParseColor("#3CE87C"), visuals);
        WorldAmbientColor = Register("WorldAmbientColor", "World ambient color", "Base ambient-light tint.", ParseColor("#0B2E1E"), visuals);
        ActivationFlashIntensity = Register("ActivationFlashIntensity", "Activation flash", "Intensity of the short edge flash when activating or deactivating. Set to zero to disable it.", 0.55f, 0f, 1f, visuals);
        ActivationFlashColor = Register("ActivationFlashColor", "Flash color", "Activation/deactivation edge flash color.", ParseColor("#1FEFFF"), visuals);
        GlitchChromaticAberration = Register("GlitchChromaticAberration", "Chromatic aberration", "Split RGB channels on screen edges while Sandevistan is active.", false, visuals);
        ChromaticAberrationIntensity = Register("ChromaticAberrationIntensity", "Aberration intensity", "Strength of the chromatic split.", 0.2f, 0f, 1f, visuals);
        ScreenTearIntensity = Register("ScreenTearIntensity", "Screen tear intensity", "Amount of horizontal screen tearing during activation.", 0.15f, 0f, 1f, visuals);
        AfterimageTrailMultiplier = Register("AfterimageTrailMultiplier", "Trail length multiplier", "Multiplies how far afterimages stretch from the player path. 1 = normal.", 1f, 0.5f, 3f, visuals);

        SettingGroup cameraHud = CreateGroup("cameraHud", "Camera", "Camera FOV and afterimage clearance.");
        CameraFov = Register("CameraFov", "FOV increase", "Temporary camera field-of-view increase in degrees. Set to zero to disable it.", 2f, 0f, 4f, cameraHud);
        CameraClearance = Register("CameraClearance", "Camera clearance", "Hide afterimage geometry when it overlaps the camera's immediate space.", 0.45f, 0.1f, 1.5f, cameraHud);

        SettingGroup audioDebug = CreateGroup("audioDebug", "Audio and diagnostics", "Sound volume, quality and troubleshooting options.");
        SfxVolume = Register("SfxVolume", "Sound volume", "Volume of activation, deactivation, and active-loop sounds.", 0.8f, 0f, 1f, audioDebug);
        VisualQuality = Register("VisualQuality", "Visual quality", "1 = low, 2 = balanced, 3 = high, 4 = ultra. Controls trail density, snapshot count, and afterimage detail. Higher values use more memory.", 2, 1, 4, audioDebug);
        DebugLog = Register("DebugLog", "Diagnostic logging", "Write additional diagnostic information to the BepInEx log.", false, audioDebug);

        // Thorn may discover this module after the BepInEx plugin has already
        // initialized. Pull the current values here as well as from plugin Awake.
        SyncAllFromSandevistanConfig();
    }

    private Setting<T> Register<T>(string key, string name, string description, T defaultValue, SettingGroup parent)
    {
        Setting<T> setting = CreateSetting(key, name, description, defaultValue, parent);
        setting.OnValueChanged += value =>
        {
            if (!_isSyncingFromConfig)
            {
                SandevistanPlugin.ApplyThornSetting(key, value);
            }
        };
        return setting;
    }

    private Setting<float> Register(string key, string name, string description, float defaultValue, float min, float max, SettingGroup parent)
    {
        Setting<float> setting = Register(key, name, description, defaultValue, parent);
        setting.Hints = new InterfaceHints
        {
            Decimals = 2,
            Range = Tuple.Create(min, max)
        };
        return setting;
    }

    private Setting<int> Register(string key, string name, string description, int defaultValue, int min, int max, SettingGroup parent)
    {
        Setting<int> setting = Register(key, name, description, defaultValue, parent);
        setting.Hints = new InterfaceHints
        {
            Decimals = 0,
            Range = Tuple.Create((float)min, (float)max)
        };
        return setting;
    }

    private static SandevistanVisualPreset ParseVisualPreset(object value)
    {
        string text = Convert.ToString(value);
        switch (text)
        {
            case "Minimal":
            case "Low":
                return SandevistanVisualPreset.Minima;
            case "Balanced":
            case "Medium":
                return SandevistanVisualPreset.Media;
            case "High":
            case "Ultra":
                return SandevistanVisualPreset.Alta;
            case "Cyberpsycho":
                return SandevistanVisualPreset.EdgeRunners;
        }

        return Enum.TryParse(text, true, out SandevistanVisualPreset preset)
            && Enum.IsDefined(typeof(SandevistanVisualPreset), preset)
                ? preset
                : SandevistanVisualPreset.Media;
    }

    private static Color ParseColor(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.white;
    }

    private static Color ParseColor(object value, Color fallback)
    {
        if (value is Color color) return color;
        string text = Convert.ToString(value);
        return !string.IsNullOrWhiteSpace(text) && ColorUtility.TryParseHtmlString(text, out color)
            ? color
            : fallback;
    }

    internal static void SyncAllFromSandevistanConfig()
    {
        if (Instance == null) return;
        foreach (string key in SettingKeys)
        {
            object value = SandevistanPlugin.GetConfigValue(key);
            if (value != null) Instance.SetSetting(key, value);
        }
    }

    internal static void SyncFromSandevistanConfig(string key, object value)
    {
        if (Instance != null && value != null)
        {
            Instance.SetSetting(key, value);
        }
    }

    private void SetSetting(string key, object value)
    {
        bool previousSyncState = _isSyncingFromConfig;
        _isSyncingFromConfig = true;
        try
        {
            SetSettingValue(key, value);
        }
        finally
        {
            _isSyncingFromConfig = previousSyncState;
        }
    }

    private void SetSettingValue(string key, object value)
    {
        switch (key)
        {
            case "ToggleKey": ToggleKey.SetValue(value); break;
            case "VisualsEnabled": VisualsEnabled.SetValue(value); break;
            case "AfterimagesEnabled": AfterimagesEnabled.SetValue(value); break;
            case "WorldEffectsEnabled": WorldEffectsEnabled.SetValue(value); break;
            case "TemporalFilterEnabled": TemporalFilterEnabled.SetValue(value); break;
            case "EnemyWorldRatio": EnemyWorldRatio.SetValue(value); break;
            case "PlayerSpeedRatio": PlayerSpeedRatio.SetValue(value); break;
            case "EnemySandevistanEnabled":
            case "EnemySandevistanChance":
            case "EnemyGlow":
            case "CyberpsychosisEnabled":
            case "CyberpsychosisChance":
            case "CyberpsychosisPlayerSpeed":
            case "CyberpsychosisDurationSeconds":
            case "CyberpsychosisKillOnEmpty":
            case "CyberpsychosisLockoutSeconds":
            case "CoinRedirectDelaySeconds":
            case "GlitchEffects":
            case "GlitchStrength":
            case "MinEnergySeconds":
            case "EnergyBarStyle":
            case "NeuralOverloadBaseChance":
            case "NeuralOverloadFactor":
            case "NeuralOverloadDecayRate":
            case "PhotosensitiveMode":
                // These entries intentionally have no Thorn controls. Their
                // authoritative values already live in the BepInEx ConfigFile.
                break;
            case "CapacitySeconds": CapacitySeconds.SetValue(value); break;
            case "RechargeSeconds": RechargeSeconds.SetValue(value); break;
            case "SampleInterval": SampleInterval.SetValue(value); break;
            case "AfterimageLifetime": AfterimageLifetime.SetValue(value); break;
            case "AfterimageCount": AfterimageCount.SetValue(value); break;
            case "AfterimageSpacing": AfterimageSpacing.SetValue(value); break;
            case "AfterimageOpacity": AfterimageOpacity.SetValue(value); break;
            case "TrailIntensity": TrailIntensity.SetValue(value); break;
            case "FadeExponent": FadeExponent.SetValue(value); break;
            case "AfterimageFadeDistance": AfterimageFadeDistance.SetValue(value); break;
            case "AfterimageOffsetX": AfterimageOffsetX.SetValue(value); break;
            case "AfterimageOffsetY": AfterimageOffsetY.SetValue(value); break;
            case "AfterimageOffsetZ": AfterimageOffsetZ.SetValue(value); break;
            case "AfterimagePitch": AfterimagePitch.SetValue(value); break;
            case "AfterimageYaw": AfterimageYaw.SetValue(value); break;
            case "AfterimageRoll": AfterimageRoll.SetValue(value); break;
            case "AfterimageScale": AfterimageScale.SetValue(value); break;
            case "TrailColor1": TrailColor1.SetValue(ParseColor(value, ParseColor("#FFF45E"))); break;
            case "TrailColor2": TrailColor2.SetValue(ParseColor(value, ParseColor("#3DFF6E"))); break;
            case "TrailColor3": TrailColor3.SetValue(ParseColor(value, ParseColor("#17C8FF"))); break;
            case "TrailColor4": TrailColor4.SetValue(ParseColor(value, ParseColor("#B44BFF"))); break;
            case "TrailColor5": TrailColor5.SetValue(ParseColor(value, ParseColor("#FF00FF"))); break;
            case "TrailColor6": TrailColor6.SetValue(ParseColor(value, ParseColor("#00FFFF"))); break;
            case "VisualPreset": VisualPreset.SetValue(ParseVisualPreset(value)); break;
            case "SfxVolume": SfxVolume.SetValue(value); break;
            case "ActivationFlashIntensity": ActivationFlashIntensity.SetValue(value); break;
            case "CameraFov": CameraFov.SetValue(value); break;
            case "VisualQuality": VisualQuality.SetValue(value); break;
            case "TemporalFilterStrength": TemporalFilterStrength.SetValue(value); break;
            case "CameraClearance": CameraClearance.SetValue(value); break;
            case "GlitchChromaticAberration": GlitchChromaticAberration.SetValue(value); break;
            case "ChromaticAberrationIntensity": ChromaticAberrationIntensity.SetValue(value); break;
            case "ScreenTearIntensity": ScreenTearIntensity.SetValue(value); break;
            case "AfterimageTrailMultiplier": AfterimageTrailMultiplier.SetValue(value); break;
            case "TemporalFilterColor": TemporalFilterColor.SetValue(ParseColor(value, ParseColor("#3CE87C"))); break;
            case "WorldAmbientColor": WorldAmbientColor.SetValue(ParseColor(value, ParseColor("#0B2E1E"))); break;
            case "ActivationFlashColor": ActivationFlashColor.SetValue(ParseColor(value, ParseColor("#1FEFFF"))); break;
            case "DebugLog": DebugLog.SetValue(value); break;
            default: throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown Sandevistan setting.");
        }
    }
}
