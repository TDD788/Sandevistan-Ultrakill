using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Keeps the player's rigidbody moving on the player's clock while Unity's native
/// physics simulation runs on the slowed world clock. Enemy and world rigidbodies
/// are deliberately left entirely to Unity's normal physics integration.
/// </summary>
internal static class SandevistanPlayerVelocityScaler
{
    private static Transform _playerRoot;
    private static Rigidbody _body;
    private static float _worldRatio = 1f;
    private static float _playerRatio = 1f;
    private const float MaxLogicalFallSpeed = 120f;

    private static float _logicalVelocityFactor = 1f;
    private static int _scopeDepth;
    private static bool _velocityIsPhysical;
    private static float _originalMaxAngularVelocity;
    private static float _appliedMaxAngularVelocity;
    private static bool _maxAngularVelocityCaptured;

    internal static bool HasPlayerCodeScope => _scopeDepth > 0;

    private static readonly Dictionary<Type, FieldInfo> CoroutineOwnerFieldCache =
        new Dictionary<Type, FieldInfo>();

    internal static void Clear()
    {
        Restore();
        _body = null;
        _playerRoot = null;
        _originalMaxAngularVelocity = 0f;
        _appliedMaxAngularVelocity = 0f;
        _maxAngularVelocityCaptured = false;
    }

    internal static bool Bind(Component movement)
    {
        if (movement == null)
        {
            return false;
        }

        if (_body != null && _playerRoot == movement.transform)
        {
            SandevistanGroundState.Bind(movement, _body);
            return true;
        }

        Rigidbody body = FindPlayerBody(movement);
        if (body == null)
        {
            return false;
        }

        if (_body != body)
        {
            float previousWorldRatio = _worldRatio;
            float previousPlayerRatio = _playerRatio;
            Restore();
            _body = body;
            _playerRoot = movement.transform;
            if (SandevistanPlugin.IsActive)
            {
                Activate(previousWorldRatio, previousPlayerRatio);
            }
        }
        else
        {
            _playerRoot = movement.transform;
        }

        SandevistanGroundState.Bind(movement, body);
        return true;
    }

    internal static void Activate(float worldRatio, float playerRatio)
    {
        SetRatios(worldRatio, playerRatio);
        _scopeDepth = 0;

        if (_body == null || _body.isKinematic || _velocityIsPhysical)
        {
            return;
        }

        _body.velocity /= _logicalVelocityFactor;
        _body.angularVelocity /= _logicalVelocityFactor;
        ApplyAngularVelocityLimit();
        _velocityIsPhysical = true;
    }

    internal static void UpdateScale(float worldRatio, float playerRatio)
    {
        float previousFactor = _logicalVelocityFactor;
        SetRatios(worldRatio, playerRatio);

        if (!_velocityIsPhysical || _body == null || _body.isKinematic || previousFactor <= 0f)
        {
            return;
        }

        // Convert the existing physical velocity to the new world/player ratio
        // without changing the logical velocity seen by NewMovement.
        float conversion = previousFactor / _logicalVelocityFactor;
        _body.velocity *= conversion;
        _body.angularVelocity *= conversion;
        ApplyAngularVelocityLimit();
    }

    internal static void Restore()
    {
        Vector3 before = _body != null ? _body.velocity : Vector3.zero;
        bool wasPhysical = _velocityIsPhysical;
        float factor = _logicalVelocityFactor;

        if (wasPhysical && _body != null && !_body.isKinematic)
        {
            _body.velocity *= _logicalVelocityFactor;
            _body.angularVelocity *= _logicalVelocityFactor;
        }

        RestoreAngularVelocityLimit();
        _velocityIsPhysical = false;
        _scopeDepth = 0;
        _worldRatio = 1f;
        _playerRatio = 1f;
        _logicalVelocityFactor = 1f;

        if (SandevistanPlugin.DebugLogging && _body != null)
        {
            Vector3 after = _body.velocity;
            SandevistanPlugin.LogDebug(
                "Restore velocity " + before.ToString("0.00") + " -> " + after.ToString("0.00") +
                " phys=" + (wasPhysical ? "1" : "0") + " factor=" + factor.ToString("0.00000"));
        }
    }

    internal static bool BeginDisplayRead()
    {
        if (!SandevistanPlugin.IsActive || _body == null || _body.isKinematic ||
            _scopeDepth > 0 || !_velocityIsPhysical)
        {
            return false;
        }

        _body.velocity *= _logicalVelocityFactor;
        _velocityIsPhysical = false;
        return true;
    }

    internal static void EndDisplayRead(bool converted)
    {
        if (!converted || !SandevistanPlugin.IsActive || _body == null || _body.isKinematic)
        {
            return;
        }

        _body.velocity /= _logicalVelocityFactor;
        _velocityIsPhysical = true;
    }

