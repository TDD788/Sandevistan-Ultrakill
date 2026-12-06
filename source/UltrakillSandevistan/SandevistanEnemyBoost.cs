using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using Type = System.Type;
using UnityEngine;
using UnityEngine.AI;

namespace UltrakillSandevistan;

/// <summary>
/// Runs enemies carrying a persistent spawn designation (and their projectiles)
/// on the player's clock instead of the slowed world clock. Enemy AI delta time,
/// animators and NavMeshAgents are accelerated; rigidbody reads/writes are
/// converted by the Harmony scope in Patches. Boosts are removed and restored
/// when Sandevistan ends, without clearing the enemies' spawn designations.
/// </summary>
[DefaultExecutionOrder(10000)]
internal sealed class SandevistanEnemyBoost : MonoBehaviour
{
    // Scope state used by the transpiled time/rigidbody calls. 0 means "not boosted".
    internal static float CurrentFactor;
    internal static float CurrentRate;
    internal static SandevistanEnemyBoost CurrentBoost;

    private static readonly List<SandevistanEnemyBoost> Active = new List<SandevistanEnemyBoost>();

    private NavMeshAgent _agent;
    private Animator _animator;
    private Enemy _enemy;
    private CustomGravity _customGravity;
    private Rigidbody[] _gravityBodies;
    private float _baseSpeed;
    private float _baseAngularSpeed;
    private float _baseAcceleration;
    private float _baseAnimatorSpeed = 1f;
    private bool _captured;
    private bool _visualApplied;
    private float _time;
    private float _nextDiagnosticAt;
    private TrailRenderer _trail;
    private GameObject _trailRoot;
    private Material _trailMaterial;
    private Transform _trailAnchor;
    private Vector3 _trailAnchorOffset;

    private sealed class RendererVisualState
    {
        internal Renderer Renderer;
        internal Material[] OriginalMaterials;
        internal Material[] BoostedMaterials;
    }

    private readonly List<RendererVisualState> _rendererVisuals = new List<RendererVisualState>();

    internal float Rate
    {
        get
        {
            if (!SandevistanPlugin.IsActive)
            {
                return 1f;
            }
            return Time.timeScale <= 0.0001f
                ? 0f
                : SandevistanPlugin.PlayerDeltaFactor * SandevistanPlugin.EnemyPlayerClockMultiplier;
        }
    }

    internal float Now => _time;

    internal float Elapsed(TimeSince timeSince) => _time - timeSince.time;

    internal TimeSince FromSeconds(float seconds) => new TimeSince { time = _time - seconds };

    internal float Factor
    {
        get
        {
            float worldRatio = SandevistanPlugin.WorldTimeRatio;
            return worldRatio > 0.0001f ? Rate / worldRatio : 1f;
        }
    }

    private void Awake()
    {
        _time = Time.time;
        _enemy = GetComponent<Enemy>();
        _customGravity = GetComponentInChildren<CustomGravity>(true);
        _gravityBodies = GetComponentsInChildren<Rigidbody>(true);
        _agent = GetComponent<NavMeshAgent>();
        if (_agent != null)
        {
            _baseSpeed = _agent.speed;
            _baseAngularSpeed = _agent.angularSpeed;
            _baseAcceleration = _agent.acceleration;
        }
        _animator = GetComponentInChildren<Animator>();
        if (_animator != null)
        {
            _baseAnimatorSpeed = _animator.speed;
        }
        _captured = true;
        ApplyVisualMarker();
        CreateTrail();
        if (!Active.Contains(this))
        {
            Active.Add(this);
        }
    }

    private void Update()
    {
        if (!_captured)
        {
            return;
        }
        if (_trailRoot != null)
        {
            _trailRoot.transform.position = _trailAnchor != null
                ? _trailAnchor.TransformPoint(_trailAnchorOffset)
                : transform.position;
            _trailRoot.transform.localScale = Vector3.one;
        }
        _time += Time.unscaledDeltaTime * Rate;
        float factor = Factor;
        if (_agent != null)
        {
            _agent.speed = _baseSpeed * factor;
            _agent.angularSpeed = _baseAngularSpeed * factor;
            // Acceleration is distance/time². Without this conversion the agent
            // has a huge target speed but takes ~100x longer to reach it.
            _agent.acceleration = _baseAcceleration * factor * factor;
        }
        if (_animator != null)
        {
            _animator.speed = _baseAnimatorSpeed * factor;
        }
        if (SandevistanPlugin.DebugLogging && Time.unscaledTime >= _nextDiagnosticAt)
        {
            _nextDiagnosticAt = Time.unscaledTime + 0.5f;
            Rigidbody body = GetComponent<Rigidbody>();
            SandevistanPlugin.LogDebug("Enemy boost tick: " + name +
                " rate=" + Rate.ToString("0.00") +
                " factor=" + factor.ToString("0.00") +
                " agent=" + (_agent != null
                    ? _agent.speed.ToString("0.00") + "/" + _baseSpeed.ToString("0.00") +
                        " vel=" + _agent.velocity.magnitude.ToString("0.00") +
                        " desired=" + _agent.desiredVelocity.magnitude.ToString("0.00") +
                        " accel=" + _agent.acceleration.ToString("0.00") + "/" + _baseAcceleration.ToString("0.00") +
                        " updatePos=" + _agent.updatePosition
                    : "none") +
                " animator=" + (_animator != null
                    ? _animator.speed.ToString("0.00") + "/" + _baseAnimatorSpeed.ToString("0.00")
                    : "none") +
                " rb=" + (body != null ? body.velocity.magnitude.ToString("0.00") : "none"));
        }
    }

