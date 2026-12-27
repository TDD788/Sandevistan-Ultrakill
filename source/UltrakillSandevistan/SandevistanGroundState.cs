using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Independent ground probe for the player plus the opt-in diagnostic log.
/// The probe does not depend on ULTRAKILL's GroundCheck chain, so it keeps
/// working when another movement mod replaces or disables that chain.
/// </summary>
internal static class SandevistanGroundState
{
    private const float GroundedTolerance = 0.16f;
    private const float ProbeDistance = 0.45f;

    private static Transform _root;
    private static Rigidbody _body;
    private static NewMovement _movement;
    private static Collider _collider;
    private static FieldInfo _groundCheckField;
    private static PropertyInfo _onGroundProperty;
    private static PropertyInfo _heavyFallProperty;
    private static Component _groundCheckComponent;
    private static FieldInfo _jumpCooldownField;
    private static FieldInfo _jumpingField;
    private static FieldInfo _fallingField;

    private static float _nextLogAt;
    private static int _gravityAddsInWindow;
    private static float _jumpGraceUntil;
    private static float _jumpCooldownStartedAt;
    private static float _jumpingStartedAt;
    private static bool _lastJumpCooldown;
    private static bool _lastJumping;

    // Unity's MonoBehaviour.Invoke timers run on Time.timeScale. NewMovement uses
    // Invoke("JumpReady", 0.2) and Invoke("NotJumping", 0.25); at 1% world speed
    // those fire ~20-25 real seconds later, which keeps jumpCooldown/jumping stuck.
    private const float JumpCooldownPlayerSeconds = 0.55f;
    private const float JumpingPlayerSeconds = 0.55f;

    internal static bool IsGrounded { get; private set; }
    internal static float GroundDistance { get; private set; } = -1f;
    internal static string GroundHitName { get; private set; } = "none";
    internal static bool GameOnGround { get; private set; }

    /// <summary>True while a jump just left the ground; the ground flag stays off.</summary>
    internal static bool JumpGraceActive => Time.unscaledTime < _jumpGraceUntil;

    /// <summary>True when the probe touches ground and the player is resting on it.</summary>
    internal static bool PlayerRestingOnGround =>
        IsGrounded && !JumpGraceActive && SandevistanPlayerVelocityScaler.LogicalVerticalVelocity > -1f;

    internal static void NotifyJump()
    {
        _jumpGraceUntil = Time.unscaledTime + 0.12f;
        _jumpingStartedAt = Time.unscaledTime;
    }

    internal static void Clear()
    {
        _root = null;
        _body = null;
        _movement = null;
        _collider = null;
        _groundCheckField = null;
        _onGroundProperty = null;
        _heavyFallProperty = null;
        _groundCheckComponent = null;
        IsGrounded = false;
        GroundDistance = -1f;
        GroundHitName = "none";
        GameOnGround = false;
        _jumpGraceUntil = 0f;
        _jumpCooldownStartedAt = 0f;
        _jumpingStartedAt = 0f;
        _lastJumpCooldown = false;
        _lastJumping = false;
    }

    internal static void Bind(Component movement, Rigidbody body)
    {
        Transform nextRoot = movement != null ? movement.transform : null;
        NewMovement nextMovement = movement as NewMovement;
        if (_root == nextRoot && _body == body && _movement == nextMovement && _root != null)
        {
            return;
        }
        _root = nextRoot;
        _body = body;
        _movement = nextMovement;
        _collider = _root != null ? _root.GetComponent<Collider>() : null;
        _groundCheckField = null;
        _onGroundProperty = null;
        _heavyFallProperty = null;
        _groundCheckComponent = null;
        IsGrounded = false;
        GroundDistance = -1f;
        GroundHitName = "none";
    }

