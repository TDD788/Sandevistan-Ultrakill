using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Non-destructive overrides for the player's own jump, wall-jump and gravity values.
/// Values are multipliers over ULTRAKILL's originals (1 = vanilla), applied only for the
/// duration of the patched call and restored in a finalizer, including when the original throws.
/// </summary>
public static class NewMovementPatch
{
    /// <summary>Multiplier applied to NewMovement.jumpPower during NewMovement.Jump.</summary>
    public static float JumpPowerScale = 1f;

    /// <summary>Multiplier applied to NewMovement.wallJumpPower during NewMovement.WallJump.</summary>
    public static float WallJumpPowerScale = 1f;

    /// <summary>Multiplier applied to the player's CustomGravity._gravity vector.</summary>
    public static float GravityScale = 1f;

    private static readonly FieldInfo GravityField = AccessTools.Field(typeof(CustomGravity), "_gravity");
    private static readonly AccessTools.FieldRef<CustomGravity, Vector3> GravityRef =
        GravityField != null && GravityField.FieldType == typeof(Vector3)
            ? AccessTools.FieldRefAccess<CustomGravity, Vector3>(GravityField)
            : null;

    /// <summary>Updates the three multipliers. Values are clamped to a safe finite range.</summary>
    public static void Configure(float jumpPowerScale, float wallJumpPowerScale, float gravityScale)
    {
        JumpPowerScale = SanitizeScale(jumpPowerScale);
        WallJumpPowerScale = SanitizeScale(wallJumpPowerScale);
        GravityScale = SanitizeScale(gravityScale);
    }

    /// <summary>
    /// Registers the three patches explicitly. Returns the number of hooks installed.
    /// Missing game members are skipped instead of throwing.
    /// </summary>
    public static int Install(Harmony harmony)
    {
        if (harmony == null)
        {
            return 0;
        }

        int installed = 0;

        MethodInfo jump = AccessTools.Method(typeof(NewMovement), "Jump");
        if (jump != null)
        {
            harmony.Patch(
                jump,
                prefix: new HarmonyMethod(typeof(JumpPatch), nameof(JumpPatch.Prefix)),
                finalizer: new HarmonyMethod(typeof(JumpPatch), nameof(JumpPatch.Finalizer)));
            installed++;
        }

        MethodInfo wallJump = AccessTools.Method(typeof(NewMovement), "WallJump");
        if (wallJump != null)
        {
            harmony.Patch(
                wallJump,
                prefix: new HarmonyMethod(typeof(WallJumpPatch), nameof(WallJumpPatch.Prefix)),
                finalizer: new HarmonyMethod(typeof(WallJumpPatch), nameof(WallJumpPatch.Finalizer)));
            installed++;
        }

        if (GravityField != null)
        {
            MethodInfo fixedUpdate = AccessTools.Method(typeof(CustomGravity), "FixedUpdate");
            if (fixedUpdate != null)
            {
                harmony.Patch(
                    fixedUpdate,
                    prefix: new HarmonyMethod(typeof(GravityPatch), nameof(GravityPatch.Prefix)),
                    finalizer: new HarmonyMethod(typeof(GravityPatch), nameof(GravityPatch.Finalizer)));
                installed++;
            }
        }

        return installed;
    }

    public static class JumpPatch
    {
        [HarmonyPrefix]
        public static void Prefix(NewMovement __instance, out float __state)
        {
            SandevistanGroundState.NotifyJump();
            if (SandevistanPlugin.DebugLogging)
            {
                SandevistanPlugin.LogDebug(
                    "Jump executed: " + SandevistanGroundState.DescribeJumpState() +
                    " jumpPower=" + __instance.jumpPower.ToString("0.000") +
                    " scale=" + JumpPowerScale.ToString("0.000") +
                    " ts=" + Time.timeScale.ToString("0.00000") +
                    " | " + SandevistanPlayerVelocityScaler.DescribeState());
            }
            __state = __instance.jumpPower;
            if (JumpPowerScale > 0f && !Mathf.Approximately(JumpPowerScale, 1f))
            {
                __instance.jumpPower = __state * JumpPowerScale;
            }
        }

        [HarmonyFinalizer]
        public static Exception Finalizer(NewMovement __instance, float __state, Exception __exception)
        {
            __instance.jumpPower = __state;
            return __exception;
        }
    }

    public static class WallJumpPatch
    {
        [HarmonyPrefix]
        public static void Prefix(NewMovement __instance, out float __state)
        {
            __state = __instance.wallJumpPower;
            if (WallJumpPowerScale > 0f && !Mathf.Approximately(WallJumpPowerScale, 1f))
            {
                __instance.wallJumpPower = __state * WallJumpPowerScale;
            }
        }

        [HarmonyFinalizer]
        public static Exception Finalizer(NewMovement __instance, float __state, Exception __exception)
        {
            __instance.wallJumpPower = __state;
            return __exception;
        }
    }

    public static class GravityPatch
    {
        public struct State
        {
            public Vector3 Original;
            public bool Modified;
        }

        [HarmonyPrefix]
        public static void Prefix(CustomGravity __instance, out State __state)
        {
            __state = default;
            if (GravityScale <= 0f || Mathf.Approximately(GravityScale, 1f))
            {
                return;
            }

            // Only the player's own gravity component is affected; enemies and props keep vanilla gravity.
            if (__instance == null || __instance.GetComponent<NewMovement>() == null)
            {
                return;
            }

            if (GravityRef != null)
            {
                ref Vector3 gravity = ref GravityRef(__instance);
                __state = new State { Original = gravity, Modified = true };
                gravity = __state.Original * GravityScale;
            }
            else
            {
                Vector3 original = (Vector3)GravityField.GetValue(__instance);
                __state = new State { Original = original, Modified = true };
                GravityField.SetValue(__instance, original * GravityScale);
            }
        }

        [HarmonyFinalizer]
        public static Exception Finalizer(CustomGravity __instance, State __state, Exception __exception)
        {
            if (__state.Modified && __instance != null)
            {
                if (GravityRef != null)
                {
                    GravityRef(__instance) = __state.Original;
                }
                else
                {
                    GravityField.SetValue(__instance, __state.Original);
                }
            }
            return __exception;
        }
    }

    private static float SanitizeScale(float value)
    {
        return float.IsNaN(value) || float.IsInfinity(value) || value <= 0f ? 1f : value;
    }
}