    private void FixedUpdate()
    {
        if (!_captured || !SandevistanPlugin.IsActive ||
            (_customGravity != null && _customGravity.isActiveAndEnabled) ||
            (_enemy != null && _enemy.grounded))
        {
            return;
        }
        float factor = Factor;
        float additionalGravityScale = factor * factor - 1f;
        if (additionalGravityScale <= 0.0001f)
        {
            return;
        }
        foreach (Rigidbody body in _gravityBodies)
        {
            if (body != null && !body.isKinematic && body.useGravity)
            {
                // Native gravity still runs on the slowed world step. Supply only
                // the missing acceleration before Unity solves this physics step.
                body.AddForce(Physics.gravity * additionalGravityScale, ForceMode.Acceleration);
            }
        }
    }

    internal void RecaptureBaseMotion()
    {
        if (_agent != null)
        {
            _baseSpeed = _agent.speed;
            _baseAngularSpeed = _agent.angularSpeed;
            _baseAcceleration = _agent.acceleration;
        }
        if (_animator != null)
        {
            _baseAnimatorSpeed = _animator.speed;
        }
    }

    private void OnDestroy()
    {
        Restore();
        Active.Remove(this);
    }

    private void Restore()
    {
        if (!_captured)
        {
            return;
        }
        if (_agent != null)
        {
            _agent.speed = _baseSpeed;
            _agent.angularSpeed = _baseAngularSpeed;
            _agent.acceleration = _baseAcceleration;
        }
        if (_animator != null)
        {
            _animator.speed = _baseAnimatorSpeed;
        }
        RebaseTimeSinceFields();
        RestoreVisualMarker();
        if (_trailRoot != null)
        {
            Destroy(_trailRoot);
            _trailRoot = null;
            _trail = null;
        }
        if (_trailMaterial != null)
        {
            Destroy(_trailMaterial);
            _trailMaterial = null;
        }
        _captured = false;
    }