    internal static void Sample()
    {
        if (!SandevistanPlugin.IsActive || _root == null || _body == null)
        {
            IsGrounded = false;
            GroundDistance = -1f;
            GroundHitName = "none";
            return;
        }

        if (_collider == null)
        {
            _collider = _root.GetComponent<Collider>() ?? _root.GetComponentInChildren<Collider>();
        }

        Bounds bounds;
        if (_collider != null)
        {
            bounds = _collider.bounds;
        }
        else
        {
            bounds = new Bounds(_root.position + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
        }

        float radius = Mathf.Max(0.08f, Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f);
        Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + radius + 0.01f, bounds.center.z);

        RaycastHit hit;
        bool found = Physics.SphereCast(
            origin, radius, Vector3.down, out hit, ProbeDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        if (found && !IsOwnCollider(hit.collider))
        {
            GroundDistance = hit.distance;
            GroundHitName = hit.collider != null ? hit.collider.name : "unknown";
            IsGrounded = hit.distance <= GroundedTolerance;
        }
        else
        {
            GroundDistance = -1f;
            GroundHitName = "none";
            IsGrounded = false;
        }

        GameOnGround = ReadGameOnGround();

        // ULTRAKILL's heavy-fall branch in NewMovement.FixedUpdate teleports the
        // player and zeroes the velocity every physics step while the flag is set.
        // If the game never registers the landing, that branch stays active and
        // the jump is swallowed. Clear it once the probe confirms contact.
        if (IsGrounded && !JumpGraceActive && SandevistanPlayerVelocityScaler.LogicalVerticalVelocity > -1f)
        {
            ClearHeavyFall();
        }
    }

    internal static void RegisterGravityAdd()
    {
        _gravityAddsInWindow++;
    }

    internal static void LogTick()
    {
        if (!SandevistanPlugin.DebugLogging || Time.unscaledTime < _nextLogAt)
        {
            return;
        }

        _nextLogAt = Time.unscaledTime + 0.5f;
        string window = _gravityAddsInWindow.ToString();
        _gravityAddsInWindow = 0;

        SandevistanPlugin.LogDebug(
            "ground probe=" + IsGrounded +
            " dist=" + GroundDistance.ToString("0.000") +
            " hit=" + GroundHitName +
            " game=" + GameOnGround +
            " resting=" + PlayerRestingOnGround +
            " heavyFall=" + ReadHeavyFall() +
            " | " + SandevistanPlayerVelocityScaler.DescribeState() +
            " | ts=" + Time.timeScale.ToString("0.00000") +
            " h=" + Time.fixedDeltaTime.ToString("0.00000") +
            " gravityAdds=" + window);
    }

    internal static int Install(Harmony harmony)
    {
        MethodInfo getter = AccessTools.PropertyGetter(typeof(GroundCheckGroup), "onGround");
        if (getter == null)
        {
            return 0;
        }

        harmony.Patch(getter, postfix: new HarmonyMethod(
            typeof(SandevistanGroundState), nameof(OnGroundPostfix)));
        return 1;
    }

    /// <summary>
    /// Keeps ULTRAKILL's own ground state aligned with the physical probe while
    /// Sandevistan is active. Only promotes "airborne" to "grounded" when the
    /// probe actually touches geometry and the player is not moving up.
    /// </summary>
    public static void OnGroundPostfix(GroundCheckGroup __instance, ref bool __result)
    {
        if (__result || !SandevistanPlugin.IsActive)
        {
            return;
        }
        if (__instance == null || _root == null ||
            (__instance.transform != _root && !__instance.transform.IsChildOf(_root)))
        {
            return;
        }

        // Rising player: ULTRAKILL must see "airborne" or the jump is
        // immediately cancelled and the landing sound repeats every frame.
        if (JumpGraceActive || SandevistanPlayerVelocityScaler.LogicalVerticalVelocity > 0.5f)
        {
            __result = false;
            return;
        }

        if (PlayerRestingOnGround)
        {
            __result = true;
        }
    }

    /// <summary>
    /// Releases NewMovement.jumpCooldown / jumping on the player's real clock so the
    /// slowed world clock does not stretch Unity's Invoke timers.
    /// </summary>
    internal static void TickPlayerTimers()
    {
        if (!SandevistanPlugin.IsActive || _movement == null || Time.timeScale <= 0.0001f)
        {
            return;
        }

        try
        {
            if (_jumpCooldownField == null)
            {
                _jumpCooldownField = AccessTools.Field(typeof(NewMovement), "jumpCooldown");
            }
            if (_jumpingField == null)
            {
                _jumpingField = AccessTools.Field(typeof(NewMovement), "jumping");
            }

            bool cooldown = _jumpCooldownField != null && (bool)_jumpCooldownField.GetValue(_movement);
            bool jumping = _jumpingField != null && (bool)_jumpingField.GetValue(_movement);

            if (cooldown && !_lastJumpCooldown)
            {
                _jumpCooldownStartedAt = Time.unscaledTime;
            }
            if (jumping && !_lastJumping)
            {
                _jumpingStartedAt = Time.unscaledTime;
            }

            if (cooldown && Time.unscaledTime - _jumpCooldownStartedAt >= JumpCooldownPlayerSeconds)
            {
                _jumpCooldownField.SetValue(_movement, false);
                cooldown = false;
            }
            if (jumping && Time.unscaledTime - _jumpingStartedAt >= JumpingPlayerSeconds)
            {
                _jumpingField.SetValue(_movement, false);
                jumping = false;
            }

            _lastJumpCooldown = cooldown;
            _lastJumping = jumping;
        }
        catch (Exception)
        {
        }
    }

    internal static string DescribeJumpState()
    {
        if (_movement == null)
        {
            return "movement=none";
        }

        try
        {
            if (_jumpCooldownField == null)
            {
                _jumpCooldownField = AccessTools.Field(typeof(NewMovement), "jumpCooldown");
            }
            if (_jumpingField == null)
            {
                _jumpingField = AccessTools.Field(typeof(NewMovement), "jumping");
            }
            if (_fallingField == null)
            {
                _fallingField = AccessTools.Field(typeof(NewMovement), "falling");
            }

            return "cooldown=" + ReadBool(_jumpCooldownField) +
                " jumping=" + ReadBool(_jumpingField) +
                " falling=" + ReadBool(_fallingField) +
                " probe=" + (IsGrounded ? "1" : "0") +
                " game=" + (GameOnGround ? "1" : "0") +
                " heavyFall=" + (ReadHeavyFall() ? "1" : "0");
        }
        catch (Exception)
        {
            return "movement=error";
        }
    }

    private static string ReadBool(FieldInfo field)
    {
        try
        {
            return field != null && (bool)field.GetValue(_movement) ? "1" : "0";
        }
        catch (Exception)
        {
            return "?";
        }
    }

    private static void ClearHeavyFall()
    {
        if (_groundCheckComponent == null)
        {
            return;
        }

        try
        {
            if (_heavyFallProperty == null)
            {
                _heavyFallProperty = AccessTools.Property(_groundCheckComponent.GetType(), "heavyFall");
            }

            if (_heavyFallProperty != null && _heavyFallProperty.CanWrite &&
                (bool)_heavyFallProperty.GetValue(_groundCheckComponent, null))
            {
                _heavyFallProperty.SetValue(_groundCheckComponent, false, null);
            }
        }
        catch (Exception)
        {
        }
    }

    private static bool ReadHeavyFall()
    {
        if (_groundCheckComponent == null)
        {
            return false;
        }

        try
        {
            if (_heavyFallProperty == null)
            {
                _heavyFallProperty = AccessTools.Property(_groundCheckComponent.GetType(), "heavyFall");
            }

            return _heavyFallProperty != null && (bool)_heavyFallProperty.GetValue(_groundCheckComponent, null);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool IsOwnCollider(Collider collider)
    {
        if (collider == null || _root == null)
        {
            return false;
        }

        Transform transform = collider.transform;
        return transform == _root || transform.IsChildOf(_root);
    }

    private static bool ReadGameOnGround()
    {
        try
        {
            if (_movement == null && _root != null)
            {
                _movement = _root.GetComponent<NewMovement>();
            }

            if (_movement == null)
            {
                return false;
            }

            if (_groundCheckField == null)
            {
                _groundCheckField = AccessTools.Field(typeof(NewMovement), "gc");
            }

            object groundCheck = _groundCheckField?.GetValue(_movement);
            _groundCheckComponent = groundCheck as Component;
            if (_groundCheckComponent == null)
            {
                return false;
            }

            if (_onGroundProperty == null)
            {
                _onGroundProperty = AccessTools.Property(_groundCheckComponent.GetType(), "onGround");
            }

            return _onGroundProperty != null && (bool)_onGroundProperty.GetValue(_groundCheckComponent, null);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