    internal static bool EnterPlayerCode(object instance)
    {
        if (!SandevistanPlugin.IsActive || _body == null || _body.isKinematic)
        {
            return false;
        }

        if (!IsPlayerExecutionInstance(instance))
        {
            return false;
        }

        if (_scopeDepth++ == 0 && _velocityIsPhysical)
        {
            _body.velocity *= _logicalVelocityFactor;
            _body.angularVelocity *= _logicalVelocityFactor;
            _velocityIsPhysical = false;
        }

        return true;
    }

    internal static void ExitPlayerCode(bool entered, MethodBase originalMethod)
    {
        if (!entered || _scopeDepth <= 0)
        {
            return;
        }

        if (_scopeDepth == 1 && originalMethod != null && originalMethod.Name == "FixedUpdate" &&
            originalMethod.DeclaringType != null &&
            (originalMethod.DeclaringType.Name == "NewMovement" ||
                originalMethod.DeclaringType.Name == "PlatformerMovement"))
        {
            GuardRunawayVelocity();
            ApplyGravityCompensation();
        }

        _scopeDepth--;
        if (_scopeDepth == 0 && SandevistanPlugin.IsActive && _body != null &&
            !_body.isKinematic && !_velocityIsPhysical)
        {
            _body.velocity /= _logicalVelocityFactor;
            _body.angularVelocity /= _logicalVelocityFactor;
            _velocityIsPhysical = true;
        }
    }

    internal static void ApplyAddForce(Rigidbody body, Vector3 force, ForceMode mode)
    {
        ScaleForceInput(body, ref force, mode);
        body.AddForce(force, mode);
    }

    internal static void ApplyAddForceAtPosition(Rigidbody body, Vector3 force, Vector3 position, ForceMode mode)
    {
        ScaleForceInput(body, ref force, mode);
        body.AddForceAtPosition(force, position, mode);
    }

    internal static void ApplyAddRelativeForce(Rigidbody body, Vector3 force, ForceMode mode)
    {
        ScaleForceInput(body, ref force, mode);
        body.AddRelativeForce(force, mode);
    }

    internal static void ApplyAddTorque(Rigidbody body, Vector3 torque, ForceMode mode)
    {
        ScaleForceInput(body, ref torque, mode);
        body.AddTorque(torque, mode);
    }

    internal static void ApplyAddRelativeTorque(Rigidbody body, Vector3 torque, ForceMode mode)
    {
        ScaleForceInput(body, ref torque, mode);
        body.AddRelativeTorque(torque, mode);
    }

    // Short overloads: Unity treats them as ForceMode.Force. NewMovement.Jump and
    // NewMovement.Move use these, so they must be scaled exactly like the explicit
    // ForceMode.Force variants.
    internal static void ApplyAddForce(Rigidbody body, Vector3 force)
    {
        ScaleForceInput(body, ref force, ForceMode.Force);
        body.AddForce(force, ForceMode.Force);
    }

    internal static void ApplyAddForceAtPosition(Rigidbody body, Vector3 force, Vector3 position)
    {
        ScaleForceInput(body, ref force, ForceMode.Force);
        body.AddForceAtPosition(force, position, ForceMode.Force);
    }

    internal static void ApplyAddRelativeForce(Rigidbody body, Vector3 force)
    {
        ScaleForceInput(body, ref force, ForceMode.Force);
        body.AddRelativeForce(force, ForceMode.Force);
    }

    internal static void ApplyAddTorque(Rigidbody body, Vector3 torque)
    {
        ScaleForceInput(body, ref torque, ForceMode.Force);
        body.AddTorque(torque, ForceMode.Force);
    }

    internal static void ApplyAddRelativeTorque(Rigidbody body, Vector3 torque)
    {
        ScaleForceInput(body, ref torque, ForceMode.Force);
        body.AddRelativeTorque(torque, ForceMode.Force);
    }

    private static void ScaleForceInput(Rigidbody body, ref Vector3 force, ForceMode mode)
    {
        if (!SandevistanPlugin.IsActive || _scopeDepth <= 0 || body == null || body != _body)
        {
            return;
        }

        // Force and Acceleration are integrated over the physics step, so they need
        // the squared time-ratio conversion. Impulse and VelocityChange are instant.
        float factor = _logicalVelocityFactor;
        force = mode == ForceMode.Force || mode == ForceMode.Acceleration
            ? force / (factor * factor)
            : force / factor;
    }

    private static void ApplyAngularVelocityLimit()
    {
        if (_body == null)
        {
            return;
        }

        if (!_maxAngularVelocityCaptured)
        {
            _originalMaxAngularVelocity = _body.maxAngularVelocity;
            _maxAngularVelocityCaptured = true;
        }

        _appliedMaxAngularVelocity = Mathf.Min(
            _originalMaxAngularVelocity / _logicalVelocityFactor,
            10000f);
        _body.maxAngularVelocity = _appliedMaxAngularVelocity;
    }

    private static void RestoreAngularVelocityLimit()
    {
        if (_maxAngularVelocityCaptured && _body != null &&
            Mathf.Approximately(_body.maxAngularVelocity, _appliedMaxAngularVelocity))
        {
            _body.maxAngularVelocity = _originalMaxAngularVelocity;
        }

        _maxAngularVelocityCaptured = false;
    }

