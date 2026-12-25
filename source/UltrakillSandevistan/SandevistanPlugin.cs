using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace UltrakillSandevistan;

[BepInPlugin("com.sadevgod.sandevistan", "Sandevistan", "3.3.0")]
[BepInDependency("com.github.end-4.thornClient", BepInDependency.DependencyFlags.HardDependency)]
[DefaultExecutionOrder(10000)]
public class SandevistanPlugin : BaseUnityPlugin
{
	public const string PluginGuid = "com.sadevgod.sandevistan";

	public const string PluginName = "Sandevistan";

	public const string PluginVersion = "3.3.0";

	internal static bool IsActive;
	private static SandevistanPlugin _instance;
	private bool _configExistedAtStartup;

	internal static float PlayerDeltaFactor = 1f;
	internal static float PlayerFixedDeltaFactor = 1f;

	private const float TimeEpsilon = 0.0001f;

	internal static float PlayerDeltaTime
	{
		get
		{
			if (!IsActive)
			{
				return Time.deltaTime;
			}

			if (Time.timeScale <= TimeEpsilon)
			{
				return 0f;
			}

			return Time.inFixedTimeStep
				? Time.fixedUnscaledDeltaTime * PlayerFixedDeltaFactor
				: Time.unscaledDeltaTime * PlayerDeltaFactor;
		}
	}

	internal static float PlayerFixedDeltaTime => !IsActive
		? Time.fixedDeltaTime
		: Time.timeScale <= TimeEpsilon
			? 0f
			: Time.fixedUnscaledDeltaTime * PlayerFixedDeltaFactor;

	internal static float PlayerTimeScale => !IsActive
		? Time.timeScale
		: Time.timeScale <= TimeEpsilon ? 0f : PlayerFixedDeltaFactor;

	internal static MonoBehaviour CoroutineRunner => _instance;

	private float _playerTime;
	private float _playerWeaponTime;

	// Absolute player-clock time, for mods that animate with Time.time/fixedTime.
	internal static float PlayerTime => !IsActive || _instance == null ? Time.time : _instance._playerTime;
	internal static float PlayerFixedTime => !IsActive || _instance == null ? Time.fixedTime : _instance._playerTime;

	// Armament always runs at real-time 1.0, independently of movement and
	// cyberpsychosis ratios. Pausing the game still freezes these values.
	internal static float PlayerWeaponDeltaTime => !IsActive
		? Time.deltaTime
		: Time.timeScale <= TimeEpsilon
			? 0f
			: Time.inFixedTimeStep ? Time.fixedUnscaledDeltaTime : Time.unscaledDeltaTime;

	internal static float PlayerWeaponFixedDeltaTime => !IsActive
		? Time.fixedDeltaTime
		: Time.timeScale <= TimeEpsilon ? 0f : Time.fixedUnscaledDeltaTime;

	internal static float PlayerWeaponTimeScale => !IsActive
		? Time.timeScale
		: Time.timeScale <= TimeEpsilon ? 0f : 1f;

	internal static float PlayerWeaponTime => !IsActive || _instance == null
		? Time.time
		: _instance._playerWeaponTime;

	internal static float PlayerWeaponFixedTime => !IsActive || _instance == null
		? Time.fixedTime
		: _instance._playerWeaponTime;

	internal static bool IsCyberpsychosis => _instance != null && _instance._cyberpsychosisActive;

	internal static bool TryGetEnergyHudState(
		out float remaining,
		out float capacity,
		out bool active,
		out bool cyberpsychosis)
	{
		remaining = 0f;
		capacity = 1f;
		active = false;
		cyberpsychosis = false;
		if (_instance == null)
		{
			return false;
		}

		cyberpsychosis = _instance._cyberpsychosisActive;
		capacity = cyberpsychosis
			? _instance._cyberpsychosisClip != null
				? Mathf.Max(1f, _instance._cyberpsychosisClip.length)
				: Mathf.Clamp(_instance._cyberpsychosisDuration.Value, 1f, 300f)
			: Mathf.Clamp(_instance._maxEnergySeconds.Value, 1f, 60f);
		remaining = Mathf.Clamp(_instance._energyRemaining, 0f, capacity);
		active = IsActive;
		return true;
	}

	internal static float EnemyPlayerClockMultiplier => IsCyberpsychosis ? 0.5f : 1f;

	internal static float EnemySpawnChance => _instance != null
		? Mathf.Clamp01(_instance._enemySandevistanChance.Value)
		: 0.10f;

	internal static float CoinRedirectDelaySeconds => _instance != null
		? Mathf.Clamp(_instance._coinRedirectDelaySeconds.Value, 0f, 2f)
		: 0.5f;

	internal static bool EnemySandevistanEnabled => _instance != null && _instance._enemySandevistanEnabled.Value;

	internal static float WorldTimeRatio
	{
		get
		{
			if (_instance == null || !IsActive || _instance._origTimeScale <= TimeEpsilon)
			{
				return 1f;
			}
			return Mathf.Max(0.0001f, Time.timeScale / _instance._origTimeScale);
		}
	}

	internal static void LogInfo(string message)
	{
		if (_instance != null)
		{
			_instance.Logger.LogInfo("[Sandevistan] " + message);
		}
	}

	internal static float PlayerToWorldSpeedFactor => !IsActive || Time.timeScale <= TimeEpsilon
		? 1f
		: PlayerFixedDeltaFactor / Time.timeScale;

	internal static bool DebugLogging => _instance != null && _instance._debugLog != null && _instance._debugLog.Value;

	internal static void LogDebug(string message)
	{
		if (DebugLogging)
		{
			_instance.Logger.LogInfo("[Sandevistan] " + message);
		}
	}

	private SandevistanConfig.ConfigEntry<KeyCode> _toggleKey;
	private SandevistanConfig.ConfigEntry<KeyCode> _configMenuKey;
	private SandevistanConfigMenu _configMenu;

	private SandevistanConfig.ConfigEntry<float> _targetTimeScale;

	private SandevistanConfig.ConfigEntry<float> _playerSpeedFactor;

	private SandevistanConfig.ConfigEntry<bool> _debugLog;

	private SandevistanConfig.ConfigEntry<bool> _visualsEnabled;

	private SandevistanConfig.ConfigEntry<bool> _afterimagesEnabled;

	private SandevistanConfig.ConfigEntry<bool> _worldEffectsEnabled;

	private SandevistanConfig.ConfigEntry<bool> _temporalFilterEnabled;


	private SandevistanConfig.ConfigEntry<bool> _enemySandevistanEnabled;
	private SandevistanConfig.ConfigEntry<float> _enemySandevistanChance;

	private SandevistanConfig.ConfigEntry<bool> _cyberpsychosisEnabled;
	private SandevistanConfig.ConfigEntry<float> _cyberpsychosisChance;
	private SandevistanConfig.ConfigEntry<float> _cyberpsychosisPlayerSpeed;
	private SandevistanConfig.ConfigEntry<float> _cyberpsychosisDuration;
	private SandevistanConfig.ConfigEntry<bool> _cyberpsychosisKillOnEmpty;
	private SandevistanConfig.ConfigEntry<float> _cyberpsychosisLockoutSeconds;
	private SandevistanConfig.ConfigEntry<float> _coinRedirectDelaySeconds;

	private SandevistanConfig.ConfigEntry<float> _maxEnergySeconds;

	private SandevistanConfig.ConfigEntry<float> _rechargeSeconds;

	private SandevistanConfig.ConfigEntry<float> _trailInterval;

	private SandevistanConfig.ConfigEntry<float> _fadeDuration;

	private SandevistanConfig.ConfigEntry<int> _maxGhosts;

	private SandevistanConfig.ConfigEntry<float> _ghostSpacing;

	private SandevistanConfig.ConfigEntry<float> _ghostOpacity;

	private SandevistanConfig.ConfigEntry<float> _ghostIntensity;

	private SandevistanConfig.ConfigEntry<float> _ghostFadeExponent;

	private SandevistanConfig.ConfigEntry<float> _ghostFadeDistance;

	private SandevistanConfig.ConfigEntry<float> _ghostOffsetX;
	private SandevistanConfig.ConfigEntry<float> _ghostOffsetY;
	private SandevistanConfig.ConfigEntry<float> _ghostOffsetZ;
	private SandevistanConfig.ConfigEntry<float> _ghostPitch;
	private SandevistanConfig.ConfigEntry<float> _ghostYaw;
	private SandevistanConfig.ConfigEntry<float> _ghostRoll;
	private SandevistanConfig.ConfigEntry<float> _ghostScale;

	private SandevistanConfig.ConfigEntry<string> _trailColor1;
	private SandevistanConfig.ConfigEntry<string> _trailColor2;
	private SandevistanConfig.ConfigEntry<string> _trailColor3;
	private SandevistanConfig.ConfigEntry<string> _trailColor4;
	private SandevistanConfig.ConfigEntry<string> _trailColor5;
	private SandevistanConfig.ConfigEntry<string> _trailColor6;
	private SandevistanConfig.ConfigEntry<string> _visualPreset;
	private SandevistanConfig.ConfigEntry<bool> _glitchChromaticAberration;
	private SandevistanConfig.ConfigEntry<float> _chromaticAberrationIntensity;
	private SandevistanConfig.ConfigEntry<float> _screenTearIntensity;
	private SandevistanConfig.ConfigEntry<float> _afterimageTrailMultiplier;

	private SandevistanConfig.ConfigEntry<float> _sfxVolume;
	private SandevistanConfig.ConfigEntry<float> _activationFlashIntensity;
	private SandevistanConfig.ConfigEntry<float> _cameraFovIntensity;
	private SandevistanConfig.ConfigEntry<int> _visualQuality;
	private SandevistanConfig.ConfigEntry<float> _temporalFilterStrength;
	private SandevistanConfig.ConfigEntry<float> _cameraClearance;

	private SandevistanConfig.ConfigEntry<string> _temporalFilterColor;
	private SandevistanConfig.ConfigEntry<string> _worldAmbientColor;
	private SandevistanConfig.ConfigEntry<string> _activationFlashColor;

	private SandevistanConfig.ConfigEntry<bool> _glitchEnabled;

	private SandevistanConfig.ConfigEntry<float> _glitchStrength;
	private SandevistanConfig.ConfigEntry<float> _cyberFxIntensity;
	private SandevistanConfig.ConfigEntry<bool> _screenDistortion;
	private readonly SandevistanCyberFx _cyberFx = new SandevistanCyberFx();
	private readonly SandevistanRibbon _ribbon = new SandevistanRibbon();
	private ScreenGlitchFilter _screenGlitch;
	private Camera _screenGlitchCamera;

	private Color _temporalFilterTint = new Color(0.08f, 0.68f, 1f, 1f);
	private Color _worldAmbientTint = new Color(0.015f, 0.1f, 0.17f, 1f);
	private Color _activationFlashTint = new Color(0.12f, 0.95f, 1f, 1f);
	private static readonly Color ActivationAccentTint = new Color(0.2f, 0.98f, 1f, 1f);

	private GameObject _player;

	private float _nextGhostTime;

	private Vector3 _lastGhostPos;
	private Vector3 _lastMotionSamplePos;
	private float _lastMotionSampleTime;

	private Shader _ghostShader;

	private Renderer[] _playerRenderers;
	private readonly SandevistanHallucinations _hallucinations = new SandevistanHallucinations();
	private SandevistanConfig.ConfigEntry<float> _hallucinationBonus;
	private SandevistanConfig.ConfigEntry<int> _maxHallucinations;

	private Camera _playerCamera;

	private Transform _playerModelRoot;

	private bool _ghostCaptureLogged;

	private readonly Dictionary<SkinnedMeshRenderer, bool> _ghostSkinStates =
		new Dictionary<SkinnedMeshRenderer, bool>();

	private readonly List<GhostSnapshot> _activeGhosts = new List<GhostSnapshot>();

	private readonly Stack<GhostSnapshot> _ghostPool = new Stack<GhostSnapshot>();

	private readonly Dictionary<Material, Material> _ghostMaterialCache = new Dictionary<Material, Material>();

	private readonly Dictionary<Animator, AnimatorTimingState> _playerAnimatorTiming =
		new Dictionary<Animator, AnimatorTimingState>();

	private float _nextPlayerAnimatorScan;

	private Material _defaultGhostMaterial;

	private Color _origAmbientLight;
	private Color _origAmbientSkyColor;
	private Color _origAmbientEquatorColor;
	private Color _origAmbientGroundColor;

	private bool _worldShiftApplied;

	private float _activationStartedAt;
	private float _deactivationStartedAt;
	private float _cameraFovAppliedOffset;
	private bool _cameraFovModified;

	private float _energyRemaining;

	private bool _warnedSnapshotFailure;

	private Harmony _harmony;

	private bool _playerPatched;
	private bool _playerPatchAttempted;
	private bool _newMovementPatched;
	private bool _speedometerPatched;
	private bool _groundStatePatched;
	private bool _playerPatchUnavailableLogged;
	private bool _timestopperHooksInstalled;
	private float _nextTimestopperHookRetryTime;
	private Camera _temporalFilterCamera;
	private TemporalCameraFilter _temporalCameraFilter;
	private bool _ownsTemporalCameraFilter;
	private Camera _glitchFilterCamera;
	private GlitchCameraFilter _glitchCameraFilter;
	private bool _ownsGlitchFilter;
	private float _glitchDeathFlashUntil;
	private float _lockoutUntil;
	private GUIStyle _hudTextStyle;
	private GUIStyle _activationStyle;

	private float _origTimeScale = 1f;

	private float _origFixedDelta = 0.02f;

	private float _appliedTimeScale;

	private float _appliedFixedDelta;

	private bool _hasAppliedTimeSettings;

	private Camera _cameraFovTarget;

	private Color _lastAppliedAmbientLight;

	private Color _lastAppliedAmbientSkyColor;

	private Color _lastAppliedAmbientEquatorColor;

	private Color _lastAppliedAmbientGroundColor;

	private static readonly Color[] Palette = new Color[6]
	{
		new Color(0.04f, 0.95f, 1f, 1f),
		new Color(0.05f, 1f, 0.62f, 1f),
		new Color(0.08f, 0.32f, 1f, 1f),
		new Color(0.24f, 1f, 0.32f, 1f),
		new Color(1f, 0f, 1f, 1f),
		new Color(0f, 1f, 1f, 1f)
	};

	private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");

	private static readonly int BaseColorPropertyId = Shader.PropertyToID("_BaseColor");

	private AudioSource _audio;
	private AudioSource _activeAudio;

	private AudioClip _startClip;

	private AudioClip _endClip;
	private AudioClip _activeClip;

	private AudioClip _cyberpsychosisClip;

	private bool _cyberpsychosisActive;
	private bool _cyberpsychosisAudioPaused;
	private bool _cyberpsychosisAudioStarted;
	private BepInEx.Configuration.ConfigEntry<bool> _sourceBhopEnabledEntry;
	private float _cyberpsychosisAudioWaitStartedAt;
	private static bool _externalTimestopperLookupDone;
	private static FieldInfo _externalTimestopperField;
	private static PropertyInfo _externalTimestopperProperty;
	private static HashSet<MethodBase> _enemyClockMemberSet;
	private bool _sourceBhopOriginalEnabled;
	private bool _sourceBhopSuspended;
	private float _nextPatchRetryTime;
	private static readonly string[] PlayerWeaponTypeNames =
	{
		"WeaponCharges",
		"GunControl",
		"Revolver",
		"ShotgunHammer",
		"Shotgun",
		"Nailgun",
		"RocketLauncher",
		"Railcannon",
		"FistControl",
		"Punch"
	};

	// Camera and screen-space feedback belongs to the player's own clock too:
	// railcannon zoom and the white parry/damage flashes otherwise linger ~100x.
	private static readonly string[] PlayerFeedbackTypeNames =
	{
		"CameraController",
		"FlashImage",
		// TimeController hides the parry flash with Invoke("HideFlash", delay) and
		// restores hit-stop from a WaitForSeconds coroutine. Both used the world
		// clock, so the white flash and the hit-stop lingered ~100x too long.
		"TimeController",
		// HUD meters and other player-facing fades.
		// StyleHUD is intentionally excluded: its weapon freshness and style
		// meter must run on the game clock, not the player clock, otherwise
		// the meter freezes while Sandevistan slows the world clock.
		"StaminaMeter",
		"HealthBar",
		"PowerUpMeter",
		"RailcannonMeter",
		"HeatResistance",
		"ScreenBlood",
		"FlashingText",
		"HudMessage",
		"HudMessageReceiver",
		"ImageFadeIn",
		"ScaleNFade",
		"PooledSplash",
		"LevelNamePopup",
		"Crosshair",
		"HudOpenEffect",
		"FadeOutBars"
	};

	private sealed class GhostPart
	{
		public Renderer SourceRenderer;
		public Transform SourceTransform;
		public SkinnedMeshRenderer SourceSkinnedRenderer;
		public Transform SnapshotTransform;
		public MeshFilter SnapshotMeshFilter;
		public MeshRenderer SnapshotRenderer;
		public Mesh BakedMesh;
		public MaterialPropertyBlock PropertyBlock;
		public bool CapturedVisible;
	}

	private sealed class GhostSnapshot
	{
		public GameObject Root;
		public readonly List<GhostPart> Parts = new List<GhostPart>();
		public float SpawnedAt;
		public float Lifetime;
		public float Age;
		public float MotionIntensity;
		public float BaseScale;
		public Vector3 BasePosition;
	}

	private sealed class AnimatorTimingState
	{
		public AnimatorUpdateMode OriginalUpdateMode;
		public float OriginalSpeed;
		public AnimatorUpdateMode LastAppliedUpdateMode;
		public float LastAppliedSpeed;
		public AnimatorCullingMode OriginalCullingMode;
		public AnimatorCullingMode LastAppliedCullingMode;
	}

