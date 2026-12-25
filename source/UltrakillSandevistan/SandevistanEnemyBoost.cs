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
    private static readonly FieldInfo DefaultSpeedField = typeof(Enemy).GetField(
        "defaultSpeed", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly Dictionary<Type, FieldInfo[]> TimeSinceFields =
        new Dictionary<Type, FieldInfo[]>();

    private NavMeshAgent _agent;
    private Animator _animator;
    private Enemy _enemy;
    private CustomGravity _customGravity;
    private Rigidbody[] _gravityBodies;
    private float _baseSpeed;
    private float _baseAngularSpeed;
    private float _baseAcceleration;
    private float _baseAnimatorSpeed = 1f;
    private float _baseDefaultSpeed;
    private bool _hasDefaultSpeed;
    private bool _captured;
    private bool _visualApplied;
    private float _lastAppliedAgentSpeed;
    private float _lastAppliedAgentAngularSpeed;
    private float _lastAppliedAgentAcceleration;
    private float _lastAppliedAnimatorSpeed;
    private SandevistanEnemyAfterimage _afterimages;
    private SandevistanRibbon _projectileTrail;
    private float _time;
    private float _nextDiagnosticAt;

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
        if (_enemy != null && DefaultSpeedField != null)
        {
            _baseDefaultSpeed = (float)DefaultSpeedField.GetValue(_enemy);
            _hasDefaultSpeed = true;
        }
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
        _afterimages = new SandevistanEnemyAfterimage();
        _afterimages.Initialize(transform);
        ApplyVisualMarker();
        if (_enemy == null && GetComponent<Projectile>() != null)
        {
            _projectileTrail = new SandevistanRibbon(lines: 1, skipNewest: 0);
        }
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
        _time += Time.unscaledDeltaTime * Rate;
        float factor = Factor;
        if (_agent != null)
        {
            _agent.speed = _baseSpeed * factor;
            _agent.angularSpeed = _baseAngularSpeed * factor;
            // Acceleration is distance/time². Without this conversion the agent
            // has a huge target speed but takes ~100x longer to reach it.
            _agent.acceleration = _baseAcceleration * factor * factor;
            _lastAppliedAgentSpeed = _agent.speed;
            _lastAppliedAgentAngularSpeed = _agent.angularSpeed;
            _lastAppliedAgentAcceleration = _agent.acceleration;
        }
        if (_animator != null)
        {
            _animator.speed = _baseAnimatorSpeed * factor;
            _lastAppliedAnimatorSpeed = _animator.speed;
        }
        _afterimages?.Tick();
        _projectileTrail?.Tick(transform.position, transform.right,
            new Color(1f, 0.15f, 0.45f), new Color(0.1f, 0.85f, 1f),
            SandevistanPlugin.ProjectileTrailAmount, 0f);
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
            // Only an external write establishes a new base. Capturing our own
            // boosted value would multiply the base again on every modifier call.
            bool speedWasBoosted = Mathf.Approximately(_agent.speed, _lastAppliedAgentSpeed);
            if (!speedWasBoosted)
            {
                _baseSpeed = _agent.speed;
            }
            if (_enemy != null && DefaultSpeedField != null)
            {
                float defaultSpeed = (float)DefaultSpeedField.GetValue(_enemy);
                if (speedWasBoosted && SandevistanPlugin.IsActive &&
                    !Mathf.Approximately(defaultSpeed, _baseDefaultSpeed))
                {
                    // ApplySpeedModifiers can cache our boosted nma.speed in
                    // Enemy.defaultSpeed. Normalize that cache before the next
                    // grounded update or Sandevistan restoration reads it.
                    defaultSpeed /= Mathf.Max(Factor, 0.0001f);
                    DefaultSpeedField.SetValue(_enemy, defaultSpeed);
                    _baseSpeed = defaultSpeed;
                }
                _baseDefaultSpeed = defaultSpeed;
                _hasDefaultSpeed = true;
            }
            if (!Mathf.Approximately(_agent.angularSpeed, _lastAppliedAgentAngularSpeed))
            {
                _baseAngularSpeed = _agent.angularSpeed;
            }
            if (!Mathf.Approximately(_agent.acceleration, _lastAppliedAgentAcceleration))
            {
                _baseAcceleration = _agent.acceleration;
            }
        }
        if (_animator != null && !Mathf.Approximately(_animator.speed, _lastAppliedAnimatorSpeed))
        {
            _baseAnimatorSpeed = _animator.speed;
        }
    }

    private void OnDestroy()
    {
        Restore();
        _afterimages?.Destroy();
        _projectileTrail?.Destroy();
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
        if (_enemy != null && DefaultSpeedField != null && _hasDefaultSpeed)
        {
            DefaultSpeedField.SetValue(_enemy, _baseDefaultSpeed);
        }
        RebaseTimeSinceFields();
        // Nota: no se restaura el marcador visual (ApplyVisualMarker) aquí, de
        // modo que el glow/brillo del enemigo sandevistado persiste entre
        // activaciones/desactivaciones del Sandevistan.
        _afterimages?.Clear();
        _projectileTrail?.Clear();
        _captured = false;
    }

    // Vuelve a capturar el movimiento base y reaplica el factor de tiempo y el
    // marcador visual cuando el Sandevistan se reactiva tras haber estado
    // desactivado (sin esto los enemigos sandevistados se quedan quietos).
    internal void Reactivate()
    {
        _captured = true;
        float factor = Factor;
        if (_agent != null)
        {
            _agent.speed = _baseSpeed * factor;
            _agent.angularSpeed = _baseAngularSpeed * factor;
            _agent.acceleration = _baseAcceleration * factor * factor;
            _lastAppliedAgentSpeed = _agent.speed;
            _lastAppliedAgentAngularSpeed = _agent.angularSpeed;
            _lastAppliedAgentAcceleration = _agent.acceleration;
        }
        if (_animator != null)
        {
            _animator.speed = _baseAnimatorSpeed * factor;
            _lastAppliedAnimatorSpeed = _animator.speed;
        }
        if (!_visualApplied)
        {
            ApplyVisualMarker();
        }
    }

    private void ApplyVisualMarker()
    {
        if (_visualApplied)
        {
            return;
        }
        Color temporalColor = new Color(0.06f, 0.85f, 1f, 1f);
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
        foreach (Component component in GetComponentsInChildren<Component>(true))
        {
            if (component == null)
            {
                continue;
            }
            foreach (FieldInfo field in GetTimeSinceFields(component.GetType()))
            {
                TimeSince value = (TimeSince)field.GetValue(component);
                value.time += worldOffset;
                field.SetValue(component, value);
            }
        }
    }

    private static FieldInfo[] GetTimeSinceFields(Type type)
    {
        if (TimeSinceFields.TryGetValue(type, out FieldInfo[] cached))
        {
            return cached;
        }
        List<FieldInfo> fields = new List<FieldInfo>();
        for (Type current = type; current != null && current != typeof(MonoBehaviour); current = current.BaseType)
        {
            foreach (FieldInfo field in current.GetFields(
                BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (field.FieldType == typeof(TimeSince))
                {
                    fields.Add(field);
                }
            }
        }
        FieldInfo[] result = fields.ToArray();
        TimeSinceFields[type] = result;
        return result;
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
        SandevistanEnemyBoost existing = enemy.GetComponent<SandevistanEnemyBoost>();
        if (existing != null)
        {
            // El enemigo ya fue sandevistado antes: re-capturar su movimiento
            // para que no se quede quieto al reactivar el Sandevistan.
            existing.Reactivate();
            return;
        }
        SandevistanEnemyDesignation designation = enemy.GetComponent<SandevistanEnemyDesignation>();
        if (designation == null || !designation.IsSandevistan)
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
        Patches.CancelAllPendingEnemyInvokes();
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
