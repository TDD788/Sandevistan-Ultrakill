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
    private static readonly Dictionary<Type, FieldInfo[]> ComponentFieldsCache =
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
    private bool _pendingDestroy;
    private float _lastAppliedAgentSpeed;
    private float _lastAppliedAgentAngularSpeed;
    private float _lastAppliedAgentAcceleration;
    private float _lastAppliedAnimatorSpeed;
    private SandevistanEnemyAfterimage _afterimages;
    private SandevistanRibbon _projectileTrail;
    private float _time;
    private float _nextDiagnosticAt;
    private float _lastFactor = 1f;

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
        SandevistanEnemyDesignation saved = GetComponent<SandevistanEnemyDesignation>();
        float offset = saved != null ? saved.ClockOffset : 0f;
        _time = Time.time + offset;
        RebaseTimeSinceFields(offset);
        _enemy = GetComponent<Enemy>();
        if (_enemy != null && DefaultSpeedField != null)
        {
            _baseDefaultSpeed = (float)DefaultSpeedField.GetValue(_enemy);
            _hasDefaultSpeed = true;
        }
        _customGravity = GetComponentInChildren<CustomGravity>(true);
        _gravityBodies = GetComponentsInChildren<Rigidbody>(true);
        _bodyCollider = GetComponentInChildren<Collider>(true);
        _agent = GetComponent<NavMeshAgent>();
        if (_agent != null)
        {
            _baseSpeed = _agent.speed;
            _baseAngularSpeed = _agent.angularSpeed;
            _baseAcceleration = _agent.acceleration;
        }
        _animator = GetComponentInChildren<Animator>(true);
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
        _lastFactor = Factor;
        // Restore() divides by this factor, so a body already in flight must be
        // converted on the way in or it crawls and then stops dead on the way out.
        if (_lastFactor > 0.0001f)
        {
        	foreach (Rigidbody body in _gravityBodies)
        	{
        		if (body != null && !body.isKinematic)
        		{
        			body.velocity *= _lastFactor;
        		}
        	}
        }
        if (!Active.Contains(this))
        {
            Active.Add(this);
        }
    }

    private void Update()
    {
        if (!_captured || Time.timeScale <= 0.0001f)
        {
            return;
        }
        _time += Time.unscaledDeltaTime * Rate;
        float factor = Factor;
        _lastFactor = factor;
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
        if (!_captured || !SandevistanPlugin.IsActive || IsSupported())
        {
            return;
        }
        bool customGravityActive = _customGravity != null && _customGravity.isActiveAndEnabled;
        float factor = Factor;
        float additionalGravityScale = factor * factor - 1f;
        if (additionalGravityScale <= 0.0001f)
        {
            return;
        }
        foreach (Rigidbody body in _gravityBodies)
        {
            if (body == null || body.isKinematic)
            {
                continue;
            }
            // Native gravity and CustomGravity both run on the slowed world step
            // (1x G). Supply the missing acceleration so boosted bodies fall at
            // the correct logical rate. CustomGravity bodies usually have
            // useGravity=false, so they need the same compensation as native ones.
            if (body.useGravity || customGravityActive)
            {
                body.AddForce(Physics.gravity * additionalGravityScale, ForceMode.Acceleration);
            }
        }
    }

    private static readonly RaycastHit[] GroundHits = new RaycastHit[16];
    private Collider _bodyCollider;

    // Enemy.grounded can stay true for part of a leap. Without the extra gravity
    // the enemy flies flat and then drops when the flag finally changes.
    private bool IsSupported()
    {
        if (_enemy == null)
        {
            return false;
        }
        if (_bodyCollider == null || !_bodyCollider.enabled)
        {
            _bodyCollider = GetComponentInChildren<Collider>(true);
        }
        if (_bodyCollider == null || !_bodyCollider.enabled)
        {
            return _enemy.grounded;
        }
        Bounds bounds = _bodyCollider.bounds;
        int count = Physics.RaycastNonAlloc(bounds.center, Vector3.down, GroundHits, bounds.extents.y + 0.35f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (!GroundHits[i].collider.transform.IsChildOf(transform))
            {
                return true;
            }
        }
        return false;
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
        // Restore even while paused; otherwise the boosted values would be
        // captured as the new base next time and compound.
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
        SandevistanEnemyDesignation designation = GetComponent<SandevistanEnemyDesignation>();
        if (designation != null)
        {
            designation.ClockOffset = _time - Time.time;
        }
        RebaseTimeSinceFields(Time.time - _time);
        // BoostedSetVelocity stored velocity * factor (physical). On exit we must
        // convert back to logical velocity or the leftover physical value makes
        // airborne enemies shoot off or hover when Sandevistan ends.
        if (_lastFactor > 0.0001f && !Mathf.Approximately(_lastFactor, 1f))
        {
            float inverse = 1f / _lastFactor;
            Rigidbody[] bodies = GetComponentsInChildren<Rigidbody>(true);
            foreach (Rigidbody body in bodies)
            {
                if (body == null || body.isKinematic) continue;
                body.velocity *= inverse;
            }
        }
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
        if (_pendingDestroy)
        {
            return;
        }
        _captured = true;
        float factor = Factor;
        _lastFactor = factor;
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
        ApplyVisualMarker();
    }

    private void ApplyVisualMarker()
    {
        // Only enemies carrying a persistent SandevistanEnemyDesignation own
        // cloned glow materials. They are created ONCE per enemy, reused across
        // Sandevistan on/off cycles (preventing _SandevistanEnemy_SandevistanEnemy
        // re-cloning), and destroyed cleanly in SandevistanEnemyDesignation.OnDestroy.
        if (_enemy == null)
        {
            return;
        }
        SandevistanEnemyDesignation designation = GetComponent<SandevistanEnemyDesignation>();
        if (designation == null)
        {
            return;
        }
        designation.ApplyPersistentGlow();
    }

    private void RebaseTimeSinceFields(float worldOffset)
    {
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

    private static FieldInfo[] GetComponentFields(Type type)
    {
        if (ComponentFieldsCache.TryGetValue(type, out FieldInfo[] cached))
        {
            return cached;
        }
        List<FieldInfo> fields = new List<FieldInfo>();
        for (Type current = type; current != null; current = current.BaseType)
        {
            foreach (FieldInfo field in current.GetFields(
                BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!field.IsStatic && typeof(Component).IsAssignableFrom(field.FieldType))
                {
                    fields.Add(field);
                }
            }
        }
        FieldInfo[] result = fields.ToArray();
        ComponentFieldsCache[type] = result;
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
        FieldInfo[] fields = GetComponentFields(instance.GetType());
        for (int i = 0; i < fields.Length; i++)
        {
            object value;
            try
            {
                value = fields[i].GetValue(instance);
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
        return null;
    }

    internal static Component OwnerOf(object instance)
    {
        if (instance is Component direct)
        {
            return direct;
        }
        if (instance == null)
        {
            return null;
        }
        foreach (FieldInfo field in GetComponentFields(instance.GetType()))
        {
            if (field.GetValue(instance) is Component owner && owner != null)
            {
                return owner;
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
    // The boost itself is NOT applied here: enemies spawn at normal speed even
    // while Sandevistan is active. The boost is applied by RefreshDesignatedEnemies
    // when Sandevistan activates (SetActive) or on the next activation cycle.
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

        // Do not call ApplyDesignatedBoost here. Newly spawned enemies always
        // start at normal world speed; the boost kicks in only when Sandevistan
        // is already active and RefreshDesignatedEnemies is called.
    }

    internal static float NextEntropyUnitInterval()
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
        if (existing != null && !existing._pendingDestroy)
        {
            existing.Reactivate();
            return;
        }
        SandevistanEnemyDesignation designation = enemy.GetComponent<SandevistanEnemyDesignation>();
        if (designation == null || !designation.IsSandevistan)
        {
            return;
        }

        SandevistanEnemyBoost boost = enemy.gameObject.AddComponent<SandevistanEnemyBoost>();
        if (SandevistanPlugin.DebugLogging)
        {
            SandevistanPlugin.LogDebug("Enemy Sandevistan: " + enemy.name +
                " factor=" + boost.Factor.ToString("0.00") +
                " agent=" + (boost._agent != null) +
                " animator=" + (boost._animator != null) +
                " rigidbodies=" + enemy.GetComponentsInChildren<Rigidbody>(true).Length +
                " markedRenderers=" + designation.OwnedMaterialCount +
                " persistentSpawnDesignation=True");
        }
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
        for (int i = 0; i < Active.Count; i++)
        {
            SandevistanEnemyBoost boost = Active[i];
            if (boost == null || boost._pendingDestroy || boost._enemy == null ||
                boost._enemy.health <= 0f || !boost.gameObject.activeInHierarchy)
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
        // Pending AI invokes are NOT cancelled: many enemies drive movement with
        // self-rescheduling invokes, so dropping one stops their logic for good.
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            SandevistanEnemyBoost boost = Active[i];
            if (boost != null)
            {
                boost._pendingDestroy = true;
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
/// It also owns the persistent glow materials so they are cloned once and
/// destroyed cleanly when the enemy GameObject is destroyed.
/// </summary>
internal sealed class SandevistanEnemyDesignation : MonoBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    internal bool IsSandevistan;
    // How far this enemy's own clock is ahead of the world clock.
    internal float ClockOffset;

    /// <summary>The Sandevistan enemy that owns a script or coroutine, or null.</summary>
    internal static SandevistanEnemyDesignation For(object instance)
    {
        Component owner = SandevistanEnemyBoost.OwnerOf(instance);
        SandevistanEnemyDesignation found = owner != null
            ? owner.GetComponentInParent<SandevistanEnemyDesignation>()
            : null;
        return found != null && found.IsSandevistan ? found : null;
    }
    private bool _glowApplied;
    private readonly List<Material> _ownedMaterials = new List<Material>();
    private readonly Dictionary<Material, Material> _clonedBySource = new Dictionary<Material, Material>();

    internal int OwnedMaterialCount => _ownedMaterials.Count;

    internal void ApplyPersistentGlow()
    {
        if (_glowApplied)
        {
            return;
        }
        // Glow is opt-in (Enemies.EnemyGlow, default false). When disabled the
        // enemy keeps its normal materials so the view is not obstructed when aiming.
        if (!SandevistanPlugin.EnemyGlowEnabled)
        {
            _glowApplied = true;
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
            bool changed = false;
            for (int i = 0; i < originalMaterials.Length; i++)
            {
                Material source = originalMaterials[i];
                if (source == null)
                {
                    continue;
                }
                if (!_clonedBySource.TryGetValue(source, out Material boosted) || boosted == null)
                {
                    boosted = new Material(source)
                    {
                        name = source.name + "_SandevistanEnemy",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    if (boosted.HasProperty(ColorId))
                    {
                        boosted.SetColor(ColorId, temporalColor);
                    }
                    if (boosted.HasProperty(BaseColorId))
                    {
                        boosted.SetColor(BaseColorId, temporalColor);
                    }
                    if (boosted.HasProperty(EmissionColorId))
                    {
                        boosted.SetColor(EmissionColorId, temporalColor * 1.8f);
                        boosted.EnableKeyword("_EMISSION");
                    }
                    _clonedBySource[source] = boosted;
                    _ownedMaterials.Add(boosted);
                }
                originalMaterials[i] = boosted;
                changed = true;
            }
            if (changed)
            {
                renderer.sharedMaterials = originalMaterials;
            }
        }
        _glowApplied = true;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _ownedMaterials.Count; i++)
        {
            Material mat = _ownedMaterials[i];
            if (mat != null)
            {
                Destroy(mat);
            }
        }
        _ownedMaterials.Clear();
        _clonedBySource.Clear();
    }
}