	private void Awake()
	{
		_instance = this;
		try
		{
		try
		{
			// Use BepInEx ConfigFile so Configgy can see/edit settings, while our custom menu still works.
			SandevistanConfig.Initialize(Config);
			_configExistedAtStartup = HasExistingConfigValues(SandevistanConfig.FilePath);
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Sandevistan config failed to initialize: " + exception.Message);
		}
		_toggleKey = SandevistanConfig.Bind<KeyCode>("Controls", "ToggleKey", KeyCode.LeftShift,
			"Activation key (default LeftShift).");
		_configMenuKey = SandevistanConfig.Bind<KeyCode>("Controls", "ConfigMenuKey", KeyCode.Y,
			"Key to open the in-game configuration menu (default Y).");
		_targetTimeScale = SandevistanConfig.Bind<float>("Time", "EnemyWorldRatio", 0.01f,
			new ConfigDescription("World time ratio while Sandevistan is active.", new AcceptableValueRange<float>(0.01f, 0.9f)));
		_playerSpeedFactor = SandevistanConfig.Bind<float>("Time", "PlayerSpeedRatio", 0.95f,
			new ConfigDescription("Player temporal rate only. Does not change jump force, gravity, acceleration, or movement physics parameters.", new AcceptableValueRange<float>(0.4f, 1f)));
		_debugLog = SandevistanConfig.Bind<bool>("Debug", "DebugLog", false, "Log diagnostic movement and timing information.");
		_visualsEnabled = SandevistanConfig.Bind<bool>("Visuals", "Enabled", true, "Master switch for Sandevistan visual effects.");
		_afterimagesEnabled = SandevistanConfig.Bind<bool>("Trail", "Enabled", true, "Enable the player afterimage trail.");
		_worldEffectsEnabled = SandevistanConfig.Bind<bool>("Visuals", "WorldEffects", true, "Enable the subtle ambient color pulse.");
		_temporalFilterEnabled = SandevistanConfig.Bind<bool>("Visuals", "TemporalFilterEnabled", true, "Enable the camera-space temporal perception filter.");
		_enemySandevistanEnabled = SandevistanConfig.Bind<bool>("Enemies", "EnemySandevistanEnabled", true,
			"Allow enemies permanently designated at spawn to use their own Sandevistan while the player's is active.");
		_enemySandevistanChance = SandevistanConfig.Bind<float>("Enemies", "SandevistanChance", 0.10f,
			new ConfigDescription("One OS-entropy roll when each enemy spawns (0.10 = 10%). The result is kept for that enemy's lifetime and is never rerolled on activation.", new AcceptableValueRange<float>(0f, 1f)));
		_cyberpsychosisEnabled = SandevistanConfig.Bind<bool>("Cyberpsychosis", "Enabled", true,
			"Rare cyberpsychosis event when activating Sandevistan.");
		_cyberpsychosisChance = SandevistanConfig.Bind<float>("Cyberpsychosis", "Chance", 0.05f,
			new ConfigDescription("Probability of cyberpsychosis on each activation (0.05 = 5%).", new AcceptableValueRange<float>(0f, 1f)));
		_cyberpsychosisPlayerSpeed = SandevistanConfig.Bind<float>("Cyberpsychosis", "CyberpsychosisPlayerSpeed", 1.15f,
			new ConfigDescription("Player temporal rate during cyberpsychosis.", new AcceptableValueRange<float>(0.4f, 2f)));
		_cyberpsychosisDuration = SandevistanConfig.Bind<float>("Cyberpsychosis", "DurationSeconds", 262f,
			new ConfigDescription("Fallback cyberpsychosis duration when no audio clip exists. With the clip, its actual length is used and pauses stop both clocks.", new AcceptableValueRange<float>(1f, 300f)));
		_cyberpsychosisKillOnEmpty = SandevistanConfig.Bind<bool>("Cyberpsychosis", "KillOnEmpty", true,
			"When cyberpsychosis energy runs out: true = player dies (default behavior), false = forced deactivation plus a lockout cooldown.");
		_cyberpsychosisLockoutSeconds = SandevistanConfig.Bind<float>("Cyberpsychosis", "LockoutSeconds", 20f,
			new ConfigDescription("Seconds the player cannot reactivate Sandevistan after cyberpsychosis ends without death (only when KillOnEmpty is false).", new AcceptableValueRange<float>(1f, 120f)));
		_coinRedirectDelaySeconds = SandevistanConfig.Bind<float>("Combat", "CoinRedirectDelaySeconds", 0.5f,
			new ConfigDescription("Seconds before a coin redirect (to an enemy or the next coin) fires while Sandevistan is active. 0 keeps the game's original timing.", new AcceptableValueRange<float>(0f, 2f)));
		_maxEnergySeconds = SandevistanConfig.Bind<float>("Energy", "CapacitySeconds", 6f,
			new ConfigDescription("Maximum continuous activation time in seconds.", new AcceptableValueRange<float>(1f, 60f)));
		_rechargeSeconds = SandevistanConfig.Bind<float>("Energy", "RechargeSeconds", 8f,
			new ConfigDescription("Time required to fully recharge the energy reserve.", new AcceptableValueRange<float>(1f, 120f)));
		_trailInterval = SandevistanConfig.Bind<float>("Trail", "SampleInterval", 0.03f,
			new ConfigDescription("Real-time interval between afterimage samples, in seconds. Higher = better performance.", new AcceptableValueRange<float>(0.02f, 0.2f)));
		_fadeDuration = SandevistanConfig.Bind<float>("Trail", "AfterimageLifetime", 1.2f,
			new ConfigDescription("How long each afterimage remains visible, in seconds.", new AcceptableValueRange<float>(0.08f, 2f)));
		_maxGhosts = SandevistanConfig.Bind<int>("Trail", "AfterimageCount", 96,
			new ConfigDescription("Maximum number of simultaneous afterimages. Lower = better performance.", new AcceptableValueRange<int>(1, 150)));
		_ghostSpacing = SandevistanConfig.Bind<float>("Trail", "AfterimageSpacing", 0.2f,
			new ConfigDescription("Minimum player travel distance before another afterimage is created. Higher = better performance.", new AcceptableValueRange<float>(0.05f, 2f)));
		_ghostOpacity = SandevistanConfig.Bind<float>("Trail", "AfterimageOpacity", 0.9f,
			new ConfigDescription("Maximum opacity of a newly created afterimage.", new AcceptableValueRange<float>(0f, 1f)));
		_ghostIntensity = SandevistanConfig.Bind<float>("Trail", "Intensity", 1.6f,
			new ConfigDescription("Brightness multiplier for the afterimage colors.", new AcceptableValueRange<float>(0.5f, 3f)));
		_ghostFadeExponent = SandevistanConfig.Bind<float>("Trail", "FadeExponent", 2f,
			new ConfigDescription("Controls the time-based fade curve. Higher values reduce opacity more quickly; lower values preserve opacity longer.", new AcceptableValueRange<float>(0.5f, 4f)));
		_ghostFadeDistance = SandevistanConfig.Bind<float>("Trail", "AfterimageFadeDistance", 30f,
			new ConfigDescription("World distance at which afterimages fully disappear. 0 disables distance fading (only time-based fade applies).", new AcceptableValueRange<float>(0f, 100f)));
		_ghostOffsetX = SandevistanConfig.Bind<float>("Trail", "AfterimageOffsetX", 0f,
			new ConfigDescription("Manual local right/left offset of the whole afterimage model.", new AcceptableValueRange<float>(-5f, 5f)));
		_ghostOffsetY = SandevistanConfig.Bind<float>("Trail", "AfterimageOffsetY", 0f,
			new ConfigDescription("Manual local up/down offset of the whole afterimage model.", new AcceptableValueRange<float>(-5f, 5f)));
		_ghostOffsetZ = SandevistanConfig.Bind<float>("Trail", "AfterimageOffsetZ", 0f,
			new ConfigDescription("Manual local forward/back offset of the whole afterimage model.", new AcceptableValueRange<float>(-5f, 5f)));
		_ghostPitch = SandevistanConfig.Bind<float>("Trail", "AfterimagePitch", 0f,
			new ConfigDescription("Manual pitch rotation of the whole afterimage model in degrees.", new AcceptableValueRange<float>(-45f, 45f)));
		_ghostYaw = SandevistanConfig.Bind<float>("Trail", "AfterimageYaw", 0f,
			new ConfigDescription("Manual yaw rotation of the whole afterimage model in degrees.", new AcceptableValueRange<float>(-45f, 45f)));
		_ghostRoll = SandevistanConfig.Bind<float>("Trail", "AfterimageRoll", 0f,
			new ConfigDescription("Manual roll rotation of the whole afterimage model in degrees.", new AcceptableValueRange<float>(-45f, 45f)));
		_ghostScale = SandevistanConfig.Bind<float>("Trail", "AfterimageScale", 1f,
			new ConfigDescription("Visual afterimage scale. 1 matches the player; 2 is double size and 3 is triple size.", new AcceptableValueRange<float>(0.1f, 3f)));
		_trailColor1 = SandevistanConfig.Bind<string>("Trail", "Color1", "#FFF45E", "First afterimage gradient color (hex, Edgerunners yellow).");
		_trailColor2 = SandevistanConfig.Bind<string>("Trail", "Color2", "#3DFF6E", "Second afterimage gradient color (hex, Edgerunners green).");
		_trailColor3 = SandevistanConfig.Bind<string>("Trail", "Color3", "#17C8FF", "Third afterimage gradient color (hex, Edgerunners cyan).");
		_trailColor4 = SandevistanConfig.Bind<string>("Trail", "Color4", "#B44BFF", "Fourth afterimage gradient color (hex, Edgerunners violet).");
		_trailColor5 = SandevistanConfig.Bind<string>("Trail", "Color5", "#FF00FF", "Fifth afterimage gradient color (hex).");
		_trailColor6 = SandevistanConfig.Bind<string>("Trail", "Color6", "#00FFFF", "Sixth afterimage gradient color (hex).");
		_visualPreset = SandevistanConfig.Bind<string>("Trail", "VisualPreset", "Media", "Visual preset profile: Minima, Media, Alta, EdgeRunners.");
		_glitchChromaticAberration = SandevistanConfig.Bind<bool>("Visuals", "GlitchChromaticAberration", false, "Split RGB channels on screen edges while Sandevistan is active.");
		_chromaticAberrationIntensity = SandevistanConfig.Bind<float>("Visuals", "ChromaticAberrationIntensity", 0.2f, new ConfigDescription("Strength of the chromatic split.", new AcceptableValueRange<float>(0f, 1f)));
		_screenTearIntensity = SandevistanConfig.Bind<float>("Visuals", "ScreenTearIntensity", 0.15f, new ConfigDescription("Amount of horizontal screen tearing during activation.", new AcceptableValueRange<float>(0f, 1f)));
		_afterimageTrailMultiplier = SandevistanConfig.Bind<float>("Visuals", "AfterimageTrailMultiplier", 1f, new ConfigDescription("Multiplies how far afterimages stretch from the player path.", new AcceptableValueRange<float>(0.5f, 3f)));
		_sfxVolume = SandevistanConfig.Bind<float>("Audio", "Volume", 0.8f,
			new ConfigDescription("Volume of activation, deactivation, and active-loop sounds.", new AcceptableValueRange<float>(0f, 1f)));
		_activationFlashIntensity = SandevistanConfig.Bind<float>("Visuals", "ActivationFlashIntensity", 0.55f,
			new ConfigDescription("Intensity of the short activation/deactivation screen-edge pulse. Set to zero to disable it.", new AcceptableValueRange<float>(0f, 1f)));
		_cameraFovIntensity = SandevistanConfig.Bind<float>("Camera", "SandevistanFov", 2f,
			new ConfigDescription("Temporary camera field-of-view increase in degrees. Set to zero to disable it.", new AcceptableValueRange<float>(0f, 4f)));
		_visualQuality = SandevistanConfig.Bind<int>("Performance", "Quality", 2,
			new ConfigDescription("Visual quality: 1 low, 2 balanced, 3 high, 4 ultra. Controls trail density, snapshot count, and afterimage detail. Higher values use more memory.", new AcceptableValueRange<int>(1, 4)));
		_temporalFilterStrength = SandevistanConfig.Bind<float>("Visuals", "TemporalFilterStrength", 0.32f,
			new ConfigDescription("Strength of the camera-space temporal perception filter. Set to zero to disable its intensity.", new AcceptableValueRange<float>(0f, 0.5f)));
		_cameraClearance = SandevistanConfig.Bind<float>("Camera", "AfterimageCameraClearance", 0.45f,
			new ConfigDescription("Hide afterimage geometry that overlaps the camera's immediate space.", new AcceptableValueRange<float>(0.1f, 1.5f)));
		_temporalFilterColor = SandevistanConfig.Bind<string>("Visuals", "TemporalFilterColor", "#3CE87C", "Camera filter tint (hex, Edgerunners green).");
		_worldAmbientColor = SandevistanConfig.Bind<string>("Visuals", "WorldAmbientColor", "#0B2E1E", "Ambient world tint (hex, Edgerunners dark green).");
		_activationFlashColor = SandevistanConfig.Bind<string>("Visuals", "ActivationFlashColor", "#1FEFFF", "Activation/deactivation flash color (hex).");
		_glitchEnabled = SandevistanConfig.Bind<bool>("Visuals", "GlitchEffects", true,
			"Enable the Cyberpunk-style screen glitch while Sandevistan is active.");
		_glitchStrength = SandevistanConfig.Bind<float>("Visuals", "GlitchStrength", 0.6f,
			new ConfigDescription("Intensity of the screen-glitch interference. Ramps up as energy runs out and peaks before cyberpsychosis death. 0 disables it.", new AcceptableValueRange<float>(0f, 1f)));
		_cyberFxIntensity = SandevistanConfig.Bind<float>("Visuals", "CyberFxIntensity", 1f,
			new ConfigDescription("Speed lines, light tails and cyberpsychosis screen effects. 0 disables them; lower it if flashing images bother you.", new AcceptableValueRange<float>(0f, 1f)));
		_screenDistortion = SandevistanConfig.Bind<bool>("Visuals", "ScreenDistortion", true,
			"RGB split and slice tearing of the game image. Turn off if the screen looks wrong.");
		_hallucinationBonus = SandevistanConfig.Bind<float>("Cyberpsychosis", "HallucinationFrequencyBonus", 0.05f,
			new ConfigDescription("Percent added to how often V2 visions appear.", new AcceptableValueRange<float>(0f, 100f)));
		_maxHallucinations = SandevistanConfig.Bind<int>("Cyberpsychosis", "MaxHallucinations", 12,
			new ConfigDescription("Most standing visions at once; the oldest is replaced.", new AcceptableValueRange<int>(1, 20)));
		MigrateLegacyConfig();
		string normalizedPreset = NormalizeVisualPresetName(_visualPreset.Value);
		if (_visualPreset.Value != normalizedPreset)
		{
			_visualPreset.Value = normalizedPreset;
		}
		// Older configs saved Y as the activation key, which is now the menu key.
		if (_toggleKey.Value == _configMenuKey.Value)
		{
			_toggleKey.Value = KeyCode.LeftShift;
			if (_configMenuKey.Value == KeyCode.LeftShift)
			{
				_configMenuKey.Value = KeyCode.Y;
			}
		}

		TrackConfigEntry("VisualsEnabled", _visualsEnabled, ApplyVisualSettings);
		TrackConfigEntry("AfterimagesEnabled", _afterimagesEnabled, ApplyVisualSettings);
		TrackConfigEntry("WorldEffectsEnabled", _worldEffectsEnabled);
		TrackConfigEntry("TemporalFilterEnabled", _temporalFilterEnabled);
		TrackConfigEntry("ToggleKey", _toggleKey);
		TrackConfigEntry("EnemyWorldRatio", _targetTimeScale);
		TrackConfigEntry("PlayerSpeedRatio", _playerSpeedFactor);
		TrackConfigEntry("EnemySandevistanEnabled", _enemySandevistanEnabled);
		TrackConfigEntry("EnemySandevistanChance", _enemySandevistanChance);
		TrackConfigEntry("CyberpsychosisEnabled", _cyberpsychosisEnabled);
		TrackConfigEntry("CyberpsychosisChance", _cyberpsychosisChance);
		TrackConfigEntry("CyberpsychosisPlayerSpeed", _cyberpsychosisPlayerSpeed);
		TrackConfigEntry("CyberpsychosisDurationSeconds", _cyberpsychosisDuration);
		TrackConfigEntry("CyberpsychosisKillOnEmpty", _cyberpsychosisKillOnEmpty);
		TrackConfigEntry("CyberpsychosisLockoutSeconds", _cyberpsychosisLockoutSeconds);
		TrackConfigEntry("CoinRedirectDelaySeconds", _coinRedirectDelaySeconds);
		TrackConfigEntry("CapacitySeconds", _maxEnergySeconds);
		TrackConfigEntry("RechargeSeconds", _rechargeSeconds);
		TrackConfigEntry("SampleInterval", _trailInterval, ApplyVisualSettings);
		TrackConfigEntry("AfterimageLifetime", _fadeDuration, ApplyVisualSettings);
		TrackConfigEntry("AfterimageCount", _maxGhosts, ApplyVisualSettings);
		TrackConfigEntry("AfterimageSpacing", _ghostSpacing, ApplyVisualSettings);
		TrackConfigEntry("AfterimageOpacity", _ghostOpacity, ApplyVisualSettings);
		TrackConfigEntry("TrailIntensity", _ghostIntensity, ApplyVisualSettings);
		TrackConfigEntry("FadeExponent", _ghostFadeExponent, ApplyVisualSettings);
		TrackConfigEntry("AfterimageFadeDistance", _ghostFadeDistance, ApplyVisualSettings);
		TrackConfigEntry("AfterimageOffsetX", _ghostOffsetX, ApplyVisualSettings);
		TrackConfigEntry("AfterimageOffsetY", _ghostOffsetY, ApplyVisualSettings);
		TrackConfigEntry("AfterimageOffsetZ", _ghostOffsetZ, ApplyVisualSettings);
		TrackConfigEntry("AfterimagePitch", _ghostPitch, ApplyVisualSettings);
		TrackConfigEntry("AfterimageYaw", _ghostYaw, ApplyVisualSettings);
		TrackConfigEntry("AfterimageRoll", _ghostRoll, ApplyVisualSettings);
		TrackConfigEntry("AfterimageScale", _ghostScale, ApplyVisualSettings);
		TrackConfigEntry("TrailColor1", _trailColor1, ApplyVisualSettings);
		TrackConfigEntry("TrailColor2", _trailColor2, ApplyVisualSettings);
		TrackConfigEntry("TrailColor3", _trailColor3, ApplyVisualSettings);
		TrackConfigEntry("TrailColor4", _trailColor4, ApplyVisualSettings);
		TrackConfigEntry("TrailColor5", _trailColor5, ApplyVisualSettings);
		TrackConfigEntry("TrailColor6", _trailColor6, ApplyVisualSettings);
		TrackConfigEntry("VisualPreset", _visualPreset, ApplySelectedVisualPreset);
		TrackConfigEntry("SfxVolume", _sfxVolume, ApplyAudioSettings);
		TrackConfigEntry("ActivationFlashIntensity", _activationFlashIntensity);
		TrackConfigEntry("CameraFov", _cameraFovIntensity);
		TrackConfigEntry("VisualQuality", _visualQuality, ApplyVisualSettings);
		TrackConfigEntry("TemporalFilterStrength", _temporalFilterStrength);
		TrackConfigEntry("CameraClearance", _cameraClearance);
		TrackConfigEntry("TemporalFilterColor", _temporalFilterColor, ApplyVisualSettings);
		TrackConfigEntry("WorldAmbientColor", _worldAmbientColor, ApplyVisualSettings);
		TrackConfigEntry("ActivationFlashColor", _activationFlashColor, ApplyVisualSettings);
		TrackConfigEntry("GlitchChromaticAberration", _glitchChromaticAberration, ApplyVisualSettings);
		TrackConfigEntry("ChromaticAberrationIntensity", _chromaticAberrationIntensity, ApplyVisualSettings);
		TrackConfigEntry("ScreenTearIntensity", _screenTearIntensity, ApplyVisualSettings);
		TrackConfigEntry("AfterimageTrailMultiplier", _afterimageTrailMultiplier, ApplyVisualSettings);
		TrackConfigEntry("GlitchEffects", _glitchEnabled);
		TrackConfigEntry("GlitchStrength", _glitchStrength, ApplyVisualSettings);
		TrackConfigEntry("DebugLog", _debugLog);
		ApplyPhysicsSettings();
		ApplyVisualSettings();
		try
		{
			SandevistanSettingsModule.SyncAllFromSandevistanConfig();
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Sandevistan settings sync failed: " + exception.Message);
		}
		SandevistanConfig.Save();
		_configMenu = new SandevistanConfigMenu(_configMenuKey, _toggleKey);
		((Object)((Component)this).gameObject).hideFlags = (HideFlags)61;
		_origFixedDelta = Time.fixedDeltaTime > TimeEpsilon ? Time.fixedDeltaTime : 0.02f;
		_hasAppliedTimeSettings = false;
		_energyRemaining = Mathf.Clamp(_maxEnergySeconds.Value, 1f, 60f);
		_ghostShader = ResolveGhostShader();
		if (_ghostShader == null)
		{
			Logger.LogError((object)"No transparent Unity shader is available; afterimages are disabled.");
		}
		SetupAudio();
		SetupHarmony();
		SceneManager.sceneLoaded += OnSceneLoaded;
		Logger.LogInfo((object)("Sandevistan " + PluginVersion + " loaded with native world physics, isolated player velocity, and movement-mod compatibility safeguards."));
		}
		catch (Exception ex)
		{
			Logger.LogError("Sandevistan failed to initialize: " + ex);
			enabled = false;
		}
	}


	private static bool HasExistingConfigValues(string configPath)
	{
		if (string.IsNullOrEmpty(configPath) || !File.Exists(configPath))
		{
			return false;
		}

		try
		{
			foreach (string rawLine in File.ReadAllLines(configPath))
			{
				string line = rawLine.Trim();
				if (line.Length > 0
					&& !line.StartsWith("#", StringComparison.Ordinal)
					&& !line.StartsWith(";", StringComparison.Ordinal)
					&& line[0] != '['
					&& line.IndexOf('=') > 0)
				{
					return true;
				}
			}
		}
		catch (Exception exception)
		{
			Debug.LogWarning("[Sandevistan] Could not inspect the existing config file: " + exception.Message);
		}

		return false;
	}

	private void MigrateLegacyConfig()
	{
		if (_configExistedAtStartup)
		{
			return;
		}

		try
		{
			string currentConfigPath = SandevistanConfig.FilePath;
			if (string.IsNullOrEmpty(currentConfigPath))
			{
				return;
			}

			string configDirectory = Path.GetDirectoryName(currentConfigPath);
			if (string.IsNullOrEmpty(configDirectory))
			{
				return;
			}

			string legacyPath = Path.Combine(configDirectory, "com.example.ultrakill.sandevistan.cfg");
			if (!File.Exists(legacyPath))
			{
				return;
			}
			string section = null;
			int imported = 0;
			int skipped = 0;
			foreach (string rawLine in File.ReadAllLines(legacyPath))
			{
				string line = rawLine.Trim();
				if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)
					|| line.StartsWith(";", StringComparison.Ordinal))
				{
					continue;
				}

				if (line[0] == '[' && line[line.Length - 1] == ']')
				{
					section = line.Substring(1, line.Length - 2).Trim();
					continue;
				}

				int separator = line.IndexOf('=');
				if (separator <= 0 || string.IsNullOrEmpty(section))
				{
					continue;
				}

				string key = line.Substring(0, separator).Trim();
				string value = line.Substring(separator + 1).Trim();
				string targetKey = key;

				// These names were used by older published configs.
				if (section == "Enemies" && key == "SandevistanEnabled")
				{
					targetKey = "EnemySandevistanEnabled";
				}
				else if (section == "Cyberpsychosis" && key == "PlayerSpeedRatio")
				{
					targetKey = "CyberpsychosisPlayerSpeed";
				}

				if (section == "Trail" && key == "AfterimageScale"
					&& float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float oldScale))
				{
					float linearScale = Mathf.Clamp(oldScale * oldScale / 9f, 0.1f, 3f);
					value = linearScale.ToString("R", CultureInfo.InvariantCulture);
				}