    private void CreateTrail()
    {
        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive") ??
            Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default") ?? Shader.Find("Standard");
        if (shader == null)
        {
            return;
        }
        _trailMaterial = new Material(shader)
        {
            name = "SandevistanEnemyTrail",
            hideFlags = HideFlags.HideAndDontSave,
            renderQueue = 3000
        };

        Bounds modelBounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;
        Renderer anchorRenderer = null;
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(false))
        {
            if (renderer == null || renderer is TrailRenderer ||
                (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)))
            {
                continue;
            }
            if (anchorRenderer == null)
            {
                anchorRenderer = renderer;
            }
            if (!hasBounds)
            {
                modelBounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                modelBounds.Encapsulate(renderer.bounds);
            }
        }
        _trailAnchor = anchorRenderer != null ? anchorRenderer.transform : transform;
        _trailAnchorOffset = _trailAnchor.InverseTransformPoint(
            hasBounds ? modelBounds.center : transform.position);
        float modelHeight = hasBounds ? modelBounds.size.y : 1f;
        float trailWidth = Mathf.Max(0.001f, modelHeight * 0.12f);

        // Projectiles often already have a TrailRenderer. Unity refuses a second
        // one on the same GameObject and returns null, aborting boost Awake.
        _trailRoot = new GameObject("SandevistanEnemyTrail");
        // Keep trail width in model/world units instead of inheriting tiny or
        // huge enemy scales. Update follows the model anchor independently.
        _trailRoot.transform.SetParent(null, false);
        _trailRoot.transform.localScale = Vector3.one;
        _trailRoot.transform.position = hasBounds ? modelBounds.center : transform.position;
        _trail = _trailRoot.AddComponent<TrailRenderer>();
        _trail.sharedMaterial = _trailMaterial;
        _trail.alignment = LineAlignment.View;
        _trail.time = 0.45f;
        _trail.minVertexDistance = Mathf.Max(0.001f, modelHeight * 0.04f);
        _trail.startWidth = trailWidth;
        _trail.endWidth = 0f;
        _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _trail.receiveShadows = false;
        _trail.autodestruct = false;
        _trail.emitting = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.03f, 0.58f), 0f),
                new GradientColorKey(new Color(0.62f, 0.04f, 1f), 0.52f),
                new GradientColorKey(new Color(1f, 0.05f, 0.08f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.65f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });
        _trail.colorGradient = gradient;
    }

    private void ApplyVisualMarker()
    {
        if (_visualApplied)
        {
            return;
        }
        Color temporalColor = new Color(1f, 0.03f, 0.58f, 1f);
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer))
            {
                continue;
            }
            Material[] originalMaterials = renderer.sharedMaterials;
            Material[] boostedMaterials = new Material[originalMaterials.Length];
            for (int i = 0; i < originalMaterials.Length; i++)
            {
                Material source = originalMaterials[i];
                if (source == null)
                {
                    continue;
                }
                Material boosted = new Material(source)
                {
                    name = source.name + "_SandevistanEnemy",
                    hideFlags = HideFlags.HideAndDontSave
                };
                if (boosted.HasProperty("_Color"))
                {
                    boosted.SetColor("_Color", temporalColor);
                }
                if (boosted.HasProperty("_BaseColor"))
                {
                    boosted.SetColor("_BaseColor", temporalColor);
                }
                if (boosted.HasProperty("_EmissionColor"))
                {
                    boosted.SetColor("_EmissionColor", temporalColor * 1.8f);
                    boosted.EnableKeyword("_EMISSION");
                }
                boostedMaterials[i] = boosted;
            }
            _rendererVisuals.Add(new RendererVisualState
            {
                Renderer = renderer,
                OriginalMaterials = originalMaterials,
                BoostedMaterials = boostedMaterials
            });
            renderer.sharedMaterials = boostedMaterials;
        }
        _visualApplied = true;
    }

    private void RestoreVisualMarker()
    {
        if (!_visualApplied)
        {
            return;
        }
        foreach (RendererVisualState state in _rendererVisuals)
        {
            if (state.Renderer != null)
            {
                Material[] currentMaterials = state.Renderer.sharedMaterials;
                for (int i = 0; i < currentMaterials.Length; i++)
                {
                    if (i < state.BoostedMaterials.Length && i < state.OriginalMaterials.Length &&
                        currentMaterials[i] == state.BoostedMaterials[i])
                    {
                        currentMaterials[i] = state.OriginalMaterials[i];
                    }
                }
                state.Renderer.sharedMaterials = currentMaterials;
            }
            foreach (Material material in state.BoostedMaterials)
            {
                if (material != null)
                {
                    Destroy(material);
                }
            }
        }
        _rendererVisuals.Clear();
        _visualApplied = false;
    }

    private void RebaseTimeSinceFields()
    {
        float worldOffset = Time.time - _time;
        if (Mathf.Abs(worldOffset) <= 0.0001f)
        {
            return;
        }
        foreach (Component component in GetComponents<Component>())
        {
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
                }
            }
        }
    }

    internal static SandevistanEnemyBoost BoostForExecutionInstance(object instance)
    {
        if (instance == null || !SandevistanPlugin.IsActive)
        {
            return null;
        }
        if (instance is Component directComponent && directComponent != null)
        {
            return directComponent.GetComponentInParent<SandevistanEnemyBoost>();
        }
        for (Type current = instance.GetType(); current != null; current = current.BaseType)
        {
            foreach (FieldInfo field in current.GetFields(
                BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (field.IsStatic)
                {
                    continue;
                }
                object value;
                try
                {
                    value = field.GetValue(instance);
                }
                catch (System.Exception)
                {
                    continue;
                }
                if (value is Component owner && owner != null)
                {
                    SandevistanEnemyBoost boost = owner.GetComponentInParent<SandevistanEnemyBoost>();
                    if (boost != null)
                    {
                        return boost;
                    }
                }
            }
        }
        return null;
    }

    internal static float FactorFor(Component component)
    {
        if (component == null || !SandevistanPlugin.IsActive)
        {
            return 0f;
        }
        SandevistanEnemyBoost boost = component.GetComponentInParent<SandevistanEnemyBoost>();
        return boost != null ? boost.Factor : 0f;
    }

    internal static float RateFor(Component component)
    {
        if (component == null || !SandevistanPlugin.IsActive)
        {
            return 0f;
        }
        SandevistanEnemyBoost boost = component.GetComponentInParent<SandevistanEnemyBoost>();
        return boost != null ? boost.Rate : 0f;
    }

    private static readonly RandomNumberGenerator SpawnEntropy = RandomNumberGenerator.Create();
    private static readonly byte[] SpawnEntropyBytes = new byte[4];

    // Called once from EnemyIdentifier.Awake. The designation belongs to the
    // enemy, not to a Sandevistan activation, so it survives every on/off cycle.
    internal static void DesignateEnemyOnSpawn(Enemy enemy)
    {
        if (enemy == null)
        {
            return;
        }

        SandevistanEnemyDesignation designation = enemy.GetComponent<SandevistanEnemyDesignation>();
        if (designation == null)
        {
            designation = enemy.gameObject.AddComponent<SandevistanEnemyDesignation>();
            float roll = NextEntropyUnitInterval();
            designation.IsSandevistan = roll < Mathf.Clamp01(SandevistanPlugin.EnemySpawnChance);
            SandevistanPlugin.LogDebug("Enemy Sandevistan spawn designation: " + enemy.name +
                " roll=" + roll.ToString("0.000000") +
                " chance=" + SandevistanPlugin.EnemySpawnChance.ToString("0.00") +
                " selected=" + designation.IsSandevistan);
        }

        ApplyDesignatedBoost(enemy);
    }

    private static float NextEntropyUnitInterval()
    {
        // RandomNumberGenerator reads OS entropy rather than Unity's seeded PRNG.
        // Divide by 2^32 to produce a value in [0, 1), without a 1.0 endpoint.
        SpawnEntropy.GetBytes(SpawnEntropyBytes);
        uint value = System.BitConverter.ToUInt32(SpawnEntropyBytes, 0);
        return (float)(value / 4294967296d);
    }

    internal static void ApplyDesignatedBoost(Enemy enemy)
    {
        if (!SandevistanPlugin.IsActive || !SandevistanPlugin.EnemySandevistanEnabled ||
            enemy == null || !enemy.gameObject.activeInHierarchy || enemy.health <= 0f)
        {
            return;
        }
        SandevistanEnemyDesignation designation = enemy.GetComponent<SandevistanEnemyDesignation>();
        if (designation == null || !designation.IsSandevistan ||
            enemy.GetComponent<SandevistanEnemyBoost>() != null)
        {
            return;
        }

        SandevistanEnemyBoost boost = enemy.gameObject.AddComponent<SandevistanEnemyBoost>();
        SandevistanPlugin.LogDebug("Enemy Sandevistan: " + enemy.name +
            " factor=" + boost.Factor.ToString("0.00") +
            " agent=" + (boost._agent != null) +
            " animator=" + (boost._animator != null) +
            " rigidbodies=" + enemy.GetComponentsInChildren<Rigidbody>(true).Length +
            " markedRenderers=" + boost._rendererVisuals.Count +
            " persistentSpawnDesignation=True");
        SandevistanPlugin.LogInfo("Sandevistan: designated enemy activates Sandevistan -> " + enemy.name);
    }

    internal static void RefreshDesignatedEnemies()
    {
        if (!SandevistanPlugin.IsActive)
        {
            return;
        }
        foreach (Enemy enemy in Object.FindObjectsOfType<Enemy>())
        {
            ApplyDesignatedBoost(enemy);
        }
    }

    internal static SandevistanEnemyBoost FindNearestEnemyBoost(Vector3 position, float maxDistance)
    {
        SandevistanEnemyBoost nearest = null;
        float nearestDistance = maxDistance * maxDistance;
        foreach (SandevistanEnemyBoost boost in Active)
        {
            if (boost == null || boost.GetComponent<Enemy>() == null)
            {
                continue;
            }
            float distance = (boost.transform.position - position).sqrMagnitude;
            if (distance <= nearestDistance)
            {
                nearest = boost;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    internal static void ClearAll()
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            SandevistanEnemyBoost boost = Active[i];
            if (boost != null)
            {
                boost.Restore();
                Destroy(boost);
            }
        }
        Active.Clear();
        CurrentBoost = null;
        CurrentFactor = 0f;
        CurrentRate = 0f;
    }
}

/// <summary>
/// Persistent per-enemy spawn decision. This component is deliberately not
/// removed by SandevistanEnemyBoost.ClearAll(), so activations never reroll it.
/// </summary>
internal sealed class SandevistanEnemyDesignation : MonoBehaviour
{
    internal bool IsSandevistan;
}