    private static void GuardRunawayVelocity()
    {
        if (_body == null || _body.isKinematic)
        {
            return;
        }

        Vector3 velocity = _body.velocity;
        bool changed = false;

        // The game can lose its ground state while the physical clock and other
        // movement mods interfere; without this the gravity compensation keeps
        // accelerating a player that is standing on solid ground.
        if (SandevistanGroundState.IsGrounded && velocity.y < -1f)
        {
            velocity.y = 0f;
            changed = true;
        }
        else if (velocity.y < -MaxLogicalFallSpeed)
        {
            velocity.y = -MaxLogicalFallSpeed;
            changed = true;
        }

        if (changed)
        {
            _body.velocity = velocity;
        }
    }

    private static void ApplyGravityCompensation()
    {
        if (_body == null || _body.isKinematic || !_body.useGravity || SandevistanGroundState.IsGrounded)
        {
            return;
        }

        SandevistanGroundState.RegisterGravityAdd();

        // Unity's built-in gravity runs on the world step. Add only the missing
        // acceleration to the player's native simulation so contact resolution
        // sees the corrected gravity before collisions are solved.
        float inverseFactor = 1f / _logicalVelocityFactor;
        float additionalGravityScale = inverseFactor * inverseFactor - 1f;
        if (Mathf.Abs(additionalGravityScale) > 0.0001f)
        {
            _body.AddForce(
                Physics.gravity * additionalGravityScale,
                ForceMode.Acceleration);
        }
    }

    /// <summary>Vertical velocity in logical (player-clock) units, even outside a patch scope.</summary>
    internal static float LogicalVerticalVelocity => _body == null
        ? 0f
        : _body.velocity.y * (_velocityIsPhysical ? _logicalVelocityFactor : 1f);

    internal static string DescribeState()
    {
        if (_body == null)
        {
            return "body=none";
        }

        Vector3 velocity = _body.velocity;
        return "f=" + _logicalVelocityFactor.ToString("0.00000") +
            " phys=" + (_velocityIsPhysical ? "1" : "0") +
            " depth=" + _scopeDepth +
            " vel=" + velocity.x.ToString("0.00") + "," + velocity.y.ToString("0.00") + "," + velocity.z.ToString("0.00");
    }

    private static void SetRatios(float worldRatio, float playerRatio)
    {
        _worldRatio = Mathf.Clamp(worldRatio, 0.001f, 1f);
        _playerRatio = Mathf.Clamp(playerRatio, 0.001f, 1f);
        _logicalVelocityFactor = Mathf.Clamp(_worldRatio / _playerRatio, 0.001f, 1000f);
    }

    private static bool IsPlayerExecutionInstance(object instance)
    {
        if (instance == null)
        {
            return false;
        }

        if (instance is Component component)
        {
            return IsPlayerComponent(component);
        }

        // Coroutine state machines are compiler-generated classes rather than
        // Components. Cache their <>4__this field so MoveNext does zero
        // reflection scanning and cannot falsely match non-player coroutines
        // that merely hold a target reference to the player.
        Type instanceType = instance.GetType();
        if (!CoroutineOwnerFieldCache.TryGetValue(instanceType, out FieldInfo ownerField))
        {
            ownerField = null;
            for (Type currentType = instanceType; currentType != null; currentType = currentType.BaseType)
            {
                FieldInfo candidate = currentType.GetField(
                    "<>4__this",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (candidate != null && typeof(Component).IsAssignableFrom(candidate.FieldType))
                {
                    ownerField = candidate;
                    break;
                }
            }
            CoroutineOwnerFieldCache[instanceType] = ownerField;
        }

        if (ownerField == null)
        {
            return false;
        }

        try
        {
            return ownerField.GetValue(instance) is Component owner && IsPlayerComponent(owner);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool IsPlayerComponent(Component component)
    {
        return _playerRoot != null && component != null &&
            (component.transform == _playerRoot || component.transform.IsChildOf(_playerRoot));
    }

    private static Rigidbody FindPlayerBody(Component movement)
    {
        Type movementType = movement.GetType();
        FieldInfo bodyField = AccessTools.Field(movementType, "rb");
        if (bodyField != null && typeof(Rigidbody).IsAssignableFrom(bodyField.FieldType) &&
            bodyField.GetValue(movement) is Rigidbody fieldBody)
        {
            return fieldBody;
        }

        PropertyInfo bodyProperty = AccessTools.Property(movementType, "rb");
        if (bodyProperty != null && typeof(Rigidbody).IsAssignableFrom(bodyProperty.PropertyType) &&
            bodyProperty.GetIndexParameters().Length == 0 &&
            bodyProperty.GetValue(movement, null) is Rigidbody propertyBody)
        {
            return propertyBody;
        }

        return movement.GetComponent<Rigidbody>() ?? movement.GetComponentInChildren<Rigidbody>(true);
    }
}