				if (SandevistanConfig.TrySetFromString(section, targetKey, value))
				{
					imported++;
				}
				else
				{
					skipped++;
				}
			}

			if (imported > 0)
			{
				Logger.LogInfo("Imported " + imported + " compatible settings from legacy config; skipped " + skipped + ". The original file was preserved.");
			}
			else
			{
				Logger.LogWarning("Found the legacy Sandevistan config, but no compatible values could be imported. The original file was preserved.");
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Legacy Sandevistan config could not be imported: " + exception.Message + ". The current config will use defaults; the original file was preserved.");
		}
	}

	private bool _suppressConfigCallbacks;

	private void TrackConfigEntry<T>(string key, SandevistanConfig.ConfigEntry<T> entry, Action onChanged = null)
	{
		entry.SettingChanged += value =>
		{
			// Always refresh Thorn's displayed value, including values changed by a preset.
			// Suppression only prevents recursive runtime callbacks while applying a preset.
			SandevistanSettingsModule.SyncFromSandevistanConfig(key, value);
			if (_suppressConfigCallbacks)
			{
				return;
			}
			onChanged?.Invoke();
		};
	}

	internal static object GetConfigValue(string key)
	{
		SandevistanPlugin plugin = _instance;
		if (plugin == null)
		{
			return null;
		}

		return key switch
		{
			"ToggleKey" => plugin._toggleKey.Value,
			"VisualsEnabled" => plugin._visualsEnabled.Value,
			"AfterimagesEnabled" => plugin._afterimagesEnabled.Value,
			"WorldEffectsEnabled" => plugin._worldEffectsEnabled.Value,
			"TemporalFilterEnabled" => plugin._temporalFilterEnabled.Value,
			"EnemyWorldRatio" => plugin._targetTimeScale.Value,
			"PlayerSpeedRatio" => plugin._playerSpeedFactor.Value,
			"EnemySandevistanEnabled" => plugin._enemySandevistanEnabled.Value,
			"EnemySandevistanChance" => plugin._enemySandevistanChance.Value,
			"CyberpsychosisEnabled" => plugin._cyberpsychosisEnabled.Value,
			"CyberpsychosisChance" => plugin._cyberpsychosisChance.Value,
			"CyberpsychosisPlayerSpeed" => plugin._cyberpsychosisPlayerSpeed.Value,
			"CyberpsychosisDurationSeconds" => plugin._cyberpsychosisDuration.Value,
			"CyberpsychosisKillOnEmpty" => plugin._cyberpsychosisKillOnEmpty.Value,
			"CyberpsychosisLockoutSeconds" => plugin._cyberpsychosisLockoutSeconds.Value,
			"CoinRedirectDelaySeconds" => plugin._coinRedirectDelaySeconds.Value,
			"CapacitySeconds" => plugin._maxEnergySeconds.Value,
			"RechargeSeconds" => plugin._rechargeSeconds.Value,
			"SampleInterval" => plugin._trailInterval.Value,
			"AfterimageLifetime" => plugin._fadeDuration.Value,
			"AfterimageCount" => plugin._maxGhosts.Value,
			"AfterimageSpacing" => plugin._ghostSpacing.Value,
			"AfterimageOpacity" => plugin._ghostOpacity.Value,
			"TrailIntensity" => plugin._ghostIntensity.Value,
			"FadeExponent" => plugin._ghostFadeExponent.Value,
			"AfterimageFadeDistance" => plugin._ghostFadeDistance.Value,
			"AfterimageOffsetX" => plugin._ghostOffsetX.Value,
			"AfterimageOffsetY" => plugin._ghostOffsetY.Value,
			"AfterimageOffsetZ" => plugin._ghostOffsetZ.Value,
			"AfterimagePitch" => plugin._ghostPitch.Value,
			"AfterimageYaw" => plugin._ghostYaw.Value,
			"AfterimageRoll" => plugin._ghostRoll.Value,
			"AfterimageScale" => plugin._ghostScale.Value,
			"TrailColor1" => plugin._trailColor1.Value,
			"TrailColor2" => plugin._trailColor2.Value,
			"TrailColor3" => plugin._trailColor3.Value,
			"TrailColor4" => plugin._trailColor4.Value,
			"TrailColor5" => plugin._trailColor5.Value,
			"TrailColor6" => plugin._trailColor6.Value,
			"VisualPreset" => plugin._visualPreset.Value,
			"SfxVolume" => plugin._sfxVolume.Value,
			"ActivationFlashIntensity" => plugin._activationFlashIntensity.Value,
			"CameraFov" => plugin._cameraFovIntensity.Value,
			"VisualQuality" => plugin._visualQuality.Value,
			"TemporalFilterStrength" => plugin._temporalFilterStrength.Value,
			"CameraClearance" => plugin._cameraClearance.Value,
			"TemporalFilterColor" => plugin._temporalFilterColor.Value,
			"WorldAmbientColor" => plugin._worldAmbientColor.Value,
			"ActivationFlashColor" => plugin._activationFlashColor.Value,
			"GlitchChromaticAberration" => plugin._glitchChromaticAberration.Value,
			"ChromaticAberrationIntensity" => plugin._chromaticAberrationIntensity.Value,
			"ScreenTearIntensity" => plugin._screenTearIntensity.Value,
			"AfterimageTrailMultiplier" => plugin._afterimageTrailMultiplier.Value,
			"GlitchEffects" => plugin._glitchEnabled.Value,
			"GlitchStrength" => plugin._glitchStrength.Value,
			"DebugLog" => plugin._debugLog.Value,
			_ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown Sandevistan setting.")
		};
	}

	private static float ParseFiniteFloat(object value)
	{
		float parsed = Convert.ToSingle(value, CultureInfo.InvariantCulture);
		if (float.IsNaN(parsed) || float.IsInfinity(parsed))
		{
			throw new ArgumentOutOfRangeException(nameof(value), "Value must be finite.");
		}
		return parsed;
	}

	private static int ParseIntInvariant(object value)
	{
		return Convert.ToInt32(value, CultureInfo.InvariantCulture);
	}

	internal static void ApplyThornSetting(string key, object value)
	{
		SandevistanPlugin plugin = _instance;
		if (plugin == null || value == null)
		{
			return;
		}

		switch (key)
		{
			case "ToggleKey": plugin._toggleKey.Value = value is KeyCode keyCode ? keyCode : (KeyCode)Enum.Parse(typeof(KeyCode), Convert.ToString(value, CultureInfo.InvariantCulture)); break;
			case "VisualsEnabled": plugin._visualsEnabled.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			case "AfterimagesEnabled": plugin._afterimagesEnabled.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			case "WorldEffectsEnabled": plugin._worldEffectsEnabled.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			case "TemporalFilterEnabled": plugin._temporalFilterEnabled.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			case "EnemyWorldRatio": plugin._targetTimeScale.Value = ParseFiniteFloat(value); break;
			case "PlayerSpeedRatio": plugin._playerSpeedFactor.Value = ParseFiniteFloat(value); break;
			case "EnemySandevistanEnabled": plugin._enemySandevistanEnabled.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			case "EnemySandevistanChance": plugin._enemySandevistanChance.Value = ParseFiniteFloat(value); break;
			case "CyberpsychosisEnabled": plugin._cyberpsychosisEnabled.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			case "CyberpsychosisChance": plugin._cyberpsychosisChance.Value = ParseFiniteFloat(value); break;
			case "CyberpsychosisPlayerSpeed": plugin._cyberpsychosisPlayerSpeed.Value = ParseFiniteFloat(value); break;
			case "CyberpsychosisDurationSeconds": plugin._cyberpsychosisDuration.Value = ParseFiniteFloat(value); break;
			case "CyberpsychosisKillOnEmpty": plugin._cyberpsychosisKillOnEmpty.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			case "CyberpsychosisLockoutSeconds": plugin._cyberpsychosisLockoutSeconds.Value = ParseFiniteFloat(value); break;
			case "CoinRedirectDelaySeconds": plugin._coinRedirectDelaySeconds.Value = ParseFiniteFloat(value); break;
			case "CapacitySeconds": plugin._maxEnergySeconds.Value = ParseFiniteFloat(value); break;
			case "RechargeSeconds": plugin._rechargeSeconds.Value = ParseFiniteFloat(value); break;
			case "SampleInterval": plugin._trailInterval.Value = ParseFiniteFloat(value); break;
			case "AfterimageLifetime": plugin._fadeDuration.Value = ParseFiniteFloat(value); break;
			case "AfterimageCount": plugin._maxGhosts.Value = ParseIntInvariant(value); break;
			case "AfterimageSpacing": plugin._ghostSpacing.Value = ParseFiniteFloat(value); break;
			case "AfterimageOpacity": plugin._ghostOpacity.Value = ParseFiniteFloat(value); break;
			case "TrailIntensity": plugin._ghostIntensity.Value = ParseFiniteFloat(value); break;
			case "FadeExponent": plugin._ghostFadeExponent.Value = ParseFiniteFloat(value); break;
			case "AfterimageFadeDistance": plugin._ghostFadeDistance.Value = ParseFiniteFloat(value); break;
			case "AfterimageOffsetX": plugin._ghostOffsetX.Value = ParseFiniteFloat(value); break;
			case "AfterimageOffsetY": plugin._ghostOffsetY.Value = ParseFiniteFloat(value); break;
			case "AfterimageOffsetZ": plugin._ghostOffsetZ.Value = ParseFiniteFloat(value); break;
			case "AfterimagePitch": plugin._ghostPitch.Value = ParseFiniteFloat(value); break;
			case "AfterimageYaw": plugin._ghostYaw.Value = ParseFiniteFloat(value); break;
			case "AfterimageRoll": plugin._ghostRoll.Value = ParseFiniteFloat(value); break;
			case "AfterimageScale": plugin._ghostScale.Value = ParseFiniteFloat(value); break;
			case "TrailColor1": plugin._trailColor1.Value = value is Color colorTrailColor1 ? "#" + ColorUtility.ToHtmlStringRGB(colorTrailColor1) : Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "TrailColor2": plugin._trailColor2.Value = value is Color colorTrailColor2 ? "#" + ColorUtility.ToHtmlStringRGB(colorTrailColor2) : Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "TrailColor3": plugin._trailColor3.Value = value is Color colorTrailColor3 ? "#" + ColorUtility.ToHtmlStringRGB(colorTrailColor3) : Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "TrailColor4": plugin._trailColor4.Value = value is Color colorTrailColor4 ? "#" + ColorUtility.ToHtmlStringRGB(colorTrailColor4) : Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "TrailColor5": plugin._trailColor5.Value = value is Color colorTrailColor5 ? "#" + ColorUtility.ToHtmlStringRGB(colorTrailColor5) : Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "TrailColor6": plugin._trailColor6.Value = value is Color colorTrailColor6 ? "#" + ColorUtility.ToHtmlStringRGB(colorTrailColor6) : Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "VisualPreset": plugin._visualPreset.Value = Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "SfxVolume": plugin._sfxVolume.Value = ParseFiniteFloat(value); break;
			case "ActivationFlashIntensity": plugin._activationFlashIntensity.Value = ParseFiniteFloat(value); break;
			case "CameraFov": plugin._cameraFovIntensity.Value = ParseFiniteFloat(value); break;
			case "VisualQuality": plugin._visualQuality.Value = ParseIntInvariant(value); break;
			case "TemporalFilterStrength": plugin._temporalFilterStrength.Value = ParseFiniteFloat(value); break;
			case "CameraClearance": plugin._cameraClearance.Value = ParseFiniteFloat(value); break;
			case "TemporalFilterColor": plugin._temporalFilterColor.Value = value is Color colorTemporalFilterColor ? "#" + ColorUtility.ToHtmlStringRGB(colorTemporalFilterColor) : Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "WorldAmbientColor": plugin._worldAmbientColor.Value = value is Color colorWorldAmbientColor ? "#" + ColorUtility.ToHtmlStringRGB(colorWorldAmbientColor) : Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "ActivationFlashColor": plugin._activationFlashColor.Value = value is Color colorActivationFlashColor ? "#" + ColorUtility.ToHtmlStringRGB(colorActivationFlashColor) : Convert.ToString(value, CultureInfo.InvariantCulture); break;
			case "GlitchChromaticAberration": plugin._glitchChromaticAberration.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			case "ChromaticAberrationIntensity": plugin._chromaticAberrationIntensity.Value = ParseFiniteFloat(value); break;
			case "ScreenTearIntensity": plugin._screenTearIntensity.Value = ParseFiniteFloat(value); break;
			case "AfterimageTrailMultiplier": plugin._afterimageTrailMultiplier.Value = ParseFiniteFloat(value); break;
			case "GlitchEffects": plugin._glitchEnabled.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			case "GlitchStrength": plugin._glitchStrength.Value = ParseFiniteFloat(value); break;
			case "DebugLog": plugin._debugLog.Value = Convert.ToBoolean(value, CultureInfo.InvariantCulture); break;
			default: throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown Sandevistan setting.");
		}
	}

	private static Color ParseColor(string value, Color fallback)
	{
		return !string.IsNullOrWhiteSpace(value) && ColorUtility.TryParseHtmlString(value, out Color parsed)
			? parsed
			: fallback;
	}

	private void ApplyAudioSettings()
	{
		if (_activeAudio != null)
		{
			_activeAudio.volume = _cyberpsychosisActive ? _sfxVolume.Value : _sfxVolume.Value * 0.85f;
		}
	}

	private static string NormalizeVisualPresetName(string preset)
	{
		switch (preset)
		{
			case "Minimal":
			case "Low":
				return "Minima";
			case "Balanced":
			case "Medium":
				return "Media";
			case "High":
			case "Ultra":
				return "Alta";
			case "Cyberpsycho":
				return "EdgeRunners";
			case "Minima":
			case "Media":
			case "Alta":
			case "EdgeRunners":
				return preset;
			default:
				return "Media";
		}
	}

	private void ApplySelectedVisualPreset()
	{
		bool previousSuppression = _suppressConfigCallbacks;
		_suppressConfigCallbacks = true;
		try
		{
			string preset = NormalizeVisualPresetName(_visualPreset.Value);
			if (_visualPreset.Value != preset)
			{
				_visualPreset.Value = preset;
			}
			ApplyVisualPreset(preset);
		}
		finally
		{
			_suppressConfigCallbacks = previousSuppression;
		}

		ApplyVisualSettings();
	}

	private void ApplyVisualSettings()
	{
		// Presets are applied only when the preset itself changes. Reapplying one
		// here would overwrite every manual visual adjustment on the next edit.
		Palette[0] = ParseColor(_trailColor1.Value, new Color(1f, 0.96f, 0.37f, 1f));
		Palette[1] = ParseColor(_trailColor2.Value, new Color(0.24f, 1f, 0.43f, 1f));
		Palette[2] = ParseColor(_trailColor3.Value, new Color(0.09f, 0.78f, 1f, 1f));
		Palette[3] = ParseColor(_trailColor4.Value, new Color(0.71f, 0.29f, 1f, 1f));
		Palette[4] = ParseColor(_trailColor5.Value, new Color(1f, 0f, 1f, 1f));
		Palette[5] = ParseColor(_trailColor6.Value, new Color(0f, 1f, 1f, 1f));

		SandevistanEnemyAfterimage.Configure(new SandevistanTrailSettings
		{
			Enabled = _visualsEnabled.Value && _afterimagesEnabled.Value,
			SampleInterval = Mathf.Clamp(_trailInterval.Value, 0.02f, 0.2f),
			Lifetime = Mathf.Clamp(_fadeDuration.Value, 0.08f, 2f),
			SnapshotCount = Mathf.Clamp(_maxGhosts.Value, 1, 150),
			Spacing = Mathf.Clamp(_ghostSpacing.Value, 0.05f, 2f),
			Opacity = Mathf.Clamp01(_ghostOpacity.Value),
			Intensity = Mathf.Clamp(_ghostIntensity.Value, 0.5f, 3f),
			FadeExponent = Mathf.Clamp(_ghostFadeExponent.Value, 0.5f, 4f),
			FadeDistance = Mathf.Clamp(_ghostFadeDistance.Value, 0f, 100f),
			Scale = Mathf.Clamp(_ghostScale.Value, 0.1f, 3f),
			Offset = new Vector3(
				Mathf.Clamp(_ghostOffsetX.Value, -5f, 5f),
				Mathf.Clamp(_ghostOffsetY.Value, -5f, 5f),
				Mathf.Clamp(_ghostOffsetZ.Value, -5f, 5f)),
			Rotation = Quaternion.Euler(
				Mathf.Clamp(_ghostPitch.Value, -45f, 45f),
				Mathf.Clamp(_ghostYaw.Value, -45f, 45f),
				Mathf.Clamp(_ghostRoll.Value, -45f, 45f)),
			Quality = Mathf.Clamp(_visualQuality.Value, 1, 4),
			Colors = (Color[])Palette.Clone()
		});
		_temporalFilterTint = ParseColor(_temporalFilterColor.Value, new Color(0.24f, 0.91f, 0.49f, 1f));
		_worldAmbientTint = ParseColor(_worldAmbientColor.Value, new Color(0.04f, 0.18f, 0.12f, 1f));
		_activationFlashTint = ParseColor(_activationFlashColor.Value, new Color(0.12f, 0.95f, 1f, 1f));
		if (_temporalCameraFilter != null)
		{
			_temporalCameraFilter.SetTint(_temporalFilterTint);
		}
	}

	/// <summary>
	/// Applies a full visual preset profile. Presets override the individual
	/// config values so a single pick changes trail, glitch, and screen style.
	/// Presets: Minima, Media, Alta, EdgeRunners.
	/// </summary>
	private void ApplyVisualPreset(string preset)
	{
		preset = NormalizeVisualPresetName(preset);
		switch (preset)
		{
			case "Minima":
				_trailInterval.Value = 0.1f;
				_fadeDuration.Value = 0.3f;
				_maxGhosts.Value = 10;
				_ghostSpacing.Value = 0.5f;
				_ghostOpacity.Value = 0.5f;
				_ghostIntensity.Value = 1f;
				_ghostFadeExponent.Value = 4f;
				_ghostFadeDistance.Value = 15f;
				_ghostScale.Value = 1f;
				_visualQuality.Value = 1;
				_temporalFilterStrength.Value = 0.1f;
				_glitchChromaticAberration.Value = false;
				_chromaticAberrationIntensity.Value = 0f;
				_screenTearIntensity.Value = 0f;
				_afterimageTrailMultiplier.Value = 0.5f;
				break;

			case "Alta":
				_trailInterval.Value = 0.025f;
				_fadeDuration.Value = 1.6f;
				_maxGhosts.Value = 120;
				_ghostSpacing.Value = 0.12f;
				_ghostOpacity.Value = 0.85f;
				_ghostIntensity.Value = 2f;
				_ghostFadeExponent.Value = 2f;
				_ghostFadeDistance.Value = 50f;
				_ghostScale.Value = 1.1f;
				_visualQuality.Value = 3;
				_temporalFilterStrength.Value = 0.4f;
				_glitchChromaticAberration.Value = true;
				_chromaticAberrationIntensity.Value = 0.4f;
				_screenTearIntensity.Value = 0.3f;
				_afterimageTrailMultiplier.Value = 1.2f;
				break;

			case "EdgeRunners":
				// EdgeRunners: máximo detalle visual y efectos especiales.
				_trailInterval.Value = 0.02f;
				_fadeDuration.Value = 2f;
				_maxGhosts.Value = 150;
				_ghostSpacing.Value = 0.05f;
				_ghostOpacity.Value = 1f;
				_ghostIntensity.Value = 3f;
				_ghostFadeExponent.Value = 1.2f;
				_ghostFadeDistance.Value = 100f;
				_ghostScale.Value = 1.3f;
				_visualQuality.Value = 4;
				_temporalFilterStrength.Value = 0.5f;
				_glitchChromaticAberration.Value = true;
				_chromaticAberrationIntensity.Value = 0.9f;
				_screenTearIntensity.Value = 0.8f;
				_afterimageTrailMultiplier.Value = 1.8f;
				break;

			case "Media":
			default:
				_trailInterval.Value = 0.03f;
				_fadeDuration.Value = 1.2f;
				_maxGhosts.Value = 96;
				_ghostSpacing.Value = 0.2f;
				_ghostOpacity.Value = 0.9f;
				_ghostIntensity.Value = 1.6f;
				_ghostFadeExponent.Value = 2f;
				_ghostFadeDistance.Value = 30f;
				_ghostScale.Value = 1f;
				_visualQuality.Value = 2;
				_temporalFilterStrength.Value = 0.32f;
				_glitchChromaticAberration.Value = false;
				_chromaticAberrationIntensity.Value = 0.2f;
				_screenTearIntensity.Value = 0.15f;
				_afterimageTrailMultiplier.Value = 1f;
				break;
		}

		// Paleta por preset.
		switch (preset)
		{
			case "Minima":
				_trailColor1.Value = "#FFFFFF";
				_trailColor2.Value = "#D0D0D0";
				_trailColor3.Value = "#A0A0A0";
				_trailColor4.Value = "#707070";
				_trailColor5.Value = "#505050";
				_trailColor6.Value = "#303030";
				break;
			case "EdgeRunners":
				// Paleta Edgerunners agresiva: amarillo->verde->cian->violeta->magenta->rosa.
				_trailColor1.Value = "#FFF45E";
				_trailColor2.Value = "#3DFF6E";
				_trailColor3.Value = "#17C8FF";
				_trailColor4.Value = "#B44BFF";
				_trailColor5.Value = "#FF00FF";
				_trailColor6.Value = "#FF2A6D";
				break;
			case "Alta":
				_trailColor1.Value = "#FFF45E";
				_trailColor2.Value = "#3DFF6E";
				_trailColor3.Value = "#17C8FF";
				_trailColor4.Value = "#B44BFF";
				_trailColor5.Value = "#7A5CFF";
				_trailColor6.Value = "#00FFFF";
				break;
			case "Media":
			default:
				_trailColor1.Value = "#FFF45E";
				_trailColor2.Value = "#3DFF6E";
				_trailColor3.Value = "#17C8FF";
				_trailColor4.Value = "#B44BFF";
				_trailColor5.Value = "#FF00FF";
				_trailColor6.Value = "#00FFFF";
				break;
		}
	}

	private void OnDisable()
	{
		StopForShutdown();
	}

	private void OnDestroy()
	{
		_hallucinations.Shutdown();
		_configMenu?.Destroy();
		_ribbon.Destroy();
		_cyberFx.Destroy();
		if (_screenGlitch != null)
		{
			UnityEngine.Object.Destroy(_screenGlitch);
			_screenGlitch = null;
			_screenGlitchCamera = null;
		}
		Patches.CancelAllPendingPlayerInvokes();
		SceneManager.sceneLoaded -= OnSceneLoaded;
		StopForShutdown();
		SandevistanGroundState.Clear();
		SandevistanPlayerVelocityScaler.Clear();
		if (_harmony != null)
		{
			_harmony.UnpatchSelf();
		}
		CleanupGhosts();
		DestroyGhostMaterials();
		if (_ownsTemporalCameraFilter && _temporalCameraFilter != null)
		{
			UnityEngine.Object.Destroy(_temporalCameraFilter);
		}
		if (_ownsGlitchFilter && _glitchCameraFilter != null)
		{
			UnityEngine.Object.Destroy(_glitchCameraFilter);
			_glitchCameraFilter = null;
			_glitchFilterCamera = null;
			_ownsGlitchFilter = false;
		}
		DestroyAudioClips();
		if (_instance == this)
		{
			_instance = null;
		}
	}

	private void StopForShutdown()
	{
		if (IsActive)
		{
			SetActive(on: false, playSound: false);
		}
		else
		{
			SandevistanPlayerVelocityScaler.Restore();
		}
		RestoreSourceBhop();
		_ribbon.Clear();
		if (_screenGlitch != null)
		{
			_screenGlitch.SetLevels(0f, 0f);
			_screenGlitch.enabled = false;
		}
		if (_temporalCameraFilter != null)
		{
			_temporalCameraFilter.Hide();
		}
		if (_glitchCameraFilter != null)
		{
			_glitchCameraFilter.Configure(false, 0f);
		}
		if (_ownsTemporalCameraFilter && _temporalCameraFilter != null)
		{
			UnityEngine.Object.Destroy(_temporalCameraFilter);
			_temporalCameraFilter = null;
			_temporalFilterCamera = null;
			_ownsTemporalCameraFilter = false;
		}
		if (_ownsGlitchFilter && _glitchCameraFilter != null)
		{
			UnityEngine.Object.Destroy(_glitchCameraFilter);
			_glitchCameraFilter = null;
			_glitchFilterCamera = null;
			_ownsGlitchFilter = false;
		}
	}

	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		if (mode != LoadSceneMode.Single)
		{
			TryPatchPlayerClasses();
			return;
		}

		_configMenu?.Close();
		SandevistanGameBridge.ClearLockedInputState();
		_hallucinations.Clear();
		Patches.CancelAllPendingPlayerInvokes();
		if (IsActive)
		{
			StopForSceneChange(sceneReplaced: true);
		}

		SandevistanPlayerVelocityScaler.Clear();
		SandevistanGroundState.Clear();
		_player = null;
		CleanupGhosts();
		DestroyGhostMaterials();
		_playerRenderers = null;
		_playerCamera = null;
		_playerModelRoot = null;
		if (_screenGlitch != null)
		{
			UnityEngine.Object.Destroy(_screenGlitch);
			_screenGlitch = null;
			_screenGlitchCamera = null;
		}
		_ghostCaptureLogged = false;
		RestoreGhostSkinStates();
		_warnedSnapshotFailure = false;
		_lockoutUntil = 0f;
		_glitchDeathFlashUntil = 0f;
		_deactivationStartedAt = 0f;
		RestorePlayerAnimatorTiming();
		TryPatchPlayerClasses();
	}

	private void StopForSceneChange(bool sceneReplaced)
	{
		CaptureExternalTimeSettings();
		RebasePlayerWeaponTimeSinceFields();
		IsActive = false;
		_cyberpsychosisActive = false;
		_cyberpsychosisAudioPaused = false;
		_cyberpsychosisAudioStarted = false;
		SandevistanEnemyBoost.ClearAll();
		SandevistanPlayerVelocityScaler.Restore();
		RecycleActiveGhosts();
		RestorePlayerAnimatorTiming();
		if (_activeAudio != null)
		{
			_activeAudio.Stop();
		}
		bool keepPause = !sceneReplaced && Time.timeScale <= TimeEpsilon;
		Time.timeScale = keepPause ? 0f : _origTimeScale;
		Time.fixedDeltaTime = _origFixedDelta;
		_hasAppliedTimeSettings = false;
		RestoreSourceBhop();
		_deactivationStartedAt = Time.unscaledTime;
		RestoreCameraFov();
		if (sceneReplaced)
		{
			// Scene loading has already replaced RenderSettings. Do not write the old scene's colors into the new scene.
			_worldShiftApplied = false;
		}
		else
		{
			RestoreWorldColorShift();
		}
		_ribbon.Clear();
		if (_screenGlitch != null)
		{
			_screenGlitch.SetLevels(0f, 0f);
			_screenGlitch.enabled = false;
		}
		if (_temporalCameraFilter != null)
		{
			_temporalCameraFilter.Hide();
		}
		if (_glitchCameraFilter != null)
		{
			_glitchCameraFilter.Configure(false, 0f);
		}
	}

	private void Update()
	{
		SandevistanGroundState.Sample();
		SandevistanGroundState.TickPlayerTimers();
		SandevistanGroundState.LogTick();

		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Invalid comparison between Unknown and I4
		if (!_timestopperHooksInstalled && Time.unscaledTime >= _nextTimestopperHookRetryTime)
		{
			_nextTimestopperHookRetryTime = Time.unscaledTime + 1f;
			TryPatchTimestopperTimeProvider();
		}
		if (!_playerPatched && !_playerPatchAttempted &&
			Time.unscaledTime >= _nextPatchRetryTime)
		{
			_nextPatchRetryTime = Time.unscaledTime + 1f;
			TryPatchPlayerClasses();
		}
		if (IsActive &&
			((Object)(object)_player == (Object)null || !_player.activeInHierarchy || PlayerActorNeedsRefresh()))
		{
			EnsurePlayer();
		}
		_configMenu?.HandleInput();
		if (_toggleKey != null && Input.GetKeyDown(_toggleKey.Value) && (int)Cursor.lockState == 1 && (_configMenu == null || !_configMenu.IsOpen))
		{
			// Cyberpsychosis is mandatory for its full duration; it cannot be toggled off.
			if (!IsActive || !_cyberpsychosisActive)
			{
				SetActive(!IsActive, playSound: true);
			}
		}
		if (IsActive)
		{
			KeepSourceBhopSuspended();
		}
		if (IsActive && (IsExternalTimestopperActive() || Physics.simulationMode != SimulationMode.FixedUpdate))
		{
			Logger.LogWarning("Another mod took control of time or physics simulation. Sandevistan is shutting down to preserve native physics.");
			SetActive(on: false, playSound: false);
		}
		if (IsActive && ((Object)(object)_player == (Object)null || !_player.activeInHierarchy))
		{
			SetActive(on: false, playSound: false);
		}
		if (IsActive)
		{
			// Player always runs at real-time speed (1.0).
			PlayerDeltaFactor = 1f;
			PlayerFixedDeltaFactor = 1f;
			if (Time.timeScale > TimeEpsilon)
			{
				_playerTime += Time.unscaledDeltaTime * PlayerDeltaFactor;
				_playerWeaponTime += Time.unscaledDeltaTime;
			}
			if (Time.timeScale > TimeEpsilon)
			{
				UpdatePlayerAnimatorTiming();
			}
			else
			{
				RestorePlayerAnimatorTiming();
			}
			SyncCyberpsychosisAudio();
			if (Time.timeScale > TimeEpsilon && (!_cyberpsychosisActive || _cyberpsychosisClip == null))
			{
				_energyRemaining = Mathf.Max(0f, _energyRemaining - Time.unscaledDeltaTime);
			}
			if (_cyberpsychosisActive && _cyberpsychosisClip != null)
			{
				UpdateCyberpsychosisAudioCompletion();
			}
			else if (Time.timeScale > TimeEpsilon && _energyRemaining <= 0f)
			{
				if (_cyberpsychosisActive)
				{
					if (_cyberpsychosisKillOnEmpty.Value)
					{
						TriggerCyberpsychosisDeath();
					}
					else
					{
						ForceCyberpsychosisLockout();
					}
				}
				else
				{
					SetActive(on: false, playSound: true);
				}
			}
			if (IsActive && _visualsEnabled.Value && _worldEffectsEnabled.Value)
			{
				if (!_worldShiftApplied)
				{
					ApplyWorldColorShift();
				}
				UpdateWorldColorShift();
			}
			else if (_worldShiftApplied)
			{
				RestoreWorldColorShift();
			}
			if (IsActive && _visualsEnabled.Value && _afterimagesEnabled.Value && Time.unscaledTime >= _nextGhostTime)
			{
				TrySpawnGhost();
			}
		}
		else
		{
			RestorePlayerAnimatorTiming();
			if (Time.timeScale > TimeEpsilon)
			{
				float maxEnergy = Mathf.Clamp(_maxEnergySeconds.Value, 1f, 60f);
				float rechargeRate = maxEnergy / Mathf.Clamp(_rechargeSeconds.Value, 1f, 120f);
				_energyRemaining = Mathf.Min(maxEnergy, _energyRemaining + Time.unscaledDeltaTime * rechargeRate);
			}
		}
		UpdateGhosts();
	}

	private bool PsychoActive => IsActive && _cyberpsychosisActive;

	// Remaining energy as 0..1, against the cyberpsychosis length while it runs.
	private float BreathRatio()
	{
		float total = PsychoActive
			? (_cyberpsychosisClip != null ? _cyberpsychosisClip.length : Mathf.Clamp(_cyberpsychosisDuration.Value, 1f, 300f))
			: Mathf.Clamp(_maxEnergySeconds.Value, 1f, 60f);
		return Mathf.Clamp01(_energyRemaining / total);
	}

	private float PsychoProgress()
	{
		if (!PsychoActive)
		{
			return 0f;
		}
		float total = _cyberpsychosisClip != null
			? _cyberpsychosisClip.length
			: Mathf.Clamp(_cyberpsychosisDuration.Value, 1f, 300f);
		return Mathf.Clamp01(1f - _energyRemaining / total);
	}

	internal static float ProjectileTrailAmount => _instance != null && _instance._afterimagesEnabled.Value
		? _instance.CyberFxAmount()
		: 0f;

	private float CyberFxAmount()
	{
		return _visualsEnabled.Value ? Mathf.Clamp01(_cyberFxIntensity.Value) : 0f;
	}

	private void UpdateCyberFx()
	{
		bool paused = Time.timeScale <= TimeEpsilon;
		float amount = CyberFxAmount();
		float progress = PsychoProgress();
		_cyberFx.Tick(PsychoActive && !paused, progress);

		float split = 0f;
		float tear = 0f;
		if (!paused && _screenDistortion.Value)
		{
			float sinceChange = Time.unscaledTime - (IsActive ? _activationStartedAt : _deactivationStartedAt);
			if (IsActive || _deactivationStartedAt > 0f)
			{
				float burst = 1f - SandevistanFx.EaseOutCubic(sinceChange / 0.4f);
				split = burst;
				tear = burst * 0.7f;
			}
			if (PsychoActive)
			{
				split = Mathf.Max(split, 0.2f + 0.25f * progress + 0.35f * _cyberFx.Heartbeat + 0.5f * _cyberFx.Spasm);
				tear = Mathf.Max(tear, 0.08f + 0.25f * progress + 0.65f * _cyberFx.Spasm);
			}
			if (Time.unscaledTime < _glitchDeathFlashUntil)
			{
				split = 1f;
				tear = 1f;
			}
			else
			{
				if (_glitchChromaticAberration.Value && IsActive)
				{
					split = Mathf.Max(split, Mathf.Clamp01(_chromaticAberrationIntensity.Value));
				}
				float tearScale = Mathf.Clamp(_screenTearIntensity.Value, 0f, 1f) / 0.15f;
				tear = Mathf.Clamp01(tear * tearScale);
			}
		}

		Camera camera = ResolvePlayerCamera();
		bool wantGlitch = (split > 0f || tear > 0f) && amount > 0f;
		if (camera != null && wantGlitch && (_screenGlitch == null || camera != _screenGlitchCamera))
		{
			if (_screenGlitch != null)
			{
				UnityEngine.Object.Destroy(_screenGlitch);
			}
			_screenGlitchCamera = camera;
			_screenGlitch = camera.GetComponent<ScreenGlitchFilter>() ?? camera.gameObject.AddComponent<ScreenGlitchFilter>();
		}
		if (_screenGlitch != null)
		{
			_screenGlitch.SetLevels(split * amount, tear * amount);
			// A disabled component skips OnRenderImage and its extra blit.
			_screenGlitch.enabled = wantGlitch;
		}

		if (IsActive && !paused && _player != null && camera != null && _afterimagesEnabled.Value)
		{
			Color head = PsychoActive ? new Color(1f, 0.05f, 0.25f) : Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.35f, 1f), 0.8f, 1f);
			Color tail = PsychoActive ? new Color(1f, 0.9f, 0.1f) : Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.35f + 0.35f, 1f), 0.9f, 1f);
			_ribbon.Tick(_player.transform.position, camera.transform.right, head, tail, amount, PsychoActive ? 0.08f + 0.2f * _cyberFx.Spasm : 0f);
		}
		else if (!paused)
		{
			_ribbon.Clear();
		}
	}

	private void DrawCyberFx()
	{
		float amount = CyberFxAmount();
		if (Time.timeScale <= TimeEpsilon || Event.current.type != EventType.Repaint)
		{
			return;
		}
		if (IsActive)
		{
			_cyberFx.DrawFlicker(amount, Time.unscaledTime - _activationStartedAt, _activationFlashTint);
			_cyberFx.DrawLowBreath(amount, BreathRatio());
		}
		else
		{
			if (_deactivationStartedAt > 0f)
			{
				_cyberFx.DrawFlicker(amount, Time.unscaledTime - _deactivationStartedAt, _activationFlashTint);
			}
			return;
		}
		float burst = 1f - SandevistanFx.Smooth((Time.unscaledTime - _activationStartedAt) / 0.9f);
		Color lines = PsychoActive ? new Color(1f, 0.1f, 0.3f) : _activationFlashTint;
		_cyberFx.DrawSpeedLines(amount * Mathf.Clamp01(0.3f + 0.7f * burst + 0.5f * _cyberFx.Heartbeat), lines);
		if (PsychoActive)
		{
			_cyberFx.DrawPsychosis(amount, PsychoProgress(), _energyRemaining);
		}
	}

	private void OnGUI()
	{
		DrawCyberFx();
		DrawActivationPulse();
		EnsureHudStyles();
		DrawActivationBanner();
		_configMenu?.Draw();
	}


	private void UpdateTemporalCameraFilter()
	{
		if (!IsActive || !_visualsEnabled.Value || !_temporalFilterEnabled.Value)
		{
			if (_temporalCameraFilter != null)
			{
				_temporalCameraFilter.Configure(false, 0f, 0f);
			}
			return;
		}

		Camera camera = ResolvePlayerCamera();
		if (camera == null)
		{
			if (_temporalCameraFilter != null)
			{
				_temporalCameraFilter.Configure(false, 0f, 0f);
			}
			return;
		}

		if (camera != _temporalFilterCamera || _temporalCameraFilter == null)
		{
			if (_ownsTemporalCameraFilter && _temporalCameraFilter != null)
			{
				UnityEngine.Object.Destroy(_temporalCameraFilter);
			}
			_temporalFilterCamera = camera;
			_temporalCameraFilter = camera.GetComponent<TemporalCameraFilter>();
			_ownsTemporalCameraFilter = false;
			if (_temporalCameraFilter == null)
			{
				_temporalCameraFilter = camera.gameObject.AddComponent<TemporalCameraFilter>();
				_ownsTemporalCameraFilter = true;
			}
		}

		_temporalCameraFilter.SetTint(PsychoActive
			? Color.Lerp(new Color(0.75f, 0f, 0.15f, 1f), new Color(1f, 0.1f, 0.45f, 1f), _cyberFx.Heartbeat)
			: _temporalFilterTint);
		_temporalCameraFilter.Configure(
			true,
			Mathf.Clamp(_temporalFilterStrength.Value, 0f, 0.5f),
			Time.unscaledTime - _activationStartedAt);
	}

	// Interferencia de pantalla tipo Edgerunners: ruido + sacudida mientras
	// Sandevistan está activo, rampa en el momento peak (energía por agotarse)
	// y flash máximo justo antes de la muerte por cyberpsychosis.
	private void UpdateGlitchEffect()
	{
		bool visuals = _visualsEnabled.Value && _glitchEnabled.Value &&
			_glitchStrength.Value > 0f;
		bool deathFlash = Time.unscaledTime < _glitchDeathFlashUntil;
		float offAge = Time.unscaledTime - _deactivationStartedAt;
		bool offBurst = !IsActive && _deactivationStartedAt > 0f && offAge < 0.25f;
		if (!visuals || (!IsActive && !deathFlash && !offBurst))
		{
			if (_glitchCameraFilter != null)
			{
				_glitchCameraFilter.Configure(false, 0f);
			}
			return;
		}

		Camera camera = ResolvePlayerCamera();
		if (camera == null)
		{
			if (_glitchCameraFilter != null)
			{
				_glitchCameraFilter.Configure(false, 0f);
			}
			return;
		}

		if (camera != _glitchFilterCamera || _glitchCameraFilter == null)
		{
			if (_ownsGlitchFilter && _glitchCameraFilter != null)
			{
				UnityEngine.Object.Destroy(_glitchCameraFilter);
			}
			_glitchFilterCamera = camera;
			_glitchCameraFilter = camera.GetComponent<GlitchCameraFilter>();
			_ownsGlitchFilter = false;
			if (_glitchCameraFilter == null)
			{
				_glitchCameraFilter = camera.gameObject.AddComponent<GlitchCameraFilter>();
				_ownsGlitchFilter = true;
			}
		}

		float strength = Mathf.Clamp01(_glitchStrength.Value);
		float intensity;
		if (deathFlash)
		{
			intensity = 1f; // pico al terminar la cyberpsychosis
		}
		else if (!IsActive)
		{
			intensity = 0.55f * strength * (1f - SandevistanFx.EaseOutCubic(offAge / 0.25f));
		}
		else
		{
			float maxEnergy = _cyberpsychosisActive && _cyberpsychosisClip != null
				? _cyberpsychosisClip.length
				: Mathf.Clamp(_maxEnergySeconds.Value, 1f, 60f);
			float energyRatio = Mathf.Clamp01(_energyRemaining / maxEnergy);
			float peakRamp = SandevistanFx.Smooth((0.4f - energyRatio) / 0.4f);
			float ignition = 0.5f * (1f - SandevistanFx.EaseOutCubic((Time.unscaledTime - _activationStartedAt) / 0.35f));
			float psychoFloor = _cyberpsychosisActive ? 0.3f : 0f;
			intensity = Mathf.Clamp01(strength * (0.14f + peakRamp * 0.85f + ignition + psychoFloor));
		}

		_glitchCameraFilter.SetBreath(IsActive ? BreathRatio() : 1f);
		_glitchCameraFilter.Configure(true, intensity);
	}

	private void DrawActivationPulse()
	{
		if (!_visualsEnabled.Value || Event.current.type != EventType.Repaint)
		{
			return;
		}

		float intensity = Mathf.Clamp(_activationFlashIntensity.Value, 0f, 1f);
		if (intensity <= 0f)
		{
			return;
		}

		if (!IsActive && _deactivationStartedAt <= 0f)
		{
			return;
		}
		float age = Mathf.Max(0f, Time.unscaledTime - (IsActive ? _activationStartedAt : _deactivationStartedAt));
		float duration = IsActive ? 0.45f : 0.35f;
		if (age >= duration)
		{
			return;
		}

		Color color = IsActive
			? _activationFlashTint
			: Color.Lerp(_activationFlashTint, new Color(0.08f, 0.25f, 1f, 1f), 0.35f);
		Color previousColor = GUI.color;

		// Three staggered frames: they expand from the centre on activation and
		// collapse back toward it on deactivation.
		for (int ring = 0; ring < 3; ring++)
		{
			float t = (age - ring * 0.05f) / (duration - 0.1f);
			if (t <= 0f || t >= 1f)
			{
				continue;
			}
			float eased = SandevistanFx.EaseOutCubic(t);
			float scale = IsActive ? Mathf.Lerp(0.35f, 1.08f, eased) : Mathf.Lerp(1.08f, 0.55f, eased);
			float width = Screen.width * scale;
			float height = Screen.height * scale;
			Rect frame = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
			color.a = (1f - t) * (1f - t) * 0.45f * intensity;
			DrawFrame(frame, Mathf.Lerp(8f, 1f, eased), color);
		}

		// Edge glow that decays with the shockwave.
		float fade = 1f - SandevistanFx.EaseOutCubic(age / duration);
		color.a = fade * 0.2f * intensity;
		DrawFrame(new Rect(0f, 0f, Screen.width, Screen.height), Mathf.Lerp(1f, 18f, fade), color);
		GUI.color = previousColor;
	}

	private static void DrawFrame(Rect r, float thickness, Color color)
	{
		DrawHudRect(new Rect(r.x, r.y, r.width, thickness), color);
		DrawHudRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), color);
		DrawHudRect(new Rect(r.x, r.y + thickness, thickness, r.height - thickness * 2f), color);
		DrawHudRect(new Rect(r.xMax - thickness, r.y + thickness, thickness, r.height - thickness * 2f), color);
	}

	private void EnsureHudStyles()
	{
		if (_hudTextStyle == null)
		{
			_hudTextStyle = new GUIStyle(GUI.skin.label)
			{
				fontSize = 10,
				fontStyle = FontStyle.Bold,
				alignment = TextAnchor.MiddleLeft
			};
		}
		if (_activationStyle == null)
		{
			_activationStyle = new GUIStyle(GUI.skin.label)
			{
				fontSize = 16,
				fontStyle = FontStyle.Bold,
				alignment = TextAnchor.MiddleCenter
			};
		}
	}

	private void DrawActivationBanner()
	{
		if (!IsActive || Event.current.type != EventType.Repaint || (_cyberpsychosisActive && CyberFxAmount() > 0f))
		{
			return;
		}

		const float total = 1.3f;
		float age = Mathf.Max(0f, Time.unscaledTime - _activationStartedAt);
		if (age >= total)
		{
			return;
		}

		float open = SandevistanFx.EaseOutBack(age / 0.22f);
		float exit = SandevistanFx.Smooth((age - (total - 0.3f)) / 0.3f);
		float fade = SandevistanFx.Smooth(age / 0.08f) * (1f - exit);
		float fullWidth = Mathf.Min(390f, Screen.width - 32f);
		float width = fullWidth * Mathf.Max(0.02f, open);
		float x = (Screen.width - width) * 0.5f;
		float y = Screen.height * 0.16f - exit * 14f;

		Color accent = _cyberpsychosisActive ? new Color(1f, 0.12f, 0.35f, fade) : new Color(ActivationAccentTint.r, ActivationAccentTint.g, ActivationAccentTint.b, fade);
		DrawHudRect(new Rect(x, y, width, 48f), new Color(0.008f, 0.018f, 0.04f, fade * 0.82f));
		DrawHudRect(new Rect(x, y, width, 2f), accent);
		float underline = Mathf.Max(0f, width - 32f) * SandevistanFx.EaseOutCubic((age - 0.1f) / 0.5f);
		DrawHudRect(new Rect((Screen.width - underline) * 0.5f, y + 46f, underline, 2f), new Color(1f, 0.12f, 0.48f, fade * 0.8f));

		if (age < 0.12f)
		{
			return; // let the panel open before drawing text
		}

		string title = _cyberpsychosisActive ? "CYBERPSYCHOSIS" : "SANDEVISTAN  /  ENGAGED";
		string subtitle = _cyberpsychosisActive ? "NEURAL LIMITER FAILURE" : "TEMPORAL PERCEPTION SYNCHRONIZED";
		float textX = (Screen.width - fullWidth) * 0.5f + 8f;
		float split = 7f * (1f - SandevistanFx.EaseOutCubic((age - 0.12f) / 0.25f));
		Rect titleRect = new Rect(textX, y + 4f, fullWidth - 16f, 26f);
		if (split > 0.1f)
		{
			DrawHudText(new Rect(titleRect.x - split, titleRect.y, titleRect.width, titleRect.height), title, _activationStyle, new Color(1f, 0.1f, 0.4f, fade * 0.6f));
			DrawHudText(new Rect(titleRect.x + split, titleRect.y, titleRect.width, titleRect.height), title, _activationStyle, new Color(0.1f, 0.6f, 1f, fade * 0.6f));
		}
		float scramble = 0.6f * (1f - SandevistanFx.Smooth((age - 0.12f) / 0.35f));
		DrawHudText(titleRect, SandevistanCyberFx.Corrupt(title, scramble), _activationStyle, accent);
		int letters = Mathf.Clamp(Mathf.FloorToInt((age - 0.2f) * 70f), 0, subtitle.Length);
		DrawHudText(new Rect(textX, y + 29f, fullWidth - 16f, 13f), subtitle.Substring(0, letters), _hudTextStyle, new Color(0.76f, 0.9f, 1f, fade));
	}

	private static void DrawHudText(Rect rect, string text, GUIStyle style, Color color)
	{
		Color previousColor = GUI.color;
		GUI.color = color;
		GUI.Label(rect, text, style);
		GUI.color = previousColor;
	}

	private static void DrawHudRect(Rect rect, Color color)
	{
		Color previousColor = GUI.color;
		GUI.color = color;
		GUI.DrawTexture(rect, Texture2D.whiteTexture);
		GUI.color = previousColor;
	}

	private void LateUpdate()
	{
		_configMenu?.Enforce();
		_hallucinations.Tick(PsychoActive && _visualsEnabled.Value,
			_player != null ? _player.transform.position : Vector3.zero,
			PsychoActive ? ResolvePlayerCamera() : null,
			_hallucinationBonus.Value, _maxHallucinations.Value);
		UpdateCyberFx();
		UpdateTemporalCameraFilter();
		UpdateGlitchEffect();
		if (!IsActive)
		{
			RestoreCameraFov();
			return;
		}
		if (Time.timeScale <= TimeEpsilon)
		{
			// Respect a real game pause. PlayerDeltaTime also returns zero while paused.
			RestoreCameraFov();
			return;
		}

		CaptureExternalTimeSettings();
		float minimumWorldRatio = _playerPatched ? 0.01f : 0.55f;
		float worldRatio = Mathf.Clamp(_targetTimeScale.Value, minimumWorldRatio, 0.9f);
		float baseTimeScale = Mathf.Max(_origTimeScale, TimeEpsilon);
		float targetScale = Mathf.Max(TimeEpsilon, baseTimeScale * worldRatio);
		float targetFixedDelta = Mathf.Max(0.00001f, _origFixedDelta * worldRatio);
		Time.timeScale = targetScale;
		Time.fixedDeltaTime = targetFixedDelta;
		if (_playerPatched)
		{
			SandevistanPlayerVelocityScaler.UpdateScale(worldRatio, PlayerFixedDeltaFactor);
		}
		_appliedTimeScale = targetScale;
		_appliedFixedDelta = targetFixedDelta;
		_hasAppliedTimeSettings = true;
		UpdateCameraFov();
	}

	// TimeController writes Time.timeScale directly on parry hit-stop and when it
	// restores time. Re-assert Sandevistan's world ratio afterwards without
	// capturing those values as the new baseline.
	internal static void ReassertWorldTimeFromExternalWrite()
	{
		if (_instance != null && IsActive)
		{
			_instance.ReassertWorldTime();
		}
	}

	private void ReassertWorldTime()
	{
		if (Time.timeScale <= TimeEpsilon)
		{
			return;
		}
		float worldRatio = Mathf.Clamp(_targetTimeScale.Value, _playerPatched ? 0.01f : 0.55f, 0.9f);
		float targetScale = Mathf.Max(TimeEpsilon, Mathf.Max(_origTimeScale, TimeEpsilon) * worldRatio);
		float targetFixedDelta = Mathf.Max(0.00001f, _origFixedDelta * worldRatio);
		Time.timeScale = targetScale;
		Time.fixedDeltaTime = targetFixedDelta;
		_appliedTimeScale = targetScale;
		_appliedFixedDelta = targetFixedDelta;
		_hasAppliedTimeSettings = true;
	}

	private void CaptureExternalTimeSettings()
	{
		if (!_hasAppliedTimeSettings)
		{
			return;
		}

		float currentTimeScale = Time.timeScale;
		if (currentTimeScale > TimeEpsilon &&
			!Mathf.Approximately(currentTimeScale, _appliedTimeScale))
		{
			_origTimeScale = currentTimeScale;
		}

		float currentFixedDelta = Time.fixedDeltaTime;
		if (currentFixedDelta > TimeEpsilon &&
			!Mathf.Approximately(currentFixedDelta, _appliedFixedDelta))
		{
			// If the game or another mod snapped fixedDeltaTime directly to a normal
			// baseline value (e.g. 0.02s), store it as-is instead of dividing by
			// worldRatio (which would corrupt it to ~2.0s).
			float minimumWorldRatio = _playerPatched ? 0.01f : 0.55f;
			float worldRatio = Mathf.Clamp(_targetTimeScale.Value, minimumWorldRatio, 0.9f);
			if (currentFixedDelta >= 0.005f && currentFixedDelta <= 0.1f)
			{
				_origFixedDelta = currentFixedDelta;
			}
			else
			{
				_origFixedDelta = Mathf.Clamp(currentFixedDelta / worldRatio, 0.001f, 0.1f);
			}
		}
	}

	private float EffectivePlayerSpeedRatio()
	{
		return _cyberpsychosisActive
			? Mathf.Clamp(_cyberpsychosisPlayerSpeed.Value, 0.4f, 2f)
			: Mathf.Clamp(_playerSpeedFactor.Value, 0.4f, 1f);
	}

	private void SetActive(bool on, bool playSound)
	{
		if (on && (_energyRemaining <= 0f || Time.timeScale <= TimeEpsilon))
		{
			return;
		}
		if (on == IsActive)
		{
			return;
		}

		if (on)
		{
			if (Time.unscaledTime < _lockoutUntil)
			{
				Logger.LogWarning("Sandevistan activation blocked by cyberpsychosis lockout until " + _lockoutUntil.ToString("0.00") + "s.");
				return;
			}
			if (!EnsurePlayer())
			{
				Logger.LogWarning("Sandevistan could not resolve the local player's Rigidbody. Activation was cancelled to avoid unstable physics.");
				return;
			}
			if (Physics.simulationMode != SimulationMode.FixedUpdate || IsExternalTimestopperActive())
			{
				Logger.LogWarning("Another mod already controls time or physics simulation. Sandevistan requires Unity's native FixedUpdate physics mode.");
				return;
			}

			_origTimeScale = Mathf.Max(Time.timeScale, TimeEpsilon);
			_origFixedDelta = Time.fixedDeltaTime > TimeEpsilon
				? Time.fixedDeltaTime
				: 0.02f;
			_hasAppliedTimeSettings = false;
			SuspendSourceBhop();
			_cyberpsychosisActive = _cyberpsychosisEnabled.Value &&
				SandevistanEnemyBoost.NextEntropyUnitInterval() < Mathf.Clamp01(_cyberpsychosisChance.Value); // OS entropy, shared with enemy spawn designation
			if (_cyberpsychosisActive)
			{
				_energyRemaining = _cyberpsychosisClip != null
					? _cyberpsychosisClip.length
					: Mathf.Clamp(_cyberpsychosisDuration.Value, 1f, 300f);
				_cyberpsychosisAudioPaused = false;
				_cyberpsychosisAudioStarted = false;
				Logger.LogWarning("CYBERPSYCHOSIS: player speed x" + EffectivePlayerSpeedRatio().ToString("0.00") +
					", mandatory " + _energyRemaining.ToString("0.000") + "s. Death when it ends. Clip=" +
					(_cyberpsychosisClip != null ? _cyberpsychosisClip.length.ToString("0.000") : "fallback"));
			}
			// Player always runs at real-time speed (1.0), independently of the slowed world clock.
			PlayerDeltaFactor = 1f;
			PlayerFixedDeltaFactor = 1f;
			IsActive = true;
			float worldRatio = Mathf.Clamp(_targetTimeScale.Value, _playerPatched ? 0.01f : 0.55f, 0.9f);
			// World runs at the configured ratio (slow motion). The player stays at real-time
			// speed because SandevistanPlayerVelocityScaler compensates the slowed physics clock.
			Time.timeScale = _origTimeScale * worldRatio;
			Time.fixedDeltaTime = _origFixedDelta * worldRatio;
			if (_enemySandevistanEnabled.Value)
			{
				SandevistanEnemyBoost.RefreshDesignatedEnemies();
			}
			if (_playerPatched)
			{
				SandevistanPlayerVelocityScaler.Activate(worldRatio, PlayerFixedDeltaFactor);
			}
			_playerTime = Time.time;
			_playerWeaponTime = Time.time;
			_deactivationStartedAt = 0f;
			_nextGhostTime = 0f;
			_lastGhostPos = _player.transform.position;
			_lastMotionSamplePos = _lastGhostPos;
			_lastMotionSampleTime = Time.unscaledTime;
			_playerRenderers = FindPlayerRenderers();
			if (_playerRenderers.Length == 0)
			{
				Logger.LogWarning("No suitable player renderers were found; afterimages are disabled.");
			}
			if (_visualsEnabled.Value && _worldEffectsEnabled.Value)
			{
				ApplyWorldColorShift();
			}
			_nextPlayerAnimatorScan = 0f;
			_activationStartedAt = Time.unscaledTime;
			// During cyberpsychosis the active loop IS the activation track: playing
			// the same 262 s file as a one-shot too would double it up.
			if (playSound && !(_cyberpsychosisActive && _cyberpsychosisClip != null))
			{
				PlaySfx(_startClip);
			}
			StartActiveLoop();
			Logger.LogInfo("Sandevistan ON (native physics; player velocity isolated) timeScale=" + Time.timeScale.ToString("0.00000") + " fixedDelta=" + Time.fixedDeltaTime.ToString("0.00000") + " physicsStepsPerRealSecond=" + Mathf.RoundToInt(1f / Mathf.Max(_origFixedDelta, 0.000001f)));
		}
		else
		{
			bool keepPause = Time.timeScale <= TimeEpsilon;
			CaptureExternalTimeSettings();
			RebasePlayerWeaponTimeSinceFields();
			SlideAudioCleanupPatch.Cleanup(_player != null ? _player.GetComponent<NewMovement>() : null);
			IsActive = false;
			RecycleActiveGhosts();
			SandevistanPlayerVelocityScaler.Restore();
			RestorePlayerAnimatorTiming();
			RestoreGhostSkinStates();
			if ((Object)(object)_activeAudio != (Object)null)
			{
				_activeAudio.Stop();
			}
			Time.timeScale = keepPause ? 0f : _origTimeScale;
			Time.fixedDeltaTime = _origFixedDelta;
			_hasAppliedTimeSettings = false;
			RestoreSourceBhop();
			_deactivationStartedAt = Time.unscaledTime;
			RestoreCameraFov();
			RestoreWorldColorShift();
			if (_glitchCameraFilter != null)
			{
				_glitchCameraFilter.Configure(false, 0f);
			}
			if (playSound)
			{
				PlaySfx(_endClip);
			}
			_cyberpsychosisActive = false;
			_cyberpsychosisAudioPaused = false;
			_cyberpsychosisAudioStarted = false;
			SandevistanEnemyBoost.ClearAll();
			Logger.LogInfo("Sandevistan OFF");
		}
	}

	private void RebasePlayerWeaponTimeSinceFields()
	{
		if (!IsActive || _player == null)
		{
			return;
		}
		RebasePlatformerTimeSinceFields();
		float worldOffset = Time.time - _playerWeaponTime;
		if (Mathf.Abs(worldOffset) <= 0.0001f)
		{
			return;
		}

		int rebased = 0;
		// Weapons belong to the local player hierarchy. The old implementation
		// searched every active and inactive object in the scene once per weapon
		// type, which caused a visible hitch when Sandevistan was deactivated.
		MonoBehaviour[] components = _player.GetComponentsInChildren<MonoBehaviour>(true);
		foreach (MonoBehaviour component in components)
		{
			if (component == null ||
				(Array.IndexOf(PlayerWeaponTypeNames, component.GetType().Name) < 0 &&
					component.GetType().Name != "HookArm"))
			{
				continue;
			}
			for (Type current = component.GetType(); current != null && current != typeof(MonoBehaviour); current = current.BaseType)
			{
				foreach (FieldInfo field in current.GetFields(
					BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
				{
					if (field.FieldType != typeof(TimeSince))
					{
						continue;
					}
					TimeSince value = (TimeSince)field.GetValue(component);
					value.time += worldOffset;
					field.SetValue(component, value);
					rebased++;
				}
			}
		}
		LogDebug("Rebased " + rebased + " player weapon TimeSince fields to the world clock.");
	}

	private void RebasePlatformerTimeSinceFields()
	{
		if (_player == null)
		{
			return;
		}
		PlatformerMovement platformer = _player.GetComponent<PlatformerMovement>();
		if (platformer == null)
		{
			return;
		}
		float worldOffset = Time.time - _playerTime;
		if (Mathf.Abs(worldOffset) <= 0.0001f)
		{
			return;
		}
		foreach (FieldInfo field in typeof(PlatformerMovement).GetFields(
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
		{
			if (field.FieldType != typeof(TimeSince))
			{
				continue;
			}
			TimeSince value = (TimeSince)field.GetValue(platformer);
			value.time += worldOffset;
			field.SetValue(platformer, value);
		}
	}

	private void ForceCyberpsychosisLockout()
	{
		SetActive(on: false, playSound: false);
		// Set after SetActive: turning off clears any previous lockout.
		_lockoutUntil = Time.unscaledTime + Mathf.Clamp(_cyberpsychosisLockoutSeconds.Value, 1f, 120f);
		_glitchDeathFlashUntil = Time.unscaledTime + 0.3f;
		Logger.LogWarning("Cyberpsychosis ended without death: Sandevistan locked out for " +
			Mathf.Clamp(_cyberpsychosisLockoutSeconds.Value, 1f, 120f).ToString("0.00") + "s.");
	}

	private void TriggerCyberpsychosisDeath()
	{
		_glitchDeathFlashUntil = Time.unscaledTime + 0.3f;
		Logger.LogWarning("Cyberpsychosis ended: the player dies. elapsed=" +
			(Time.unscaledTime - _activationStartedAt).ToString("0.000") +
			" audioSamples=" + (_activeAudio != null ? _activeAudio.timeSamples : -1) +
			" clipLength=" + (_cyberpsychosisClip != null ? _cyberpsychosisClip.length.ToString("0.000") : "fallback") +
			" remaining=" + _energyRemaining.ToString("0.000"));
		SetActive(on: false, playSound: false);
		PlatformerMovement platformer = _player != null
			? _player.GetComponent<PlatformerMovement>()
			: null;
		if (platformer != null)
		{
			if (!platformer.dead)
			{
				platformer.Explode(ignoreInvincible: true);
			}
			return;
		}
		NewMovement movement = NewMovement.Instance;
		if (movement == null && _player != null)
		{
			movement = _player.GetComponent<NewMovement>();
		}
		if (movement == null || movement.dead)
		{
			return;
		}

		Type invincibilityType = AccessTools.TypeByName("ULTRAKILL.Cheats.Invincibility");
		FieldInfo lastInstance = invincibilityType == null
			? null
			: AccessTools.Field(invincibilityType, "_lastInstance");
		object invincibility = lastInstance?.GetValue(null);
		PropertyInfo isActiveProperty = invincibilityType == null
			? null
			: AccessTools.Property(invincibilityType, "IsActive");
		bool restoreInvincibility = invincibility != null && isActiveProperty != null &&
			isActiveProperty.PropertyType == typeof(bool) && isActiveProperty.CanWrite &&
			(bool)isActiveProperty.GetValue(invincibility, null);
		FieldInfo assistsField = AccessTools.Field(typeof(NewMovement), "asscon");
		AssistController assists = assistsField?.GetValue(movement) as AssistController;
		bool restoreMajorAssists = assists != null && assists.majorEnabled;
		try
		{
			// GetHurt zeroes damage when the invincibility cheat is enabled, even
			// with ignoreInvincibility=true. Assist damage multipliers can do the same.
			if (restoreInvincibility)
			{
				isActiveProperty.SetValue(invincibility, false, null);
			}
			if (restoreMajorAssists)
			{
				assists.majorEnabled = false;
			}
			movement.GetHurt(99999, false, 0f, false, true, 0f, true);
		}
		catch (Exception exception)
		{
			Logger.LogError("Cyberpsychosis damage path failed: " + exception.Message);
		}
		finally
		{
			try
			{
				if (restoreInvincibility)
				{
					isActiveProperty.SetValue(invincibility, true, null);
				}
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not restore invincibility state after cyberpsychosis death: " + exception.Message);
			}
			try
			{
				if (restoreMajorAssists && assists != null)
				{
					assists.majorEnabled = true;
				}
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not restore major assist state after cyberpsychosis death: " + exception.Message);
			}
		}

		if (!movement.dead)
		{
			Logger.LogWarning("Cyberpsychosis is forcing the death sequence directly.");
			movement.hp = 0;
			movement.dead = true;
			movement.activated = false;
			if (movement.deathSequence != null)
			{
				movement.deathSequence.gameObject.SetActive(true);
				movement.deathSequence.EndSequence();
			}
			if (movement.screenHud != null)
			{
				movement.screenHud.SetActive(false);
			}
			if (movement.cc != null)
			{
				movement.cc.enabled = false;
			}
		}
	}

	private void SuspendSourceBhop()
	{
		if (_sourceBhopSuspended)
		{
			return;
		}

		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			Type bhopType = assembly.GetType("BhopMod", throwOnError: false);
			if (bhopType == null)
			{
				continue;
			}

			FieldInfo enabledField = AccessTools.Field(bhopType, "ModEnabled");
			if (enabledField?.GetValue(null) is not BepInEx.Configuration.ConfigEntry<bool> enabledEntry || !enabledEntry.Value)
			{
				return;
			}

			_sourceBhopEnabledEntry = enabledEntry;
			_sourceBhopOriginalEnabled = enabledEntry.Value;
			_sourceBhopSuspended = true;
			enabledEntry.Value = false;
			MethodInfo bhopUpdate = AccessTools.Method(bhopType, "Update");
			if (bhopUpdate != null && _harmony != null)
			{
				try
				{
					_harmony.Patch(bhopUpdate, prefix: new HarmonyMethod(
						typeof(Patches).GetMethod(nameof(Patches.AllowSourceBhopUpdate))));
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not guard Bhop's F1 toggle while Sandevistan is active: " + exception.Message);
				}
			}
			Logger.LogWarning(
				"Source-movement-ultrakill (BhopMod) detected. Its NewMovement.FixedUpdate hooks read and restore Rigidbody.velocity outside Sandevistan's velocity scope, so Bhop is temporarily disabled while Sandevistan is active and will be restored on deactivation.");
			return;
		}
	}

	private void KeepSourceBhopSuspended()
	{
		if (_sourceBhopSuspended && _sourceBhopEnabledEntry != null &&
			_sourceBhopEnabledEntry.Value)
		{
			_sourceBhopEnabledEntry.Value = false;
		}
	}

	private void RestoreSourceBhop()
	{
		if (!_sourceBhopSuspended)
		{
			return;
		}

		BepInEx.Configuration.ConfigEntry<bool> enabledEntry = _sourceBhopEnabledEntry;
		bool originalEnabled = _sourceBhopOriginalEnabled;
		_sourceBhopEnabledEntry = null;
		_sourceBhopOriginalEnabled = false;
		_sourceBhopSuspended = false;

		if (enabledEntry != null && enabledEntry.Value != originalEnabled)
		{
			enabledEntry.Value = originalEnabled;
			Logger.LogInfo("Restored Source-movement-ultrakill Bhop to its previous enabled state.");
		}
	}

	internal static void DeactivateBeforeExternalTimestopper()
	{
		if (_instance != null && IsActive)
		{
			_instance.Logger.LogInfo("Restoring native player physics before The Timestopper starts.");
			_instance.SetActive(on: false, playSound: false);
		}
	}

	private static bool IsExternalTimestopperActive()
	{
		if (!_externalTimestopperLookupDone)
		{
			_externalTimestopperLookupDone = true;
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				Type type = assembly.GetType("The_Timestopper.Timestopper", throwOnError: false);
				if (type == null)
				{
					continue;
				}
				FieldInfo activeField = AccessTools.Field(type, "TimeStop");
				if (activeField != null && activeField.FieldType == typeof(bool))
				{
					_externalTimestopperField = activeField;
				}
				else
				{
					PropertyInfo activeProperty = AccessTools.Property(type, "TimeStop");
					if (activeProperty != null && activeProperty.PropertyType == typeof(bool))
					{
						_externalTimestopperProperty = activeProperty;
					}
				}
				break;
			}
		}
		try
		{
			if (_externalTimestopperField != null)
			{
				return (bool)_externalTimestopperField.GetValue(null);
			}
			if (_externalTimestopperProperty != null)
			{
				return (bool)_externalTimestopperProperty.GetValue(null, null);
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	private void StartActiveLoop()
	{
		if ((Object)(object)_activeAudio == (Object)null ||
			((Object)(object)_activeClip == (Object)null && (Object)(object)_cyberpsychosisClip == (Object)null))
		{
			return;
		}

		_activeAudio.clip = _cyberpsychosisActive && _cyberpsychosisClip != null ? _cyberpsychosisClip : _activeClip;
		_activeAudio.loop = !_cyberpsychosisActive;
		_activeAudio.volume = _cyberpsychosisActive ? _sfxVolume.Value : _sfxVolume.Value * 0.85f;
		_activeAudio.pitch = _cyberpsychosisActive ? 1f : 0.85f;
		if (!_activeAudio.isPlaying)
		{
			_activeAudio.Play();
		}
	}

	private void SyncCyberpsychosisAudio()
	{
		if (!_cyberpsychosisActive || _activeAudio == null)
		{
			return;
		}
		if (Time.timeScale <= TimeEpsilon && !_cyberpsychosisAudioPaused)
		{
			_activeAudio.Pause();
			_cyberpsychosisAudioPaused = true;
			LogDebug("Cyberpsychosis audio paused with the timer.");
		}
		else if (Time.timeScale > TimeEpsilon && _cyberpsychosisAudioPaused)
		{
			_activeAudio.UnPause();
			_cyberpsychosisAudioPaused = false;
			LogDebug("Cyberpsychosis audio resumed with the timer.");
		}
	}

	private void UpdateCyberpsychosisAudioCompletion()
	{
		if (_activeAudio == null || _cyberpsychosisClip == null)
		{
			if (Time.timeScale > TimeEpsilon)
			{
				_energyRemaining = Mathf.Max(0f, _energyRemaining - Time.unscaledDeltaTime);
			}
			return;
		}
		if (!_cyberpsychosisAudioStarted)
		{
			if (_activeAudio.isPlaying)
			{
				_cyberpsychosisAudioStarted = true;
				_cyberpsychosisAudioWaitStartedAt = 0f;
				return;
			}
			if (_cyberpsychosisAudioWaitStartedAt <= 0f)
			{
				_cyberpsychosisAudioWaitStartedAt = Time.unscaledTime;
			}
			else if (Time.unscaledTime - _cyberpsychosisAudioWaitStartedAt > 1.5f && Time.timeScale > TimeEpsilon)
			{
				// Fallback drain if the audio device failed to start playback.
				_energyRemaining = Mathf.Max(0f, _energyRemaining - Time.unscaledDeltaTime);
			}
			if (_energyRemaining <= 0f && Time.timeScale > TimeEpsilon)
			{
				if (_cyberpsychosisKillOnEmpty.Value)
				{
					TriggerCyberpsychosisDeath();
				}
				else
				{
					ForceCyberpsychosisLockout();
				}
			}
			return;
		}

		_energyRemaining = Mathf.Max(0f, _cyberpsychosisClip.length - _activeAudio.time);
		if (_cyberpsychosisAudioPaused || AudioListener.pause || Time.timeScale <= TimeEpsilon)
		{
			return;
		}
		if (!_activeAudio.isPlaying)
		{
			Logger.LogWarning("Cyberpsychosis audio reached its natural end.");
			if (_cyberpsychosisKillOnEmpty.Value)
			{
				TriggerCyberpsychosisDeath();
			}
			else
			{
				ForceCyberpsychosisLockout();
			}
		}
	}

	private void UpdateCameraFov()
	{
		float intensity = _visualsEnabled.Value
			? Mathf.Clamp(_cameraFovIntensity.Value, 0f, 4f)
			: 0f;
		if (intensity <= 0f)
		{
			RestoreCameraFov();
			return;
		}

		Camera camera = ResolvePlayerCamera();
		if (camera == null)
		{
			return;
		}
		if (_cameraFovTarget != camera)
		{
			RestoreCameraFov();
			_cameraFovTarget = camera;
		}

		// Apply only our transient offset. Restoring an absolute FOV every frame
		// overrode Railcannon zoom and any other camera mod; the filter then used
		// the zoomed value before this method reset the visible camera again.
		float age = Mathf.Max(0f, Time.unscaledTime - _activationStartedAt);
		// Fast kick (peak = twice the configured value) with a soft settle.
		float desiredOffset = intensity * 2f * SandevistanFx.Punch(age, 0.07f, 0.5f) +
			_cyberFx.Heartbeat * 1.5f * CyberFxAmount();
		float previousOffset = _cameraFovModified ? _cameraFovAppliedOffset : 0f;
		float baseFov = camera.fieldOfView - previousOffset;
		float nextOffset = Mathf.Lerp(previousOffset, desiredOffset, 1f - Mathf.Exp(-30f * Time.unscaledDeltaTime));
		if (desiredOffset <= 0f && nextOffset <= 0.001f)
		{
			RestoreCameraFov();
			return;
		}

		camera.fieldOfView = baseFov + nextOffset;
		_cameraFovAppliedOffset = nextOffset;
		_cameraFovModified = true;
	}

	private void RestoreCameraFov()
	{
		if (_cameraFovModified && _cameraFovTarget != null)
		{
			_cameraFovTarget.fieldOfView = Mathf.Max(0.01f,
				_cameraFovTarget.fieldOfView - _cameraFovAppliedOffset);
		}
		_cameraFovTarget = null;
		_cameraFovAppliedOffset = 0f;
		_cameraFovModified = false;
	}

	private void ApplyWorldColorShift()
	{
		_origAmbientLight = RenderSettings.ambientLight;
		_origAmbientSkyColor = RenderSettings.ambientSkyColor;
		_origAmbientEquatorColor = RenderSettings.ambientEquatorColor;
		_origAmbientGroundColor = RenderSettings.ambientGroundColor;
		_lastAppliedAmbientLight = _origAmbientLight;
		_lastAppliedAmbientSkyColor = _origAmbientSkyColor;
		_lastAppliedAmbientEquatorColor = _origAmbientEquatorColor;
		_lastAppliedAmbientGroundColor = _origAmbientGroundColor;
		_worldShiftApplied = true;
	}

	private void UpdateWorldColorShift()
	{
		CaptureExternalAmbientChanges();
		float age = Mathf.Max(0f, Time.unscaledTime - _activationStartedAt);
		float ignition = 1f - Mathf.Clamp01(age / 0.2f);
		float pulse = (Mathf.Sin(Time.unscaledTime * 2.8f) + 1f) * 0.5f;
		Color worldColor = PsychoActive
			? new Color(0.35f, 0f, 0.06f, 1f)
			: Color.Lerp(_worldAmbientTint, Palette[2], pulse * 0.2f);
		float strength = Mathf.Clamp(_temporalFilterStrength.Value, 0f, 0.5f) * 0.12f + ignition * 0.025f;
		_lastAppliedAmbientLight = Color.Lerp(_origAmbientLight, worldColor, strength);
		_lastAppliedAmbientSkyColor = Color.Lerp(_origAmbientSkyColor, worldColor, strength);
		_lastAppliedAmbientEquatorColor = Color.Lerp(_origAmbientEquatorColor, worldColor, strength * 0.8f);
		_lastAppliedAmbientGroundColor = Color.Lerp(_origAmbientGroundColor, worldColor, strength * 0.6f);
		RenderSettings.ambientLight = _lastAppliedAmbientLight;
		RenderSettings.ambientSkyColor = _lastAppliedAmbientSkyColor;
		RenderSettings.ambientEquatorColor = _lastAppliedAmbientEquatorColor;
		RenderSettings.ambientGroundColor = _lastAppliedAmbientGroundColor;
	}

	private void CaptureExternalAmbientChanges()
	{
		if (!_worldShiftApplied)
		{
			return;
		}

		if (RenderSettings.ambientLight != _lastAppliedAmbientLight)
		{
			_origAmbientLight = RenderSettings.ambientLight;
		}
		if (RenderSettings.ambientSkyColor != _lastAppliedAmbientSkyColor)
		{
			_origAmbientSkyColor = RenderSettings.ambientSkyColor;
		}
		if (RenderSettings.ambientEquatorColor != _lastAppliedAmbientEquatorColor)
		{
			_origAmbientEquatorColor = RenderSettings.ambientEquatorColor;
		}
		if (RenderSettings.ambientGroundColor != _lastAppliedAmbientGroundColor)
		{
			_origAmbientGroundColor = RenderSettings.ambientGroundColor;
		}
	}

	private void RestoreWorldColorShift()
	{
		if (_worldShiftApplied)
		{
			CaptureExternalAmbientChanges();
			if (RenderSettings.ambientLight == _lastAppliedAmbientLight)
			{
				RenderSettings.ambientLight = _origAmbientLight;
			}
			if (RenderSettings.ambientSkyColor == _lastAppliedAmbientSkyColor)
			{
				RenderSettings.ambientSkyColor = _origAmbientSkyColor;
			}
			if (RenderSettings.ambientEquatorColor == _lastAppliedAmbientEquatorColor)
			{
				RenderSettings.ambientEquatorColor = _origAmbientEquatorColor;
			}
			if (RenderSettings.ambientGroundColor == _lastAppliedAmbientGroundColor)
			{
				RenderSettings.ambientGroundColor = _origAmbientGroundColor;
			}
			_worldShiftApplied = false;
		}
	}

	private static Component ResolveLocalMovement()
	{
		PlayerTracker tracker = PlayerTracker.Instance;
		if (tracker != null && tracker.playerType == PlayerType.Platformer &&
			tracker.pmov != null)
		{
			return tracker.pmov;
		}
		return NewMovement.Instance;
	}

	private bool PlayerActorNeedsRefresh()
	{
		Component current = ResolveLocalMovement();
		return current == null || current.gameObject != _player;
	}

	private bool EnsurePlayer()
	{
		Component movement = ResolveLocalMovement();
		if (movement == null || !movement.gameObject.activeInHierarchy)
		{
			_player = null;
			return false;
		}

		GameObject actor = movement.gameObject;
		if (_player != actor)
		{
			CleanupGhosts();
			DestroyGhostMaterials();
			RestorePlayerAnimatorTiming();
			_playerRenderers = null;
			_playerCamera = null;
			_playerModelRoot = null;
			_player = actor;
			return SandevistanPlayerVelocityScaler.Bind(movement);
		}

		return true;
	}

	private Camera ResolvePlayerCamera()
	{
		PlayerTracker tracker = PlayerTracker.Instance;
		if (tracker != null && tracker.playerType == PlayerType.Platformer &&
			tracker.pmov != null && tracker.pmov.platformerCamera != null)
		{
			Camera platformerCamera = tracker.pmov.platformerCamera.GetComponent<Camera>();
			if (platformerCamera != null)
			{
				return platformerCamera;
			}
			Camera childCamera = tracker.pmov.platformerCamera.GetComponentInChildren<Camera>(true);
			return childCamera != null ? childCamera : Camera.main;
		}
		if (CameraController.Instance != null && CameraController.Instance.cam != null)
		{
			return CameraController.Instance.cam;
		}
		return _playerCamera != null ? _playerCamera : Camera.main;
	}

	private Transform ResolvePlayerModelRoot()
	{
		if (_player == null)
		{
			return null;
		}
		Camera camera = ResolvePlayerCamera();
		foreach (Animator animator in _player.GetComponentsInChildren<Animator>(true))
		{
			if (animator == null ||
				(camera != null && animator.transform.IsChildOf(camera.transform)) ||
				animator.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
			{
				continue;
			}
			return animator.transform;
		}
		return null;
	}

	private Renderer[] FindPlayerRenderers()
	{
		_playerCamera = null;
		_playerModelRoot = null;
		_ghostCaptureLogged = false;
		RestoreGhostSkinStates();
		if (_player == null)
		{
			return Array.Empty<Renderer>();
		}

		// ULTRAKILL's player camera is tagged "Player", not "MainCamera", so
		// Camera.main is null here. Resolve it from the player hierarchy; using
		// Camera.main left the first-person viewmodel (Player/Main Camera/Guns)
		// inside the afterimage as a weapon floating in front of the camera.
		_playerCamera = ResolvePlayerCamera();
		if (_playerCamera == null)
		{
			_playerCamera = _player.GetComponentInChildren<Camera>(true);
		}

		// Only the third-person V1 model belongs in the afterimage. The player
		// object also holds the camera, HUD, punch and hook-arm hierarchies, and
		// the model's own weapons live under its forearm bones.
		_playerModelRoot = ResolvePlayerModelRoot();
		if (_playerModelRoot == null)
		{
			return Array.Empty<Renderer>();
		}

		Renderer[] candidates = _playerModelRoot.GetComponentsInChildren<Renderer>(true);
		List<Renderer> renderers = new List<Renderer>(candidates.Length);
		foreach (Renderer candidate in candidates)
		{
			if (candidate == null || candidate is ParticleSystemRenderer || candidate is LineRenderer)
			{
				continue;
			}
			if (candidate is not SkinnedMeshRenderer &&
				(candidate is not MeshRenderer || candidate.GetComponent<MeshFilter>() == null))
			{
				continue;
			}
			// BakeMesh needs live bone data; an offscreen skinned renderer can
			// otherwise be captured in its bind pose (T-pose).
			if (candidate is SkinnedMeshRenderer skinned && !skinned.updateWhenOffscreen)
			{
				_ghostSkinStates[skinned] = skinned.updateWhenOffscreen;
				skinned.updateWhenOffscreen = true;
			}
			renderers.Add(candidate);
		}
		if (DebugLogging)
		{
			LogDebug("Afterimage sources: modelRoot=" + _playerModelRoot.name +
				" renderers=" + renderers.Count +
				" camera=" + (_playerCamera != null ? _playerCamera.name : "none") +
				" skinnedOffscreenForced=" + _ghostSkinStates.Count);
		}
		return renderers.ToArray();
	}

	private void RestoreGhostSkinStates()
	{
		foreach (KeyValuePair<SkinnedMeshRenderer, bool> entry in _ghostSkinStates)
		{
			if (entry.Key != null)
			{
				entry.Key.updateWhenOffscreen = entry.Value;
			}
		}
		_ghostSkinStates.Clear();
	}

	private void UpdatePlayerAnimatorTiming()
	{
		if (Time.unscaledTime >= _nextPlayerAnimatorScan && EnsurePlayer())
		{
			_nextPlayerAnimatorScan = Time.unscaledTime + 0.5f;
			Animator[] animators = _player.GetComponentsInChildren<Animator>(true);
			foreach (Animator animator in animators)
			{
				if (animator == null || _playerAnimatorTiming.ContainsKey(animator))
				{
					continue;
				}

				_playerAnimatorTiming.Add(animator, new AnimatorTimingState
				{
					OriginalUpdateMode = animator.updateMode,
					OriginalSpeed = animator.speed,
					LastAppliedUpdateMode = animator.updateMode,
					LastAppliedSpeed = animator.speed,
					OriginalCullingMode = animator.cullingMode,
					LastAppliedCullingMode = animator.cullingMode
				});
			}
		}

		float playerRatio = EffectivePlayerSpeedRatio();
		foreach (KeyValuePair<Animator, AnimatorTimingState> entry in _playerAnimatorTiming)
		{
			Animator animator = entry.Key;
			if (animator == null)
			{
				continue;
			}

			AnimatorTimingState state = entry.Value;
			if (animator.updateMode != state.LastAppliedUpdateMode)
			{
				state.OriginalUpdateMode = animator.updateMode;
			}
			if (Mathf.Abs(animator.speed - state.LastAppliedSpeed) > 0.001f)
			{
				state.OriginalSpeed = animator.speed;
			}

			if (animator.cullingMode != state.LastAppliedCullingMode)
			{
				state.OriginalCullingMode = animator.cullingMode;
			}

			float targetSpeed = state.OriginalSpeed * playerRatio;
			animator.updateMode = AnimatorUpdateMode.UnscaledTime;
			animator.speed = targetSpeed;
			state.LastAppliedUpdateMode = AnimatorUpdateMode.UnscaledTime;
			state.LastAppliedSpeed = targetSpeed;
			// The player model sits on layer 30, which the first-person camera
			// does not render. With CullUpdateTransforms the Animator therefore
			// never writes bone transforms and BakeMesh captures a T-pose.
			// Animate the player skeleton while Sandevistan is active so the
			// afterimage uses the real pose (and the weapon stays in its hand).
			animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			state.LastAppliedCullingMode = AnimatorCullingMode.AlwaysAnimate;
		}
	}

	private void RestorePlayerAnimatorTiming()
	{
		foreach (KeyValuePair<Animator, AnimatorTimingState> entry in _playerAnimatorTiming)
		{
			Animator animator = entry.Key;
			if (animator == null)
			{
				continue;
			}

			AnimatorTimingState state = entry.Value;
			if (animator.updateMode == state.LastAppliedUpdateMode)
			{
				animator.updateMode = state.OriginalUpdateMode;
			}
			if (Mathf.Abs(animator.speed - state.LastAppliedSpeed) <= 0.001f)
			{
				animator.speed = state.OriginalSpeed;
			}
			if (animator.cullingMode == state.LastAppliedCullingMode)
			{
				animator.cullingMode = state.OriginalCullingMode;
			}
		}

		_playerAnimatorTiming.Clear();
		_nextPlayerAnimatorScan = 0f;
	}

	private void SetupHarmony()
	{
		_harmony = new Harmony(PluginGuid);
	}

	private void TryPatchPlayerClasses()
	{
		if (_playerPatched || _playerPatchAttempted || _harmony == null)
		{
			return;
		}

		Assembly gameAssembly = null;
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			if (assembly.GetName().Name == "Assembly-CSharp")
			{
				gameAssembly = assembly;
				break;
			}
		}

		if (gameAssembly == null)
		{
			if (!_playerPatchUnavailableLogged)
			{
				Logger.LogWarning("Assembly-CSharp is not loaded yet; player movement will use the safe world-time fallback until it becomes available.");
				_playerPatchUnavailableLogged = true;
			}
			return;
		}

		Type movementType = gameAssembly.GetType("NewMovement");
		if (movementType == null)
		{
			try
			{
				foreach (Type type in gameAssembly.GetTypes())
				{
					if (type.Name == "NewMovement")
					{
						movementType = type;
						break;
					}
				}
			}
			catch (ReflectionTypeLoadException exception)
			{
				foreach (Type type in exception.Types)
				{
					if (type != null && type.Name == "NewMovement")
					{
						movementType = type;
						break;
					}
				}
			}
		}

		if (movementType == null)
		{
			_playerPatchAttempted = true;
			Logger.LogWarning("NewMovement was not found; world slow motion is limited to 0.55x so player controls remain usable.");
			return;
		}

		TryPatchTimestopperTimeProvider();
		SlideAudioCleanupPatch.Install(_harmony, movementType);

		MethodInfo[] movementMethods = movementType.GetMethods(
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (MethodInfo method in movementMethods)
		{
			if (!method.IsAbstract && !method.IsSpecialName && method.GetMethodBody() != null)
			{
				PatchPlayerVelocityScope(method);
			}
		}

		int patchedMethodCount = 0;
		bool patchedFixedUpdate = false;
		Patches.RewrittenTimeCalls = 0;
		Patches.RewrittenForceCalls = 0;
		foreach (MethodInfo method in movementMethods)
		{
			if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
			{
				continue;
			}

			try
			{
				PatchPlayerRigidbodyCalls(method);
				HarmonyMethod transpiler = new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerTimeReads)));
				_harmony.Patch(method, transpiler: transpiler);
				patchedMethodCount++;
				if (method.Name == "FixedUpdate")
				{
					patchedFixedUpdate = true;
				}
			}
			catch (Exception exception)
			{
				Logger.LogError("Could not patch NewMovement." + method.Name + ": " + exception.Message);
			}
		}

		int patchedStateMachines = PatchPlayerStateMachineTypes(
			movementType,
			skipExternalTranspilers: false);
		PatchKnownPlayerPhysicsTypes(gameAssembly);
		TryPatchNewMovementValues();
		PatchPlayerWeaponClasses(gameAssembly, skipExternalTranspilers: false);
		try
		{
			int coinMethods = CoinInteractionPatch.Install(_harmony);
			if (coinMethods > 0)
			{
				Logger.LogInfo("Coin interaction timing installed on " + coinMethods +
					" methods; " + CoinInteractionPatch.RewrittenCallbacks +
					" delayed callbacks use the armament clock.");
			}
			else
			{
				Logger.LogWarning("Coin interaction callbacks were not found; ricochet delays remain on the world clock.");
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not install coin interaction timing: " + exception.Message);
		}
		PatchPlatformerClasses(gameAssembly);
		PatchHookArm(gameAssembly);
		PatchPlayerFeedbackClasses(gameAssembly);
		PatchRiddenRocket(gameAssembly);
		PatchBoostedEnemyClasses(gameAssembly);
		PatchExternalCameraMod();
		_playerPatchAttempted = true;
		_playerPatched = patchedFixedUpdate && patchedMethodCount > 0;
		TryPatchSpeedometer();
		TryPatchGroundState();
		if (_playerPatched)
		{
			Logger.LogInfo("Player/world speed separation enabled; rewrote " + Patches.RewrittenTimeCalls + " time reads and " + Patches.RewrittenForceCalls + " force calls across " + patchedMethodCount + " NewMovement methods, " + patchedStateMachines + " player coroutines, and player weapon timers.");
		}
		else
		{
			Logger.LogWarning("Player physics timing could not be patched completely; world slow motion is limited to 0.55x.");
		}
	}

	private void TryPatchNewMovementValues()
	{
		if (_newMovementPatched || _harmony == null)
		{
			return;
		}

		try
		{
			int installed = NewMovementPatch.Install(_harmony);
			_newMovementPatched = installed > 0;
			if (_newMovementPatched)
			{
				ApplyPhysicsSettings();
				Logger.LogInfo("NewMovement physics patches installed: " + installed + " hooks (jump, wall jump, gravity).");
			}
			else
			{
				Logger.LogWarning("NewMovement physics patches were not installed; jump, wall jump and gravity settings stay inactive.");
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not install NewMovement physics patches: " + exception.Message);
		}
	}

	private void TryPatchSpeedometer()
	{
		if (_speedometerPatched || _harmony == null)
		{
			return;
		}

		try
		{
			_speedometerPatched = SpeedometerPatch.Install(_harmony) > 0;
			if (_speedometerPatched)
			{
				Logger.LogInfo("Speedometer normalized to the player clock.");
			}
			else
			{
				Logger.LogWarning("Speedometer was not found; the HUD speed readout may keep showing the physical clock.");
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not install the speedometer patch: " + exception.Message);
		}
	}

	private void TryPatchGroundState()
	{
		if (_groundStatePatched || _harmony == null)
		{
			return;
		}

		try
		{
			_groundStatePatched = SandevistanGroundState.Install(_harmony) > 0;
			if (_groundStatePatched)
			{
				Logger.LogInfo("Ground state assist installed (probe overrides a lost ground flag while Sandevistan is active).");
				Logger.LogInfo("Patch status: movement=" + _playerPatched + " newMovement=" + _newMovementPatched + " speedometer=" + _speedometerPatched + " ground=" + _groundStatePatched);
			}
			else
			{
				Logger.LogWarning("GroundCheckGroup.onGround was not found; the ground probe stays diagnostic only.");
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not install the ground state assist: " + exception.Message);
		}
	}

	private void ApplyPhysicsSettings()
	{
		NewMovementPatch.Configure(1f, 1f, 1f);
	}

	private void PatchKnownPlayerPhysicsTypes(Assembly gameAssembly)
	{
		(string TypeName, string MethodName)[] targets =
		{
			("GroundCheck", "UpdateState"),
			("ClimbStep", "FixedUpdate"),
			("CustomGravity", "FixedUpdate")
		};
		foreach ((string typeName, string methodName) in targets)
		{
			Type targetType = gameAssembly.GetType(typeName) ?? FindTypeBySimpleName(gameAssembly, typeName);
			MethodInfo target = targetType == null ? null : AccessTools.Method(targetType, methodName);
			if (target == null || target.IsAbstract || target.GetMethodBody() == null)
			{
				continue;
			}
			PatchPlayerVelocityScope(target);
			PatchPlayerRigidbodyCalls(target);
			if (GetExternalTranspilerOwner(target) != null)
			{
				continue;
			}
			try
			{
				_harmony.Patch(target, transpiler: new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerTimeReads))));
				Logger.LogInfo("Patched player physics timing: " + typeName + "." + methodName);
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch " + typeName + "." + methodName + ": " + exception.Message);
			}
		}

		// ULTRAKILL also uses an AddForce helper component. Patch its instance
		// methods, but the velocity scope only activates when that component belongs
		// to the player hierarchy; enemy instances remain untouched.
		Type forceType = gameAssembly.GetType("AddForce") ?? FindTypeBySimpleName(gameAssembly, "AddForce");
		if (forceType == null)
		{
			return;
		}

		foreach (MethodInfo method in forceType.GetMethods(
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
		{
			if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
			{
				continue;
			}
			PatchPlayerVelocityScope(method);
			PatchPlayerRigidbodyCalls(method);
			if (GetExternalTranspilerOwner(method) != null)
			{
				continue;
			}
			try
			{
				_harmony.Patch(method, transpiler: new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerTimeReads))));
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch player AddForce helper " + method.Name + ": " + exception.Message);
			}
		}
	}


	private void PatchPlayerRigidbodyCalls(MethodBase method)
	{
		try
		{
			_harmony.Patch(method, transpiler: new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerRigidbodyCalls))));
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not patch Rigidbody calls in " + method.DeclaringType?.Name + "." + method.Name + ": " + exception.Message);
		}
	}

	private void PatchPlayerVelocityScope(MethodBase method)
	{
		try
		{
			_harmony.Patch(
				method,
				prefix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.EnterPlayerVelocityScope))),
				finalizer: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ExitPlayerVelocityScope))));
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not add player-velocity scope to " + method.DeclaringType?.Name + "." + method.Name + ": " + exception.Message);
		}
	}

	private bool TryPatchTimestopperTimeProvider()
	{
		if (_timestopperHooksInstalled)
		{
			return true;
		}
		if (_harmony == null)
		{
			return false;
		}

		Type timestopperType = null;
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			timestopperType = assembly.GetType("The_Timestopper.Timestopper", throwOnError: false);
			if (timestopperType != null)
			{
				break;
			}
		}

		if (timestopperType == null)
		{
			return false;
		}

		MethodInfo deltaTimeGetter = AccessTools.PropertyGetter(timestopperType, "playerDeltaTime");
		MethodInfo fixedDeltaTimeGetter = AccessTools.PropertyGetter(timestopperType, "playerFixedDeltaTime");
		MethodInfo timeScaleGetter = AccessTools.PropertyGetter(timestopperType, "playerTimeScale");
		if (deltaTimeGetter == null || fixedDeltaTimeGetter == null || timeScaleGetter == null)
		{
			return false;
		}

		try
		{
			MethodInfo stopTimeMethod = AccessTools.Method(timestopperType, "StopTime", new[] { typeof(float) });
			if (stopTimeMethod != null)
			{
				_harmony.Patch(stopTimeMethod, prefix: new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.BeforeTimestopperStopTime))));
			}
			_harmony.Patch(deltaTimeGetter, postfix: new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.OverrideTimestopperDeltaTime))));
			_harmony.Patch(fixedDeltaTimeGetter, postfix: new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.OverrideTimestopperFixedDeltaTime))));
			_harmony.Patch(timeScaleGetter, postfix: new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.OverrideTimestopperTimeScale))));
			_timestopperHooksInstalled = true;
			return true;
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not connect to The Timestopper's player-time hooks: " + exception.Message);
			return false;
		}
	}

	private void PatchPlatformerClasses(Assembly gameAssembly)
	{
		Type platformerType = gameAssembly.GetType("PlatformerMovement") ??
			FindTypeBySimpleName(gameAssembly, "PlatformerMovement");
		if (platformerType == null)
		{
			Logger.LogWarning("PlatformerMovement was not found; Clash remains unavailable.");
			return;
		}

		int patched = 0;
		foreach (MethodInfo method in platformerType.GetMethods(
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
		{
			if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null ||
				!MethodUsesEnemyClock(method))
			{
				continue;
			}
			try
			{
				PatchPlayerVelocityScope(method);
				PatchPlayerRigidbodyCalls(method);
				_harmony.Patch(method, transpiler: new HarmonyMethod(
					typeof(Patches).GetMethod(nameof(Patches.ReplacePlatformerTimeReads))));
				patched++;
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch PlatformerMovement." + method.Name + ": " + exception.Message);
			}
		}
		Logger.LogInfo("Clash local-player timing installed across " + patched +
			" PlatformerMovement methods; remote network rigs are not modified.");
	}

	private void PatchPlayerWeaponClasses(Assembly gameAssembly, bool skipExternalTranspilers)
	{
		foreach (string typeName in PlayerWeaponTypeNames)
		{
			Type weaponType = gameAssembly.GetType(typeName) ??
				FindTypeBySimpleName(gameAssembly, typeName);
			if (weaponType == null)
			{
				continue;
			}

			foreach (MethodInfo method in weaponType.GetMethods(
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
				{
					continue;
				}

				PatchPlayerVelocityScope(method);
				PatchPlayerRigidbodyCalls(method);
				if (skipExternalTranspilers && GetExternalTranspilerOwner(method) != null)
				{
					continue;
				}

				try
				{
					_harmony.Patch(method,
						transpiler: new HarmonyMethod(
							typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerArmamentTimeReads))));
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch player weapon timing " +
						weaponType.Name + "." + method.Name + ": " + exception.Message);
				}
			}

			PatchPlayerStateMachineTypes(weaponType, skipExternalTranspilers, useWeaponClock: true);
		}
	}

	private void PatchHookArm(Assembly gameAssembly)
	{
		Type hookType = gameAssembly.GetType("HookArm") ?? FindTypeBySimpleName(gameAssembly, "HookArm");
		if (hookType == null)
		{
			Logger.LogWarning("HookArm was not found; Whiplash remains on the world clock.");
			return;
		}

		string[] methodNames = { "Update", "FixedUpdate", "SemiBlockCheck", "UpdateLineRendererPositions" };
		foreach (string methodName in methodNames)
		{
			MethodInfo method = hookType.GetMethod(methodName,
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (method == null || method.IsAbstract || method.GetMethodBody() == null)
			{
				continue;
			}
			try
			{
				PatchPlayerVelocityScope(method);
				PatchPlayerRigidbodyCalls(method);
				string transpilerName = methodName == "FixedUpdate"
					? nameof(Patches.ReplaceHookArmFixedUpdateTimeReads)
					: nameof(Patches.ReplacePlayerArmamentTimeReads);
				_harmony.Patch(method,
					transpiler: new HarmonyMethod(typeof(Patches).GetMethod(transpilerName)));
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch HookArm." + methodName + ": " + exception.Message);
			}
		}
		Logger.LogInfo("HookArm real-time 1.0 coverage installed; anti-HP time reads preserved=" +
			Patches.PreservedHookArmAntiHpReads + " (expected 2).");
	}

	private void PatchPlayerFeedbackClasses(Assembly gameAssembly)
	{
		foreach (string typeName in PlayerFeedbackTypeNames)
		{
			Type feedbackType = gameAssembly.GetType(typeName) ??
				FindTypeBySimpleName(gameAssembly, typeName);
			if (feedbackType == null)
			{
				continue;
			}

			int patchedMethods = 0;
			foreach (MethodInfo method in feedbackType.GetMethods(
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
				{
					continue;
				}

				try
				{
					_harmony.Patch(method,
						postfix: feedbackType.Name == "TimeController"
							? new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ReassertSandevistanTime)))
							: null,
						transpiler: new HarmonyMethod(
							typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerWeaponTimeReads))));
					patchedMethods++;
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch player feedback timing " +
						feedbackType.Name + "." + method.Name + ": " + exception.Message);
				}
			}

			int patchedCoroutines = PatchPlayerStateMachineTypes(feedbackType, skipExternalTranspilers: false);
			if (DebugLogging)
			{
				LogDebug("Player feedback timing: " + feedbackType.Name +
					" methods=" + patchedMethods + " coroutines=" + patchedCoroutines);
			}
		}
	}

	private void PatchRiddenRocket(Assembly gameAssembly)
	{
		Type grenadeType = gameAssembly.GetType("Grenade") ?? FindTypeBySimpleName(gameAssembly, "Grenade");
		if (grenadeType == null)
		{
			return;
		}

		foreach (MethodInfo method in grenadeType.GetMethods(
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
		{
			if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
			{
				continue;
			}

			try
			{
				if (method.Name == "FixedUpdate")
				{
					_harmony.Patch(method,
						prefix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.RiddenRocketSpeedPrefix))),
						finalizer: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.RiddenRocketSpeedPostfix))),
						transpiler: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ReplaceRiddenRocketTimeReads))));
				}
				else
				{
					_harmony.Patch(method,
						transpiler: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ReplaceRiddenRocketTimeReads))));
				}
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch ridden rocket timing " +
					method.Name + ": " + exception.Message);
			}
		}
	}

	private void PatchBoostedEnemyClasses(Assembly gameAssembly)
	{
		int patchedMethods = 0;
		int patchedCoroutines = 0;
		Type enemyIdentifierType = gameAssembly.GetType("EnemyIdentifier") ??
			FindTypeBySimpleName(gameAssembly, "EnemyIdentifier");
		MethodInfo identifierAwake = enemyIdentifierType?.GetMethod("Awake",
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		MethodInfo identifierStart = enemyIdentifierType?.GetMethod("Start",
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (identifierAwake != null && identifierStart != null)
		{
			HarmonyMethod designationPostfix = new HarmonyMethod(
				typeof(Patches).GetMethod(nameof(Patches.DesignateEnemyOnSpawn)));
			_harmony.Patch(identifierAwake, postfix: designationPostfix);
			// Start does not reroll: it only retries ApplyDesignatedBoost after the
			// enemy's health, animator and navigation references are initialized.
			_harmony.Patch(identifierStart, postfix: designationPostfix);
		}
		else
		{
			Logger.LogWarning("EnemyIdentifier.Awake/Start was not found; persistent enemy Sandevistan designations cannot be installed.");
		}

		foreach (string methodName in new[] { "ConfigureSpeed", "ApplySpeedModifiers" })
		{
			MethodInfo speedMethod = typeof(Enemy).GetMethod(methodName,
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (speedMethod != null)
			{
				_harmony.Patch(speedMethod,
					postfix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.RecaptureEnemyBaseMotion))));
			}
		}

		Type enemyScriptType = gameAssembly.GetType("EnemyScript") ?? FindTypeBySimpleName(gameAssembly, "EnemyScript");
		Type[] allTypes;
		try
		{
			allTypes = gameAssembly.GetTypes();
		}
		catch (ReflectionTypeLoadException exception)
		{
			allTypes = exception.Types;
		}

		foreach (Type type in allTypes)
		{
			if (type == null)
			{
				continue;
			}
			bool isEnemyBase = type == typeof(Enemy) || type == enemyScriptType;
			bool isEnemy = isEnemyBase || typeof(Enemy).IsAssignableFrom(type) ||
				(enemyScriptType != null && enemyScriptType.IsAssignableFrom(type));
			if (!isEnemy && type.Name != "Projectile")
			{
				continue;
			}
			if (type.IsAbstract || type.IsInterface)
			{
				continue;
			}

			foreach (MethodInfo method in type.GetMethods(
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
				{
					continue;
				}
				bool isProjectileStart = type.Name == "Projectile" && method.Name == "Start";
				if (!isProjectileStart && !MethodUsesEnemyClock(method))
				{
					continue;
				}
				try
				{
					HarmonyMethod prefix = new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.EnterEnemyScope)));
					HarmonyMethod finalizer = new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ExitEnemyScope)));
					bool animatorFeedsRigidbody =
						(type.Name == "ZombieMelee" && method.Name == "Update") ||
						(type.Name == "Guttertank" && method.Name == "FixedUpdate") ||
						(type.Name == "Gutterman" && method.Name == "FixedUpdate") ||
						(type.Name == "Ferryman" && method.Name == "Update") ||
						(type.Name == "Mannequin" && method.Name == "FixedUpdate") ||
						(type.Name == "Mindflayer" && method.Name == "FixedUpdate") ||
						(type.Name == "Minotaur" &&
							(method.Name == "Update" || method.Name == "FixedUpdate")) ||
						(type.Name == "ZombieProjectiles" &&
							(method.Name == "FixedUpdate" || method.Name == "LateUpdate"));
					HarmonyMethod transpiler = new HarmonyMethod(typeof(Patches).GetMethod(animatorFeedsRigidbody
						? nameof(Patches.ReplaceBoostedEnemyAnimatorSpeedReads)
						: nameof(Patches.ReplaceBoostedEnemyTimeReads)));

					// One wrapper per method. A second speed prefix/postfix pair used a
					// different __state type and broke Harmony's IL wrapper. Velocity
					// conversion below already covers projectile movement.
					_harmony.Patch(method, prefix: prefix, finalizer: finalizer, transpiler: transpiler);

					if (type.Name == "Projectile" && method.Name == "Start")
					{
						_harmony.Patch(method,
							postfix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.MarkEnemyProjectile))));
					}
					patchedMethods++;
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch boosted enemy timing " +
						type.Name + "." + method.Name + ": " + exception.Message);
				}
			}
			foreach (Type nestedType in type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
			{
				MethodInfo moveNext = nestedType.GetMethod(
					"MoveNext",
					BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (moveNext == null || moveNext.IsAbstract || moveNext.GetMethodBody() == null ||
					!MethodUsesEnemyClock(moveNext))
				{
					continue;
				}
				try
				{
					_harmony.Patch(moveNext,
						prefix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.EnterEnemyScope))),
						finalizer: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ExitEnemyScope))),
						transpiler: new HarmonyMethod(typeof(Patches).GetMethod(nameof(Patches.ReplaceBoostedEnemyTimeReads))));
					patchedCoroutines++;
				}
				catch (Exception exception)
				{
					Logger.LogWarning("Could not patch boosted enemy coroutine " +
						nestedType.Name + ": " + exception.Message);
				}
			}
		}
		Logger.LogInfo("Enemy Sandevistan clock coverage: " + patchedMethods +
			" methods and " + patchedCoroutines + " coroutines (IL filtered).");
	}

	private static HashSet<MethodBase> GetEnemyClockMemberSet()
	{
		if (_enemyClockMemberSet != null)
		{
			return _enemyClockMemberSet;
		}
		MethodBase[] clockMembers =
		{
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime)),
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedDeltaTime)),
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.time)),
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedTime)),
			AccessTools.PropertyGetter(typeof(Time), nameof(Time.timeScale)),
			AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.Invoke), new[] { typeof(string), typeof(float) }),
			AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), new[] { typeof(string) }),
			AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), Type.EmptyTypes),
			AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(TimeSince) }),
			AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(float) }),
			AccessTools.PropertyGetter(typeof(Rigidbody), nameof(Rigidbody.velocity)),
			AccessTools.PropertySetter(typeof(Rigidbody), nameof(Rigidbody.velocity)),
			AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForce), new[] { typeof(Vector3), typeof(ForceMode) }),
			AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForce), new[] { typeof(Vector3) }),
			AccessTools.Constructor(typeof(WaitForSeconds), new[] { typeof(float) })
		};
		_enemyClockMemberSet = new HashSet<MethodBase>();
		foreach (MethodBase member in clockMembers)
		{
			if (member != null)
			{
				_enemyClockMemberSet.Add(member);
			}
		}
		return _enemyClockMemberSet;
	}

	private static bool MethodUsesEnemyClock(MethodBase method)
	{
		if (method == null || method.GetMethodBody() == null)
		{
			return false;
		}
		HashSet<MethodBase> clockMemberSet = GetEnemyClockMemberSet();
		try
		{
			foreach (KeyValuePair<System.Reflection.Emit.OpCode, object> instruction in PatchProcessor.ReadMethodBody(method))
			{
				if (instruction.Value is MethodBase calledMethod &&
					clockMemberSet.Contains(calledMethod))
				{
					return true;
				}
			}
		}
		catch (Exception)
		{
			return false;
		}
		return false;
	}

	// ImprovedCameraMovement (ukmod_improvedcamera) drives its springs, shake and
	// view-roll from CameraController.LateUpdate with the world clock, so its
	// recovery and animations stalled during Sandevistan. Move it to the player clock.
	private void PatchExternalCameraMod()
	{
		foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
		{
			if (assembly.GetName().Name != "ukmod_improvedcamera")
			{
				continue;
			}

			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException exception)
			{
				types = exception.Types;
			}

			int patched = 0;
			foreach (Type type in types)
			{
				if (type == null || type.IsAbstract || type.IsInterface)
				{
					continue;
				}
				foreach (MethodInfo method in type.GetMethods(
					BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
				{
					if (method.IsAbstract || method.IsSpecialName || method.GetMethodBody() == null)
					{
						continue;
					}
					try
					{
						_harmony.Patch(method,
							transpiler: new HarmonyMethod(
								typeof(Patches).GetMethod(nameof(Patches.ReplacePlayerWeaponTimeReads))));
						patched++;
					}
					catch (Exception exception)
					{
						Logger.LogWarning("Could not patch ImprovedCameraMovement " +
							type.Name + "." + method.Name + ": " + exception.Message);
					}
				}
			}
			Logger.LogInfo("ImprovedCameraMovement compatibility: " + patched + " methods moved to the player clock.");
			return;
		}
	}

	private static Type FindTypeBySimpleName(Assembly assembly, string typeName)
	{
		try
		{
			foreach (Type type in assembly.GetTypes())
			{
				if (type.Name == typeName)
				{
					return type;
				}
			}
		}
		catch (ReflectionTypeLoadException exception)
		{
			foreach (Type type in exception.Types)
			{
				if (type != null && type.Name == typeName)
				{
					return type;
				}
			}
		}

		return null;
	}

	private int PatchPlayerStateMachineTypes(
		Type parentType,
		bool skipExternalTranspilers = true,
		bool useWeaponClock = false)
	{
		int patchedCount = 0;
		foreach (Type nestedType in parentType.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
		{
			MethodInfo moveNext = nestedType.GetMethod(
				"MoveNext",
				BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (moveNext == null || moveNext.IsAbstract || moveNext.GetMethodBody() == null)
			{
				continue;
			}

			PatchPlayerVelocityScope(moveNext);
			PatchPlayerRigidbodyCalls(moveNext);
			if (skipExternalTranspilers && GetExternalTranspilerOwner(moveNext) != null)
			{
				continue;
			}

			try
			{
				string transpilerName = useWeaponClock
					? nameof(Patches.ReplacePlayerArmamentTimeReads)
					: nameof(Patches.ReplacePlayerTimeReads);
				_harmony.Patch(moveNext,
					transpiler: new HarmonyMethod(
						typeof(Patches).GetMethod(transpilerName)));
				patchedCount++;
			}
			catch (Exception exception)
			{
				Logger.LogWarning("Could not patch player coroutine " +
					nestedType.Name + ": " + exception.Message);
			}
		}

		return patchedCount;
	}

	private string GetExternalTranspilerOwner(MethodInfo method)
	{
		HarmonyLib.Patches patches = Harmony.GetPatchInfo(method);
		if (patches?.Transpilers == null)
		{
			return null;
		}

		foreach (Patch transpiler in patches.Transpilers)
		{
			if (transpiler.owner != PluginGuid)
			{
				return transpiler.owner;
			}
		}

		return null;
	}

	private void TrySpawnGhost()
	{
		if (!_visualsEnabled.Value || !_afterimagesEnabled.Value || _ghostShader == null || !EnsurePlayer())
		{
			return;
		}
		if (_playerRenderers == null || _playerRenderers.Length == 0)
		{
			return;
		}
		Vector3 position = _player.transform.position;
		float now = Time.unscaledTime;
		float elapsed = Mathf.Max(now - _lastMotionSampleTime, 0.0001f);
		float speed = (position - _lastMotionSamplePos).magnitude / elapsed;
		float speedFactor = Mathf.InverseLerp(1.5f, 18f, speed);
		_lastMotionSamplePos = position;
		_lastMotionSampleTime = now;

		float spacing = Mathf.Clamp(_ghostSpacing.Value, 0.05f, 2f) * Mathf.Lerp(1f, 0.55f, speedFactor);
		float distance = (position - _lastGhostPos).magnitude;
		if (distance < spacing)
		{
			_nextGhostTime = now + 0.03f;
			return;
		}

		int quality = Mathf.Clamp(_visualQuality.Value, 1, 4);
		int maxGhosts = Mathf.Clamp(_maxGhosts.Value, 1, 150);
		maxGhosts = Mathf.RoundToInt(maxGhosts * (quality == 1 ? 0.55f : quality == 3 ? 1.35f : quality == 4 ? 1.6f : 1f));
		maxGhosts = Mathf.Clamp(maxGhosts, 1, 150);

		float lifetime = Mathf.Clamp(_fadeDuration.Value, 0.08f, 2f);
		float trailMultiplier = Mathf.Clamp(_afterimageTrailMultiplier.Value, 0.5f, 3f);
		lifetime = Mathf.Clamp(lifetime * trailMultiplier, 0.08f, 4f);
		float qualityIntervalScale = quality == 1 ? 1.35f : quality == 4 ? 0.55f : quality == 3 ? 0.78f : 1f;
		float requestedInterval = Mathf.Clamp(_trailInterval.Value, 0.02f, 0.2f) *
			qualityIntervalScale * Mathf.Lerp(1f, 0.65f, speedFactor);
		// Do not sample faster than the configured pool can retain for the full
		// lifetime; otherwise fast movement would recycle echoes before they fade.
		float interval = Mathf.Max(requestedInterval, lifetime / maxGhosts);
		_nextGhostTime = now + interval;
		// Full: recycle the oldest so the trail never gaps right behind the player.
		while (_activeGhosts.Count >= maxGhosts)
		{
			GhostSnapshot oldest = _activeGhosts[0];
			_activeGhosts.RemoveAt(0);
			oldest.Root.SetActive(false);
			_ghostPool.Push(oldest);
		}

		GhostSnapshot snapshot = _ghostPool.Count > 0 ? _ghostPool.Pop() : CreateGhostSnapshot();
		if (snapshot == null)
		{
			if (!_warnedSnapshotFailure)
			{
				Logger.LogWarning((object)"Could not create an afterimage from the player's renderers.");
				_warnedSnapshotFailure = true;
			}
			_nextGhostTime = Time.unscaledTime + 0.5f;
			return;
		}

		CaptureGhost(snapshot, position, _player.transform.rotation);
		snapshot.SpawnedAt = Time.unscaledTime;
		snapshot.Lifetime = lifetime;
		snapshot.MotionIntensity = speedFactor;
		snapshot.BaseScale = snapshot.Root.transform.localScale.x;
		snapshot.BasePosition = snapshot.Root.transform.position;
		snapshot.Root.SetActive(true);
		_activeGhosts.Add(snapshot);
		_lastGhostPos = position;
	}

	private GhostSnapshot CreateGhostSnapshot()
	{
		if (_ghostShader == null)
		{
			return null;
		}

		GhostSnapshot snapshot = new GhostSnapshot();
		snapshot.Root = new GameObject("SandevistanAfterimage");
		snapshot.Root.layer = 2;
		snapshot.Root.SetActive(false);
		if (_playerRenderers != null)
		{
			foreach (Renderer source in _playerRenderers)
		{
			if (source == null)
			{
				continue;
			}

			SkinnedMeshRenderer skinnedRenderer = source as SkinnedMeshRenderer;
			MeshFilter sourceMeshFilter = skinnedRenderer == null ? source.GetComponent<MeshFilter>() : null;
			if (skinnedRenderer == null && (sourceMeshFilter == null || sourceMeshFilter.sharedMesh == null))
			{
				continue;
			}

			GameObject partObject = new GameObject(source.name);
			partObject.layer = 2;
			// BakeMesh already contains the deformed pose in renderer space. A
			// direct world-space part avoids replaying bone/ancestor scales.
			partObject.transform.SetParent(snapshot.Root.transform, false);
			MeshFilter meshFilter = partObject.AddComponent<MeshFilter>();
			MeshRenderer meshRenderer = partObject.AddComponent<MeshRenderer>();
			meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
			meshRenderer.receiveShadows = false;
			meshRenderer.lightProbeUsage = LightProbeUsage.Off;
			meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

			GhostPart part = new GhostPart
			{
				SourceRenderer = source,
				SourceTransform = source.transform,
				SourceSkinnedRenderer = skinnedRenderer,
				SnapshotTransform = partObject.transform,
				SnapshotMeshFilter = meshFilter,
				SnapshotRenderer = meshRenderer,
				PropertyBlock = new MaterialPropertyBlock()
			};

			if (skinnedRenderer != null)
			{
				part.BakedMesh = new Mesh { name = "SandevistanAfterimageMesh" };
				meshFilter.sharedMesh = part.BakedMesh;
			}
			else
			{
				meshFilter.sharedMesh = sourceMeshFilter.sharedMesh;
			}

			Material[] sourceMaterials = source.sharedMaterials;
			if (sourceMaterials.Length == 0)
			{
				meshRenderer.sharedMaterial = GetGhostMaterial(null);
			}
			else
			{
				Material[] ghostMaterials = new Material[sourceMaterials.Length];
				for (int i = 0; i < sourceMaterials.Length; i++)
				{
					ghostMaterials[i] = GetGhostMaterial(sourceMaterials[i]);
				}
				meshRenderer.sharedMaterials = ghostMaterials;
			}
			snapshot.Parts.Add(part);
		}
		}

		if (snapshot.Parts.Count == 0)
		{
			UnityEngine.Object.Destroy(snapshot.Root);
			return null;
		}
		return snapshot;
	}

	private Material GetGhostMaterial(Material source)
	{
		if (source == null && _defaultGhostMaterial != null)
		{
			return _defaultGhostMaterial;
		}
		if (source != null && _ghostMaterialCache.TryGetValue(source, out Material cached))
		{
			return cached;
		}

		Material material = new Material(_ghostShader)
		{
			name = "SandevistanAfterimageMaterial",
			renderQueue = 3000
		};
		if (source != null && source.mainTexture != null)
		{
			material.mainTexture = source.mainTexture;
		}
		if (source != null)
		{
			_ghostMaterialCache.Add(source, material);
		}
		else
		{
			_defaultGhostMaterial = material;
		}
		return material;
	}

	private void CaptureGhost(GhostSnapshot snapshot, Vector3 position, Quaternion rotation)
	{
		Vector3 manualOffset = new Vector3(
			Mathf.Clamp(_ghostOffsetX.Value, -5f, 5f),
			Mathf.Clamp(_ghostOffsetY.Value, -5f, 5f),
			Mathf.Clamp(_ghostOffsetZ.Value, -5f, 5f));
		Quaternion manualRotation = Quaternion.Euler(
			Mathf.Clamp(_ghostPitch.Value, -45f, 45f),
			Mathf.Clamp(_ghostYaw.Value, -45f, 45f),
			Mathf.Clamp(_ghostRoll.Value, -45f, 45f));
		Vector3 modelOrigin = _playerModelRoot != null ? _playerModelRoot.position : position;
		Vector3 basePosition = modelOrigin + rotation * manualOffset;
		Quaternion baseRotation = rotation * manualRotation;
		Quaternion inverseBaseRotation = Quaternion.Inverse(baseRotation);
		snapshot.Root.transform.position = basePosition;
		snapshot.Root.transform.rotation = baseRotation;
		snapshot.Root.transform.localScale = Vector3.one;

		foreach (GhostPart part in snapshot.Parts)
		{
			if (part.SnapshotRenderer == null || part.SnapshotTransform == null ||
				part.SourceRenderer == null || part.SourceTransform == null)
			{
				part.CapturedVisible = false;
				if (part.SnapshotRenderer != null)
				{
					part.SnapshotRenderer.enabled = false;
				}
				continue;
			}

			// BakeMesh produces vertices relative to the source renderer. Preserve
			// that renderer's world transform instead of replaying its bone hierarchy.
			part.SnapshotTransform.localPosition = inverseBaseRotation *
				(part.SourceTransform.position - basePosition);
			part.SnapshotTransform.localRotation = inverseBaseRotation *
				part.SourceTransform.rotation;
			part.SnapshotTransform.localScale = part.SourceSkinnedRenderer != null
				? part.SourceTransform.parent != null ? part.SourceTransform.parent.lossyScale : Vector3.one
				: part.SourceTransform.lossyScale;
			part.CapturedVisible = part.SourceRenderer.enabled && part.SourceRenderer.gameObject.activeInHierarchy;
			part.SnapshotRenderer.enabled = part.CapturedVisible;
			if (part.CapturedVisible && part.SourceSkinnedRenderer != null)
			{
				// BakeMesh includes the renderer's own scale; the clone restores its parent's world scale.
				part.SourceSkinnedRenderer.BakeMesh(part.BakedMesh, useScale: true);
				part.BakedMesh.RecalculateBounds();
			}
			if (DebugLogging && !_ghostCaptureLogged)
			{
				LogDebug("Afterimage part " + part.SourceTransform.name +
					" srcBounds=" + part.SourceRenderer.bounds.size.ToString("0.000") +
					" ghostBounds=" + part.SnapshotRenderer.bounds.size.ToString("0.000") +
					" srcCenter=" + part.SourceRenderer.bounds.center.ToString("0.00") +
					" ghostCenter=" + part.SnapshotRenderer.bounds.center.ToString("0.00") +
					" bakedVerts=" + (part.BakedMesh != null ? part.BakedMesh.vertexCount : -1) +
					" bakedLocalBounds=" + (part.BakedMesh != null ? part.BakedMesh.bounds.size.ToString("0.000") : "n/a") +
					" srcPos=" + part.SourceTransform.position.ToString("0.00") +
					" ghostPos=" + part.SnapshotTransform.position.ToString("0.00") +
					" lossyScale=" + part.SourceTransform.lossyScale.ToString("0.000"));
			}
		}
		// Scale is linear around the model origin: 1 preserves the source,
		// 2 doubles it and 3 triples it. Skinned parts retain their parent scale.
		float requestedScale = Mathf.Clamp(_ghostScale.Value, 0.1f, 3f);
		snapshot.Root.transform.localScale = Vector3.one * requestedScale;
		_ghostCaptureLogged = true;
	}

	private void UpdateGhosts()
	{
		if (_activeGhosts.Count == 0 || Time.timeScale <= TimeEpsilon)
		{
			return;
		}
		Camera camera = ResolvePlayerCamera();
		for (int i = _activeGhosts.Count - 1; i >= 0; i--)
		{
			GhostSnapshot snapshot = _activeGhosts[i];
			snapshot.Age = Mathf.Clamp01((Time.unscaledTime - snapshot.SpawnedAt) / snapshot.Lifetime);
			if (snapshot.Age >= 1f)
			{
				snapshot.Root.SetActive(false);
				_ghostPool.Push(snapshot);
				_activeGhosts.RemoveAt(i);
				continue;
			}

			Color color = Color.Lerp(
				PsychoActive
					? Color.Lerp(new Color(1f, 0.02f, 0.2f, 1f), new Color(1f, 0.85f, 0.05f, 1f), Mathf.PingPong(snapshot.Age * 3f + i * 0.21f, 1f))
					: GetGhostColor(snapshot.Age),
				new Color(0.55f, 1f, 0.75f, 1f),
				snapshot.MotionIntensity * 0.25f) * Mathf.Clamp(_ghostIntensity.Value, 0.5f, 3f);
			float fade = Mathf.Pow(1f - snapshot.Age, Mathf.Clamp(_ghostFadeExponent.Value, 0.5f, 4f));
			// Bright "birth" flash, then a slight shrink as the echo dissolves.
			float birth = 1f - SandevistanFx.Smooth(snapshot.Age / 0.18f);
			color = Color.Lerp(color, Color.white, birth * 0.45f);
			snapshot.Root.transform.localScale = Vector3.one *
				(snapshot.BaseScale * Mathf.Lerp(1f, 0.94f, SandevistanFx.Smooth(snapshot.Age)));
			// Echoes stutter sideways around their captured origin while the mind is breaking.
			float stutter = _cyberFx.Spasm * 0.25f * CyberFxAmount();
			if (stutter > 0f)
			{
				snapshot.Root.transform.position = snapshot.BasePosition + snapshot.Root.transform.right *
					(Mathf.Sin(Time.unscaledTime * 53f + snapshot.SpawnedAt * 17f) * stutter * 0.35f);
			}
			else
			{
				snapshot.Root.transform.position = snapshot.BasePosition;
			}
			color.a = Mathf.Clamp01(_ghostOpacity.Value) *
				Mathf.Lerp(0.55f, 1f, snapshot.MotionIntensity) * fade;
			// Distance fade: echoes farther than AfterimageFadeDistance disappear.
			// 0 disables distance fading (time-based fade only).
			float fadeDistance = Mathf.Clamp(_ghostFadeDistance.Value, 0f, 100f);
			if (fadeDistance > 0f && camera != null)
			{
				float dist = Vector3.Distance(camera.transform.position, snapshot.Root.transform.position);
				float distFade = Mathf.Clamp01(1f - dist / fadeDistance);
				color.a *= distFade;
			}
			foreach (GhostPart part in snapshot.Parts)
			{
				if (part.SnapshotRenderer == null || part.PropertyBlock == null)
				{
					continue;
				}
				bool visible = part.CapturedVisible;
				if (visible && camera != null)
				{
					Bounds bounds = part.SnapshotRenderer.bounds;
					Vector3 nearestPoint = bounds.ClosestPoint(camera.transform.position);
					float clearance = Mathf.Clamp(_cameraClearance.Value, 0.1f, 1.5f);
					if (bounds.Contains(camera.transform.position) ||
						(Vector3.SqrMagnitude(nearestPoint - camera.transform.position) < clearance * clearance &&
							Vector3.Dot(bounds.center - camera.transform.position, camera.transform.forward) > -0.25f))
					{
						visible = false;
					}
				}
				part.SnapshotRenderer.enabled = visible;
				part.PropertyBlock.Clear();
				part.PropertyBlock.SetColor(ColorPropertyId, color);
				part.PropertyBlock.SetColor(BaseColorPropertyId, color);
				part.SnapshotRenderer.SetPropertyBlock(part.PropertyBlock);
			}
		}
	}

	private static Color GetGhostColor(float age)
	{
		float segment = Mathf.Clamp01(age) * 5f;
		if (segment < 1f)
		{
			return Color.Lerp(Palette[0], Palette[1], segment);
		}
		if (segment < 2f)
		{
			return Color.Lerp(Palette[1], Palette[2], segment - 1f);
		}
		if (segment < 3f)
		{
			return Color.Lerp(Palette[2], Palette[3], segment - 2f);
		}
		if (segment < 4f)
		{
			return Color.Lerp(Palette[3], Palette[4], segment - 3f);
		}
		return Color.Lerp(Palette[4], Palette[5], segment - 4f);
	}

	private void CleanupGhosts()
	{
		foreach (GhostSnapshot snapshot in _activeGhosts)
		{
			DestroyGhostSnapshot(snapshot);
		}
		foreach (GhostSnapshot snapshot in _ghostPool)
		{
			DestroyGhostSnapshot(snapshot);
		}
		_activeGhosts.Clear();
		_ghostPool.Clear();
	}

	private void RecycleActiveGhosts()
	{
		int recycled = _activeGhosts.Count;
		foreach (GhostSnapshot snapshot in _activeGhosts)
		{
			if (snapshot == null)
			{
				continue;
			}
			if (snapshot.Root != null)
			{
				snapshot.Root.SetActive(false);
			}
			_ghostPool.Push(snapshot);
		}
		_activeGhosts.Clear();
		LogDebug("Recycled " + recycled + " active afterimages without destroying the pool.");
	}

	private static void DestroyGhostSnapshot(GhostSnapshot snapshot)
	{
		if (snapshot == null)
		{
			return;
		}
		foreach (GhostPart part in snapshot.Parts)
		{
			if (part.BakedMesh != null)
			{
				UnityEngine.Object.Destroy(part.BakedMesh);
			}
		}
		if (snapshot.Root != null)
		{
			UnityEngine.Object.Destroy(snapshot.Root);
		}
	}

	private void DestroyGhostMaterials()
	{
		foreach (Material material in _ghostMaterialCache.Values)
		{
			if (material != null)
			{
				UnityEngine.Object.Destroy(material);
			}
		}
		_ghostMaterialCache.Clear();
		if (_defaultGhostMaterial != null)
		{
			UnityEngine.Object.Destroy(_defaultGhostMaterial);
			_defaultGhostMaterial = null;
		}
	}

	private Shader ResolveGhostShader()
	{
		string[] array = new string[3] { "Sprites/Default", "UI/Default", "Legacy Shaders/Particles/Alpha Blended" };
		for (int i = 0; i < array.Length; i++)
		{
			Shader val = Shader.Find(array[i]);
			if ((Object)(object)val != (Object)null)
			{
				return val;
			}
		}
		return null;
	}

	private void SetupAudio()
	{
		_audio = ((Component)this).gameObject.AddComponent<AudioSource>();
		_audio.playOnAwake = false;
		_audio.spatialBlend = 0f;
		_audio.ignoreListenerPause = false;
		_activeAudio = ((Component)this).gameObject.AddComponent<AudioSource>();
		_activeAudio.playOnAwake = false;
		_activeAudio.loop = true;
		_activeAudio.spatialBlend = 0f;
		_activeAudio.ignoreListenerPause = false;
		_startClip = LoadWavAsset("sandevistan_start.wav", "SandevistanStart");
		_activeClip = LoadWavAsset("sandevistan_active.wav", "SandevistanActive");
		_endClip = LoadWavAsset("sandevistan_end.wav", "SandevistanEnd");
		_cyberpsychosisClip = LoadWavAsset("cyberpsichosis.wav", "Cyberpsychosis");
		if (_cyberpsychosisClip != null)
		{
			Logger.LogInfo("Cyberpsychosis audio loaded (" + (_cyberpsychosisChance.Value * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "% activation chance).");
		}
		if ((Object)(object)_startClip == (Object)null)
		{
			Logger.LogInfo("sandevistan_start.wav unavailable; using synthesized activation audio.");
			_startClip = SynthStartClip();
		}
		if ((Object)(object)_activeClip == (Object)null)
		{
			Logger.LogInfo("sandevistan_active.wav unavailable; using synthesized active ambience.");
			_activeClip = SynthActiveClip();
		}
		if ((Object)(object)_endClip == (Object)null)
		{
			Logger.LogInfo("sandevistan_end.wav unavailable; using synthesized deactivation audio.");
			_endClip = SynthEndClip();
		}
	}

	private AudioClip LoadWavAsset(string fileName, string clipName)
	{
		byte[] data = ReadWavBytes(fileName);
		if (data == null)
		{
			return null;
		}
		AudioClip clip = DecodeWav(data, clipName);
		if (clip == null)
		{
			Logger.LogWarning("Could not decode WAV asset: " + fileName + ". Using synthesized fallback.");
		}
		return clip;
	}

	private byte[] ReadWavBytes(string fileName)
	{
		try
		{
			string directoryName = Path.GetDirectoryName(((BaseUnityPlugin)this).Info.Location);
			if (string.IsNullOrEmpty(directoryName))
			{
				Logger.LogWarning("Could not resolve the plugin directory for audio asset " + fileName + ".");
				return null;
			}

			string[] candidates =
			{
				Path.Combine(directoryName, fileName),
				Path.Combine(directoryName, "assets", fileName)
			};
			bool found = false;
			foreach (string path in candidates)
			{
				if (!File.Exists(path))
				{
					continue;
				}

				found = true;
				byte[] data = File.ReadAllBytes(path);
				if (IsGitLfsPointer(data))
				{
					Logger.LogError("Audio asset is a Git LFS pointer instead of WAV data: " + path + ". Restore the real audio file before installing the mod.");
					continue;
				}
				if (data.Length < 12 ||
					Encoding.ASCII.GetString(data, 0, 4) != "RIFF" ||
					Encoding.ASCII.GetString(data, 8, 4) != "WAVE")
				{
					Logger.LogWarning("Audio asset is not a RIFF/WAVE file: " + path);
					continue;
				}
				Logger.LogInfo("Loaded audio asset: " + path);
				return data;
			}

			if (!found)
			{
				Logger.LogWarning("Audio asset not found next to the plugin or in its assets directory: " + fileName);
			}
		}
		catch (Exception exception)
		{
			Logger.LogWarning("Could not read audio asset " + fileName + ": " + exception.Message);
		}
		return null;
	}

	private static bool IsGitLfsPointer(byte[] data)
	{
		const string marker = "version https://git-lfs.github.com/spec/v1";
		return data != null && data.Length >= marker.Length &&
			Encoding.ASCII.GetString(data, 0, marker.Length) == marker;
	}

	private void DestroyAudioClips()
	{
		if (_startClip != null)
		{
			UnityEngine.Object.Destroy(_startClip);
			_startClip = null;
		}
		if (_activeClip != null)
		{
			UnityEngine.Object.Destroy(_activeClip);
			_activeClip = null;
		}
		if (_endClip != null)
		{
			UnityEngine.Object.Destroy(_endClip);
			_endClip = null;
		}
		if (_cyberpsychosisClip != null)
		{
			UnityEngine.Object.Destroy(_cyberpsychosisClip);
			_cyberpsychosisClip = null;
		}
	}

	private void PlaySfx(AudioClip clip)
	{
		if ((Object)(object)_audio != (Object)null && (Object)(object)clip != (Object)null)
		{
			_audio.PlayOneShot(clip, _sfxVolume.Value);
		}
	}

	private AudioClip DecodeWav(byte[] data, string clipName)
	{
		try
		{
			if (data == null || data.Length < 44 ||
				Encoding.ASCII.GetString(data, 0, 4) != "RIFF" ||
				Encoding.ASCII.GetString(data, 8, 4) != "WAVE")
			{
				return null;
			}

			int audioFormat = 0;
			int channels = 0;
			int sampleRate = 0;
			int bitsPerSample = 0;
			int dataOffset = -1;
			int dataLength = 0;
			int chunkOffset = 12;
			while (chunkOffset <= data.Length - 8)
			{
				string chunkId = Encoding.ASCII.GetString(data, chunkOffset, 4);
				int chunkSize = BitConverter.ToInt32(data, chunkOffset + 4);
				int chunkDataOffset = chunkOffset + 8;
				if (chunkSize < 0 || chunkSize > data.Length - chunkDataOffset)
				{
					return null;
				}

				if (chunkId == "fmt ")
				{
					if (chunkSize < 16)
					{
						return null;
					}
					audioFormat = BitConverter.ToUInt16(data, chunkDataOffset);
					channels = BitConverter.ToUInt16(data, chunkDataOffset + 2);
					sampleRate = BitConverter.ToInt32(data, chunkDataOffset + 4);
					bitsPerSample = BitConverter.ToUInt16(data, chunkDataOffset + 14);
					if (audioFormat == 0xFFFE && chunkSize >= 40)
					{
						audioFormat = BitConverter.ToUInt16(data, chunkDataOffset + 24);
					}
				}
				else if (chunkId == "data" && dataOffset < 0)
				{
					dataOffset = chunkDataOffset;
					dataLength = chunkSize;
				}

				chunkOffset = chunkDataOffset + chunkSize + (chunkSize & 1);
			}

			bool integerPcm = audioFormat == 1 &&
				(bitsPerSample == 8 || bitsPerSample == 16 || bitsPerSample == 24 || bitsPerSample == 32);
			bool floatPcm = audioFormat == 3 && bitsPerSample == 32;
			if ((!integerPcm && !floatPcm) || channels < 1 || channels > 8 ||
				sampleRate < 8000 || sampleRate > 384000 || dataOffset < 0 || dataLength <= 0)
			{
				return null;
			}

			int bytesPerSample = bitsPerSample / 8;
			int frameSize = bytesPerSample * channels;
			if (frameSize <= 0 || dataLength % frameSize != 0)
			{
				return null;
			}

			int sampleCount = dataLength / bytesPerSample;
			int frameCount = sampleCount / channels;
			float[] samples = new float[sampleCount];
			for (int i = 0; i < sampleCount; i++)
			{
				int offset = dataOffset + i * bytesPerSample;
				float sample;
				if (floatPcm)
				{
					sample = BitConverter.ToSingle(data, offset);
					if (float.IsNaN(sample) || float.IsInfinity(sample))
					{
						sample = 0f;
					}
				}
				else if (bitsPerSample == 8)
				{
					sample = (data[offset] - 128) / 128f;
				}
				else if (bitsPerSample == 16)
				{
					sample = BitConverter.ToInt16(data, offset) / 32768f;
				}
				else if (bitsPerSample == 24)
				{
					int value = data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16);
					if ((value & 0x800000) != 0)
					{
						value |= unchecked((int)0xFF000000);
					}
					sample = value / 8388608f;
				}
				else
				{
					sample = BitConverter.ToInt32(data, offset) / 2147483648f;
				}
				samples[i] = Mathf.Clamp(sample, -1f, 1f);
			}

			AudioClip clip = AudioClip.Create(clipName, frameCount, channels, sampleRate, false);
			if (clip == null || !clip.SetData(samples, 0))
			{
				if (clip != null)
				{
					UnityEngine.Object.Destroy(clip);
				}
				return null;
			}
			return clip;
		}
		catch (Exception exception)
		{
			Logger.LogWarning("WAV decoding failed for " + clipName + ": " + exception.Message);
			return null;
		}
	}

	private static AudioClip SynthStartClip()
	{
		int num = 52920;
		float[] array = new float[num];
		for (int i = 0; i < num; i++)
		{
			array[i] = Mathf.Sin((float)i * 0.1f) * 0.1f * Mathf.Exp((float)(-i) / (float)num);
		}
		AudioClip val = AudioClip.Create("SandevistanStart", num, 1, 44100, false);
		val.SetData(array, 0);
		return val;
	}

	private static AudioClip SynthEndClip()
	{
		int num = 35280;
		float[] array = new float[num];
		for (int i = 0; i < num; i++)
		{
			array[i] = Mathf.Cos((float)i * 0.1f) * 0.1f * Mathf.Exp((float)(-i) / (float)num);
		}
		AudioClip val = AudioClip.Create("SandevistanEnd", num, 1, 44100, false);
		val.SetData(array, 0);
		return val;
	}

	private static AudioClip SynthActiveClip()
	{
		int sampleCount = 44100;
		float[] samples = new float[sampleCount];
		for (int i = 0; i < sampleCount; i++)
		{
			float t = i / 44100f;
			float pulse = Mathf.Sin(t * Mathf.PI * 2f * 46f) * 0.018f;
			float overtone = Mathf.Sin(t * Mathf.PI * 2f * 92f) * 0.008f;
			samples[i] = Mathf.Clamp(pulse + overtone, -0.12f, 0.12f);
		}
		AudioClip clip = AudioClip.Create("SandevistanActive", sampleCount, 1, 44100, false);
		clip.SetData(samples, 0);
		clip.name = "SandevistanActive";
		return clip;
	}

	static SandevistanPlugin()
	{
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
	}
}
