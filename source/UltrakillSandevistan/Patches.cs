using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace UltrakillSandevistan;

internal static class Patches
{
    internal static int RewrittenTimeCalls;
    internal static int RewrittenForceCalls;
    internal static int PreservedHookArmAntiHpReads;

    public static void BeforeTimestopperStopTime()
    {
        SandevistanPlugin.DeactivateBeforeExternalTimestopper();
    }

    public static bool AllowSourceBhopUpdate()
    {
        // Bhop's Update only handles its F1 toggle in version 0.0.2. Do not let
        // that toggle re-enable its velocity hooks during Sandevistan.
        return !SandevistanPlugin.IsActive;
    }

    public static void OverrideTimestopperDeltaTime(ref float __result)
    {
        if (SandevistanPlugin.IsActive)
        {
            __result = SandevistanPlugin.PlayerDeltaTime;
        }
    }

    public static void OverrideTimestopperFixedDeltaTime(ref float __result)
    {
        if (SandevistanPlugin.IsActive)
        {
            __result = SandevistanPlugin.PlayerFixedDeltaTime;
        }
    }

    public static void OverrideTimestopperTimeScale(ref float __result)
    {
        if (SandevistanPlugin.IsActive)
        {
            __result = SandevistanPlugin.PlayerTimeScale;
        }
    }

    public static void EnterPlayerVelocityScope(object __instance, out bool __state)
    {
        __state = SandevistanPlayerVelocityScaler.EnterPlayerCode(__instance);
    }

    public static Exception ExitPlayerVelocityScope(
        Exception __exception,
        bool __state,
        MethodBase __originalMethod)
    {
        SandevistanPlayerVelocityScaler.ExitPlayerCode(__state, __originalMethod);
        return __exception;
    }

    public static IEnumerable<CodeInstruction> ReplacePlayerRigidbodyCalls(
        IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo addForce = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForce), new[] { typeof(Vector3), typeof(ForceMode) });
        MethodInfo addForceAtPosition = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForceAtPosition), new[] { typeof(Vector3), typeof(Vector3), typeof(ForceMode) });
        MethodInfo addRelativeForce = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddRelativeForce), new[] { typeof(Vector3), typeof(ForceMode) });
        MethodInfo addTorque = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddTorque), new[] { typeof(Vector3), typeof(ForceMode) });
        MethodInfo addRelativeTorque = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddRelativeTorque), new[] { typeof(Vector3), typeof(ForceMode) });

        // Unity defaults every AddForce overload to ForceMode.Force. NewMovement.Jump
        // and Move use those short overloads, so without rewriting them the impulse
        // is integrated on the slowed world clock and the player reads it multiplied
        // by the time factor: the effective force loses a factor of timeScale^2.
        // At EnemyWorldRatio=0.01 that is ~0.0001x, which made the jump invisible.
        MethodInfo addForceDefault = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForce), new[] { typeof(Vector3) });
        MethodInfo addForceAtPositionDefault = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForceAtPosition), new[] { typeof(Vector3), typeof(Vector3) });
        MethodInfo addRelativeForceDefault = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddRelativeForce), new[] { typeof(Vector3) });
        MethodInfo addTorqueDefault = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddTorque), new[] { typeof(Vector3) });
        MethodInfo addRelativeTorqueDefault = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddRelativeTorque), new[] { typeof(Vector3) });

        // Explicit parameter lists: these wrappers now have two arities, and
        // AccessTools.Method(type, name) without types throws on overloads.
        MethodInfo applyAddForce = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddForce), new[] { typeof(Rigidbody), typeof(Vector3), typeof(ForceMode) });
        MethodInfo applyAddForceAtPosition = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddForceAtPosition), new[] { typeof(Rigidbody), typeof(Vector3), typeof(Vector3), typeof(ForceMode) });
        MethodInfo applyAddRelativeForce = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddRelativeForce), new[] { typeof(Rigidbody), typeof(Vector3), typeof(ForceMode) });
        MethodInfo applyAddTorque = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddTorque), new[] { typeof(Rigidbody), typeof(Vector3), typeof(ForceMode) });
        MethodInfo applyAddRelativeTorque = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddRelativeTorque), new[] { typeof(Rigidbody), typeof(Vector3), typeof(ForceMode) });

        MethodInfo applyAddForceDefault = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddForce), new[] { typeof(Rigidbody), typeof(Vector3) });
        MethodInfo applyAddForceAtPositionDefault = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddForceAtPosition), new[] { typeof(Rigidbody), typeof(Vector3), typeof(Vector3) });
        MethodInfo applyAddRelativeForceDefault = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddRelativeForce), new[] { typeof(Rigidbody), typeof(Vector3) });
        MethodInfo applyAddTorqueDefault = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddTorque), new[] { typeof(Rigidbody), typeof(Vector3) });
        MethodInfo applyAddRelativeTorqueDefault = AccessTools.Method(typeof(SandevistanPlayerVelocityScaler), nameof(SandevistanPlayerVelocityScaler.ApplyAddRelativeTorque), new[] { typeof(Rigidbody), typeof(Vector3) });

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
            {
                if (Equals(instruction.operand, addForce) && applyAddForce != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddForce;
                    RewrittenForceCalls++;
                }
                else if (Equals(instruction.operand, addForceAtPosition) && applyAddForceAtPosition != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddForceAtPosition;
                }
                else if (Equals(instruction.operand, addRelativeForce) && applyAddRelativeForce != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddRelativeForce;
                }
                else if (Equals(instruction.operand, addTorque) && applyAddTorque != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddTorque;
                }
                else if (Equals(instruction.operand, addRelativeTorque) && applyAddRelativeTorque != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddRelativeTorque;
                }
                else if (Equals(instruction.operand, addForceDefault) && applyAddForceDefault != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddForceDefault;
                    RewrittenForceCalls++;
                }
                else if (Equals(instruction.operand, addForceAtPositionDefault) && applyAddForceAtPositionDefault != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddForceAtPositionDefault;
                }
                else if (Equals(instruction.operand, addRelativeForceDefault) && applyAddRelativeForceDefault != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddRelativeForceDefault;
                }
                else if (Equals(instruction.operand, addTorqueDefault) && applyAddTorqueDefault != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddTorqueDefault;
                }
                else if (Equals(instruction.operand, addRelativeTorqueDefault) && applyAddRelativeTorqueDefault != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = applyAddRelativeTorqueDefault;
                }
            }

            yield return instruction;
        }
    }

    public static IEnumerable<CodeInstruction> ReplacePlayerTimeReads(
        IEnumerable<CodeInstruction> instructions)
    {
        return ReplacePlayerTimeReadsCore(instructions, armamentClock: false);
    }

    private static IEnumerable<CodeInstruction> ReplacePlayerTimeReadsCore(
        IEnumerable<CodeInstruction> instructions, bool armamentClock)
    {
        MethodInfo deltaTimeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime));
        MethodInfo fixedDeltaTimeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedDeltaTime));
        MethodInfo timeScaleGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.timeScale));
        MethodInfo externalDeltaTimeGetter = CachedExternalDeltaTimeGetter;
        MethodInfo externalFixedDeltaTimeGetter = CachedExternalFixedDeltaTimeGetter;
        MethodInfo externalTimeScaleGetter = CachedExternalTimeScaleGetter;
        MethodInfo playerDeltaTimeGetter = AccessTools.PropertyGetter(
            typeof(SandevistanPlugin), armamentClock
                ? nameof(SandevistanPlugin.PlayerWeaponDeltaTime)
                : nameof(SandevistanPlugin.PlayerDeltaTime));
        MethodInfo playerFixedDeltaTimeGetter = AccessTools.PropertyGetter(
            typeof(SandevistanPlugin), armamentClock
                ? nameof(SandevistanPlugin.PlayerWeaponFixedDeltaTime)
                : nameof(SandevistanPlugin.PlayerFixedDeltaTime));
        MethodInfo playerTimeScaleGetter = AccessTools.PropertyGetter(
            typeof(SandevistanPlugin), armamentClock
                ? nameof(SandevistanPlugin.PlayerWeaponTimeScale)
                : nameof(SandevistanPlugin.PlayerTimeScale));
        ConstructorInfo waitForSecondsConstructor = AccessTools.Constructor(
            typeof(WaitForSeconds), new[] { typeof(float) });
        ConstructorInfo playerWaitForSecondsConstructor = AccessTools.Constructor(
            armamentClock ? typeof(PlayerWeaponWaitForSeconds) : typeof(PlayerWaitForSeconds),
            new[] { typeof(float) });


        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
            {
                if ((Equals(instruction.operand, deltaTimeGetter) ||
                    Equals(instruction.operand, externalDeltaTimeGetter)) && playerDeltaTimeGetter != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerDeltaTimeGetter;
                    RewrittenTimeCalls++;
                }
                else if ((Equals(instruction.operand, fixedDeltaTimeGetter) ||
                    Equals(instruction.operand, externalFixedDeltaTimeGetter)) && playerFixedDeltaTimeGetter != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerFixedDeltaTimeGetter;
                    RewrittenTimeCalls++;
                }
                else if ((Equals(instruction.operand, timeScaleGetter) ||
                    Equals(instruction.operand, externalTimeScaleGetter)) && playerTimeScaleGetter != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerTimeScaleGetter;
                    RewrittenTimeCalls++;
                }

            }
            else if (instruction.opcode == OpCodes.Newobj &&
                Equals(instruction.operand, waitForSecondsConstructor) &&
                playerWaitForSecondsConstructor != null)
            {
                instruction.operand = playerWaitForSecondsConstructor;
                RewrittenTimeCalls++;
            }

            yield return instruction;
        }
    }

    public static float PlatformerDeltaTime =>
        SandevistanPlayerVelocityScaler.HasPlayerCodeScope ? SandevistanPlugin.PlayerDeltaTime : Time.deltaTime;
    public static float PlatformerFixedDeltaTime =>
        SandevistanPlayerVelocityScaler.HasPlayerCodeScope ? SandevistanPlugin.PlayerFixedDeltaTime : Time.fixedDeltaTime;
    public static float PlatformerTimeScale =>
        SandevistanPlayerVelocityScaler.HasPlayerCodeScope ? SandevistanPlugin.PlayerTimeScale : Time.timeScale;
    public static float PlatformerAbsoluteTime =>
        SandevistanPlayerVelocityScaler.HasPlayerCodeScope ? PlayerAbsoluteTime : Time.time;
    public static float PlatformerAbsoluteFixedTime =>
        SandevistanPlayerVelocityScaler.HasPlayerCodeScope ? PlayerAbsoluteFixedTime : Time.fixedTime;

    /// <summary>Delta time for blood healing: real-time while Sandevistan is active, world time otherwise.</summary>
    public static float BloodDeltaTime => SandevistanPlugin.IsActive ? Time.unscaledDeltaTime : Time.deltaTime;

    public static void CapturePunchStaminaBeforeUpdate(WeaponCharges __instance, out float __state)
    {
        __state = __instance != null ? __instance.punchStamina : 0f;
    }

    public static void ApplyPlayerPunchStaminaClock(WeaponCharges __instance, float __state)
    {
        if (__instance == null || !SandevistanPlugin.IsActive)
        {
            return;
        }
        // Weapon charges keep the armament clock; only punch stamina regen
        // follows the player clock so the punch arm matches player speed.
        if (__instance.punchStamina >= 2f)
        {
            return;
        }
        __instance.punchStamina = Mathf.MoveTowards(
            __state, 2f, SandevistanPlugin.PlayerDeltaTime * 1.25f);
    }

    public static float PlatformerTimeSinceElapsed(TimeSince timeSince)
    {
        return SandevistanPlayerVelocityScaler.HasPlayerCodeScope
            ? PlayerTimeSinceElapsed(timeSince)
            : (float)timeSince;
    }

    public static TimeSince PlatformerTimeSinceFromSeconds(float seconds)
    {
        return SandevistanPlayerVelocityScaler.HasPlayerCodeScope
            ? PlayerTimeSinceFromSeconds(seconds)
            : (TimeSince)seconds;
    }

    public static IEnumerable<CodeInstruction> ReplacePlatformerTimeReads(
        IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo deltaTime = AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime));
        MethodInfo fixedDeltaTime = AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedDeltaTime));
        MethodInfo timeScale = AccessTools.PropertyGetter(typeof(Time), nameof(Time.timeScale));
        MethodInfo absoluteTime = AccessTools.PropertyGetter(typeof(Time), nameof(Time.time));
        MethodInfo absoluteFixedTime = AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedTime));
        MethodInfo platformerDelta = AccessTools.PropertyGetter(typeof(Patches), nameof(PlatformerDeltaTime));
        MethodInfo platformerFixedDelta = AccessTools.PropertyGetter(typeof(Patches), nameof(PlatformerFixedDeltaTime));
        MethodInfo platformerScale = AccessTools.PropertyGetter(typeof(Patches), nameof(PlatformerTimeScale));
        MethodInfo platformerTime = AccessTools.PropertyGetter(typeof(Patches), nameof(PlatformerAbsoluteTime));
        MethodInfo platformerFixedTime = AccessTools.PropertyGetter(typeof(Patches), nameof(PlatformerAbsoluteFixedTime));
        MethodInfo timeSinceElapsed = AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(TimeSince) });
        MethodInfo timeSinceFromSeconds = AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(float) });
        MethodInfo platformerElapsed = AccessTools.Method(typeof(Patches), nameof(PlatformerTimeSinceElapsed));
        MethodInfo platformerFromSeconds = AccessTools.Method(typeof(Patches), nameof(PlatformerTimeSinceFromSeconds));
        MethodInfo invoke = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.Invoke), new[] { typeof(string), typeof(float) });
        MethodInfo playerInvoke = AccessTools.Method(typeof(Patches), nameof(InvokePlayer));
        MethodInfo cancelInvoke = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), new[] { typeof(string) });
        MethodInfo cancelAll = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), Type.EmptyTypes);
        MethodInfo playerCancel = AccessTools.Method(typeof(Patches), nameof(CancelPlayerArmamentInvoke));
        MethodInfo playerCancelAll = AccessTools.Method(typeof(Patches), nameof(CancelAllPlayerArmamentInvokes));
        ConstructorInfo waitForSeconds = AccessTools.Constructor(typeof(WaitForSeconds), new[] { typeof(float) });
        ConstructorInfo playerWait = AccessTools.Constructor(typeof(PlayerWaitForSeconds), new[] { typeof(float) });

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
            {
                if (Equals(instruction.operand, deltaTime))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = platformerDelta;
                    RewrittenTimeCalls++;
                }
                else if (Equals(instruction.operand, fixedDeltaTime))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = platformerFixedDelta;
                    RewrittenTimeCalls++;
                }
                else if (Equals(instruction.operand, timeScale))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = platformerScale;
                    RewrittenTimeCalls++;
                }
                else if (Equals(instruction.operand, absoluteTime))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = platformerTime;
                    RewrittenTimeCalls++;
                }
                else if (Equals(instruction.operand, absoluteFixedTime))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = platformerFixedTime;
                    RewrittenTimeCalls++;
                }
                else if (Equals(instruction.operand, timeSinceElapsed))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = platformerElapsed;
                    RewrittenTimeCalls++;
                }
                else if (Equals(instruction.operand, timeSinceFromSeconds))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = platformerFromSeconds;
                    RewrittenTimeCalls++;
                }
                else if (Equals(instruction.operand, invoke))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerInvoke;
                }
                else if (Equals(instruction.operand, cancelInvoke) && playerCancel != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerCancel;
                }
                else if (Equals(instruction.operand, cancelAll) && playerCancelAll != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerCancelAll;
                }
            }
            else if (instruction.opcode == OpCodes.Newobj && Equals(instruction.operand, waitForSeconds))
            {
                instruction.operand = playerWait;
                RewrittenTimeCalls++;
            }
            yield return instruction;
        }
    }

    // Jump, WallJump and Launch release jumpCooldown/jumping through Invoke, which
    // runs on the slowed world clock unless it is redirected to the player clock.
    public static IEnumerable<CodeInstruction> ReplaceMovementInvokes(
        IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo invoke = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.Invoke), new[] { typeof(string), typeof(float) });
        MethodInfo cancel = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), new[] { typeof(string) });
        MethodInfo playerInvoke = AccessTools.Method(typeof(Patches), nameof(InvokePlayer));
        MethodInfo playerCancel = AccessTools.Method(typeof(Patches), nameof(CancelPlayerArmamentInvoke));
        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
            {
                if (Equals(instruction.operand, invoke))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerInvoke;
                }
                else if (Equals(instruction.operand, cancel))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerCancel;
                }
            }
            yield return instruction;
        }
    }

    public static IEnumerable<CodeInstruction> ReplaceBloodTimeReads(
        IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo deltaTimeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime));
        MethodInfo bloodDelta = AccessTools.PropertyGetter(typeof(Patches), nameof(Patches.BloodDeltaTime));
        MethodInfo invoke = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.Invoke), new[] { typeof(string), typeof(float) });
        MethodInfo playerInvoke = AccessTools.Method(typeof(Patches), nameof(Patches.InvokePlayer));
        MethodInfo cancelInvoke = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), new[] { typeof(string) });
        MethodInfo playerCancel = AccessTools.Method(typeof(Patches), nameof(Patches.CancelPlayerArmamentInvoke));
        ConstructorInfo waitForSeconds = AccessTools.Constructor(typeof(WaitForSeconds), new[] { typeof(float) });
        ConstructorInfo playerWait = AccessTools.Constructor(typeof(PlayerWaitForSeconds), new[] { typeof(float) });

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
            {
                if (Equals(instruction.operand, deltaTimeGetter) && bloodDelta != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = bloodDelta;
                }
                else if (Equals(instruction.operand, invoke) && playerInvoke != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerInvoke;
                }
                else if (Equals(instruction.operand, cancelInvoke) && playerCancel != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = playerCancel;
                }
            }
            else if (instruction.opcode == OpCodes.Newobj && Equals(instruction.operand, waitForSeconds) && playerWait != null)
            {
                instruction.operand = playerWait;
            }
            yield return instruction;
        }
    }

    private sealed class PendingPlayerInvoke
    {
        internal MonoBehaviour Behaviour;
        internal MonoBehaviour Runner;
        internal Coroutine Routine;
        internal string MethodName;
        internal float Time;
        internal bool ArmamentClock;
    }

    private static readonly List<PendingPlayerInvoke> PendingPlayerInvokes =
        new List<PendingPlayerInvoke>();

    // MonoBehaviour.Invoke always runs on Unity's scaled clock, so weapon
    // charge-ups, hammer impacts and cooldown callbacks took ~100x longer while
    // Sandevistan was active. Route them through a player-clock wait instead.
    public static void InvokePlayer(MonoBehaviour behaviour, string methodName, float time)
    {
        InvokePlayerCore(behaviour, methodName, time, armamentClock: false);
    }

    public static void InvokePlayerArmament(MonoBehaviour behaviour, string methodName, float time)
    {
        InvokePlayerCore(behaviour, methodName, time, armamentClock: true);
    }

    public static float CoinRedirectDelay(float originalDelay)
    {
        float configured = SandevistanPlugin.CoinRedirectDelaySeconds;
        if (SandevistanPlugin.IsActive && configured > 0f)
        {
            return configured;
        }
        return originalDelay;
    }

    public static void CancelPlayerArmamentInvoke(MonoBehaviour behaviour, string methodName)
    {
        if (behaviour == null)
        {
            return;
        }
        behaviour.CancelInvoke(methodName);
        CancelPendingPlayerInvokes(behaviour, methodName);
    }

    public static void CancelAllPlayerArmamentInvokes(MonoBehaviour behaviour)
    {
        if (behaviour == null)
        {
            return;
        }
        behaviour.CancelInvoke();
        CancelPendingPlayerInvokes(behaviour, null);
    }

    public static void CancelAllPendingPlayerInvokes()
    {
        foreach (PendingPlayerInvoke pending in PendingPlayerInvokes)
        {
            if (pending.Runner != null && pending.Routine != null)
            {
                pending.Runner.StopCoroutine(pending.Routine);
            }
        }
        PendingPlayerInvokes.Clear();
    }

    private static void CancelPendingPlayerInvokes(MonoBehaviour behaviour, string methodName)
    {
        for (int i = PendingPlayerInvokes.Count - 1; i >= 0; i--)
        {
            PendingPlayerInvoke pending = PendingPlayerInvokes[i];
            if (pending.Behaviour != behaviour ||
                (methodName != null && pending.MethodName != methodName))
            {
                continue;
            }
            if (pending.Runner != null && pending.Routine != null)
            {
                pending.Runner.StopCoroutine(pending.Routine);
            }
            PendingPlayerInvokes.RemoveAt(i);
        }
    }

    private static void InvokePlayerCore(
        MonoBehaviour behaviour, string methodName, float time, bool armamentClock)
    {
        if (behaviour == null)
        {
            return;
        }
        if (!SandevistanPlugin.IsActive)
        {
            behaviour.Invoke(methodName, time);
            return;
        }
        MonoBehaviour runner = SandevistanPlugin.CoroutineRunner != null
            ? SandevistanPlugin.CoroutineRunner
            : behaviour;
        PendingPlayerInvoke pending = new PendingPlayerInvoke
        {
            Behaviour = behaviour,
            Runner = runner,
            MethodName = methodName,
            Time = time,
            ArmamentClock = armamentClock
        };
        PendingPlayerInvokes.Add(pending);
        try
        {
            pending.Routine = runner.StartCoroutine(InvokePlayerRoutine(pending));
        }
        catch (Exception)
        {
            PendingPlayerInvokes.Remove(pending);
            throw;
        }
    }

    private static IEnumerator InvokePlayerRoutine(PendingPlayerInvoke pending)
    {
        if (pending.ArmamentClock)
        {
            yield return new PlayerWeaponWaitForSeconds(pending.Time);
        }
        else
        {
            yield return new PlayerWaitForSeconds(pending.Time);
        }
        PendingPlayerInvokes.Remove(pending);
        if (pending.Behaviour == null)
        {
            yield break;
        }
        // Invoke(string) always selects the parameterless overload. ShootSaw()
        // and ShootSaw(bool) made an unqualified reflection lookup ambiguous.
        MethodInfo method = AccessTools.Method(
            pending.Behaviour.GetType(), pending.MethodName, Type.EmptyTypes);
        if (method != null)
        {
            method.Invoke(pending.Behaviour, null);
        }
    }

    public static float PlayerAbsoluteTime => SandevistanPlugin.PlayerTime;
    public static float PlayerAbsoluteFixedTime => SandevistanPlugin.PlayerFixedTime;
    public static float PlayerWeaponAbsoluteTime => SandevistanPlugin.PlayerWeaponTime;
    public static float PlayerWeaponAbsoluteFixedTime => SandevistanPlugin.PlayerWeaponFixedTime;

    public static float PlayerTimeSinceElapsed(TimeSince timeSince)
    {
        return SandevistanPlugin.IsActive
            ? SandevistanPlugin.PlayerTime - timeSince.time
            : (float)timeSince;
    }

    public static TimeSince PlayerTimeSinceFromSeconds(float seconds)
    {
        if (!SandevistanPlugin.IsActive)
        {
            return (TimeSince)seconds;
        }
        return new TimeSince { time = SandevistanPlugin.PlayerTime - seconds };
    }

    public static float PlayerWeaponTimeSinceElapsed(TimeSince timeSince)
    {
        return SandevistanPlugin.IsActive
            ? SandevistanPlugin.PlayerWeaponTime - timeSince.time
            : (float)timeSince;
    }

    public static TimeSince PlayerWeaponTimeSinceFromSeconds(float seconds)
    {
        if (!SandevistanPlugin.IsActive)
        {
            return (TimeSince)seconds;
        }
        return new TimeSince { time = SandevistanPlugin.PlayerWeaponTime - seconds };
    }

    public static IEnumerable<CodeInstruction> ReplacePlayerWeaponTimeReads(
        IEnumerable<CodeInstruction> instructions)
    {
        return ReplacePlayerWeaponTimeReadsCore(instructions, armamentClock: false);
    }

    public static IEnumerable<CodeInstruction> ReplacePlayerArmamentTimeReads(
        IEnumerable<CodeInstruction> instructions)
    {
        return ReplacePlayerWeaponTimeReadsCore(instructions, armamentClock: true);
    }

    private static IEnumerable<CodeInstruction> ReplacePlayerWeaponTimeReadsCore(
        IEnumerable<CodeInstruction> instructions, bool armamentClock)
    {
        MethodInfo invoke = AccessTools.Method(
            typeof(MonoBehaviour), nameof(MonoBehaviour.Invoke), new[] { typeof(string), typeof(float) });
        MethodInfo playerInvoke = AccessTools.Method(typeof(Patches), armamentClock
            ? nameof(Patches.InvokePlayerArmament)
            : nameof(Patches.InvokePlayer));
        MethodInfo cancelInvoke = AccessTools.Method(
            typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), new[] { typeof(string) });
        MethodInfo cancelAll = AccessTools.Method(
            typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), Type.EmptyTypes);
        MethodInfo playerCancel = AccessTools.Method(typeof(Patches), nameof(Patches.CancelPlayerArmamentInvoke));
        MethodInfo playerCancelAll = AccessTools.Method(typeof(Patches), nameof(Patches.CancelAllPlayerArmamentInvokes));
        MethodInfo timeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.time));
        MethodInfo fixedTimeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedTime));
        MethodInfo playerTimeGetter = AccessTools.PropertyGetter(typeof(Patches), armamentClock
            ? nameof(Patches.PlayerWeaponAbsoluteTime)
            : nameof(Patches.PlayerAbsoluteTime));
        MethodInfo playerFixedTimeGetter = AccessTools.PropertyGetter(typeof(Patches), armamentClock
            ? nameof(Patches.PlayerWeaponAbsoluteFixedTime)
            : nameof(Patches.PlayerAbsoluteFixedTime));
        MethodInfo timeSinceElapsed = AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(TimeSince) });
        MethodInfo timeSinceFromSeconds = AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(float) });
        MethodInfo playerTimeSinceElapsed = AccessTools.Method(typeof(Patches), armamentClock
            ? nameof(Patches.PlayerWeaponTimeSinceElapsed)
            : nameof(Patches.PlayerTimeSinceElapsed));
        MethodInfo playerTimeSinceFromSeconds = AccessTools.Method(typeof(Patches), armamentClock
            ? nameof(Patches.PlayerWeaponTimeSinceFromSeconds)
            : nameof(Patches.PlayerTimeSinceFromSeconds));

        foreach (CodeInstruction instruction in ReplacePlayerTimeReadsCore(instructions, armamentClock))
        {
            if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                Equals(instruction.operand, invoke) && playerInvoke != null)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = playerInvoke;
                RewrittenTimeCalls++;
            }
            else if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                Equals(instruction.operand, cancelInvoke) && playerCancel != null)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = playerCancel;
                RewrittenTimeCalls++;
            }
            else if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                Equals(instruction.operand, cancelAll) && playerCancelAll != null)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = playerCancelAll;
                RewrittenTimeCalls++;
            }
            else if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                Equals(instruction.operand, timeGetter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = playerTimeGetter;
                RewrittenTimeCalls++;
            }
            else if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                Equals(instruction.operand, fixedTimeGetter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = playerFixedTimeGetter;
                RewrittenTimeCalls++;
            }
            else if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, timeSinceElapsed))
            {
                instruction.operand = playerTimeSinceElapsed;
                RewrittenTimeCalls++;
            }
            else if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, timeSinceFromSeconds))
            {
                instruction.operand = playerTimeSinceFromSeconds;
                RewrittenTimeCalls++;
            }
            yield return instruction;
        }
    }

    public static IEnumerable<CodeInstruction> ReplaceHookArmFixedUpdateTimeReads(
        IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> original = new List<CodeInstruction>(instructions);
        MethodInfo fixedDeltaTimeGetter = AccessTools.PropertyGetter(
            typeof(Time), nameof(Time.fixedDeltaTime));

        // Snapshot anti-HP reads BEFORE ReplacePlayerArmamentTimeReads mutates
        // CodeInstruction instances in place.
        List<(int Index, OpCode Opcode, object Operand)> preserved =
            new List<(int, OpCode, object)>();
        for (int i = 0; i < original.Count; i++)
        {
            if (CallsHookArmFixedDelta(original[i], fixedDeltaTimeGetter) &&
                HookArmDeltaFeedsAntiHp(original, i))
            {
                preserved.Add((i, original[i].opcode, original[i].operand));
            }
        }

        List<CodeInstruction> rewritten = new List<CodeInstruction>(
            ReplacePlayerArmamentTimeReads(original));

        // Restore only the reads feeding NewMovement.ForceAddAntiHP. The
        // other three fixedDeltaTime reads control hook/player movement.
        foreach ((int index, OpCode opcode, object operand) in preserved)
        {
            rewritten[index].opcode = opcode;
            rewritten[index].operand = operand;
            PreservedHookArmAntiHpReads++;
        }
        return rewritten;
    }

    private static bool CallsHookArmFixedDelta(CodeInstruction instruction, MethodInfo fixedDeltaTimeGetter)
    {
        return (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
            Equals(instruction.operand, fixedDeltaTimeGetter);
    }

    private static bool HookArmDeltaFeedsAntiHp(List<CodeInstruction> instructions, int deltaIndex)
    {
        // In the shipped assembly the two anti-HP reads and ForceAddAntiHP are
        // within a small basic-block window. This follows that semantic link
        // instead of relying on IL offsets, which external transpilers can move.
        int end = Math.Min(instructions.Count, deltaIndex + 49);
        for (int i = deltaIndex + 1; i < end; i++)
        {
            CodeInstruction instruction = instructions[i];
            if (instruction.opcode == OpCodes.Ret ||
                instruction.opcode == OpCodes.Br ||
                instruction.opcode == OpCodes.Br_S ||
                instruction.opcode == OpCodes.Throw)
            {
                break;
            }
            if (instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt)
            {
                continue;
            }
            if (instruction.operand is MethodBase called &&
                called.DeclaringType == typeof(NewMovement) &&
                called.Name == "ForceAddAntiHP")
            {
                return true;
            }
        }
        return false;
    }

    public static void RecaptureEnemyBaseMotion(Enemy __instance)
    {
        if (__instance == null)
        {
            return;
        }
        SandevistanEnemyBoost boost = __instance.GetComponent<SandevistanEnemyBoost>();
        if (boost != null)
        {
            boost.RecaptureBaseMotion();
        }
    }

    private static readonly FieldInfo SpawnEffectField = typeof(EnemyIdentifier).GetField(
        "spawnEffect", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    public static void DesignateEnemyOnSpawn(EnemyIdentifier __instance)
    {
        if (__instance == null)
        {
            return;
        }
        // Make the native spawn-in glow/effect play at real time while the world
        // clock is slowed by Sandevistan. useUnscaledTime alone is not enough:
        // it only affects new particles emitted after the flag is set. Setting
        // simulationSpeed to the inverse world ratio makes already-emitted
        // particles advance at the correct unscaled rate from this frame forward.
        if (SandevistanPlugin.IsActive)
        {
            try
            {
                GameObject spawnEffect = SpawnEffectField != null
                    ? SpawnEffectField.GetValue(__instance) as GameObject
                    : null;
                if (spawnEffect != null)
                {
                    float compensatedSpeed = SandevistanPlugin.WorldTimeRatio > 0.0001f
                        ? 1f / SandevistanPlugin.WorldTimeRatio
                        : 1f;
                    foreach (ParticleSystem ps in spawnEffect.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        var main = ps.main;
                        main.useUnscaledTime = true;
                        main.simulationSpeed = compensatedSpeed;
                    }
                }
            }
            catch
            {
                // Best effort: never block enemy designation.
            }
        }
        Enemy spawnedEnemy = __instance.GetComponentInParent<Enemy>();
        SandevistanEnemyBoost.DesignateEnemyOnSpawn(spawnedEnemy);
        // If Sandevistan is already active when this enemy spawns, apply the
        // boost immediately so it moves at the correct speed from the first frame.
        // DesignateEnemyOnSpawn assigns IsSandevistan; ApplyDesignatedBoost reads
        // it and adds SandevistanEnemyBoost only when the roll passed.
        if (SandevistanPlugin.IsActive && SandevistanPlugin.EnemySandevistanEnabled)
        {
            SandevistanEnemyBoost.ApplyDesignatedBoost(spawnedEnemy);
        }
    }

    // A ridden rocket has to travel on the player's clock; any other grenade or
    // rocket stays on the slowed world clock.
    public static void ReassertSandevistanTime()
    {
        SandevistanPlugin.ReassertWorldTimeFromExternalWrite();
    }

    public static float RocketDeltaTime(Grenade grenade)
    {
        return SandevistanPlugin.IsActive && grenade != null && grenade.playerRiding
            ? SandevistanPlugin.PlayerDeltaTime
            : Time.deltaTime;
    }

    public static float RocketFixedDeltaTime(Grenade grenade)
    {
        return SandevistanPlugin.IsActive && grenade != null && grenade.playerRiding
            ? SandevistanPlugin.PlayerFixedDeltaTime
            : Time.fixedDeltaTime;
    }

    public static void RiddenRocketSpeedPrefix(Grenade __instance, out float __state)
    {
        __state = __instance.rocketSpeed;
        if (SandevistanPlugin.IsActive && __instance.playerRiding)
        {
            // Grenade.FixedUpdate rewrites rb.velocity from rocketSpeed every step,
            // so scaling this value scales the rocket without compounding.
            __instance.rocketSpeed *= SandevistanPlugin.PlayerToWorldSpeedFactor;
        }
    }

    public static Exception RiddenRocketSpeedPostfix(Grenade __instance, float __state, Exception __exception)
    {
        if (__instance != null)
        {
            __instance.rocketSpeed = __state;
        }
        return __exception;
    }

    private static readonly FieldInfo InstructionLabelsField =
        typeof(CodeInstruction).GetField("labels", BindingFlags.Instance | BindingFlags.Public);
    private static readonly FieldInfo InstructionBlocksField =
        typeof(CodeInstruction).GetField("blocks", BindingFlags.Instance | BindingFlags.Public);

    internal static void MoveInstructionMetadata(CodeInstruction from, CodeInstruction to)
    {
        if (from == null || to == null)
        {
            return;
        }
        if (InstructionLabelsField?.GetValue(from) is IList fromLabels &&
            InstructionLabelsField.GetValue(to) is IList toLabels &&
            fromLabels.Count > 0)
        {
            foreach (object label in fromLabels)
            {
                toLabels.Add(label);
            }
            fromLabels.Clear();
        }
        if (InstructionBlocksField?.GetValue(from) is IList fromBlocks &&
            InstructionBlocksField.GetValue(to) is IList toBlocks &&
            fromBlocks.Count > 0)
        {
            foreach (object block in fromBlocks)
            {
                toBlocks.Add(block);
            }
            fromBlocks.Clear();
        }
    }

    public static IEnumerable<CodeInstruction> ReplaceRiddenRocketTimeReads(
        IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo deltaTimeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime));
        MethodInfo fixedDeltaTimeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedDeltaTime));
        MethodInfo rocketDelta = AccessTools.Method(typeof(Patches), nameof(Patches.RocketDeltaTime));
        MethodInfo rocketFixedDelta = AccessTools.Method(typeof(Patches), nameof(Patches.RocketFixedDeltaTime));

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, deltaTimeGetter))
            {
                CodeInstruction loadSelf = new CodeInstruction(OpCodes.Ldarg_0);
                MoveInstructionMetadata(instruction, loadSelf);
                yield return loadSelf;
                instruction.operand = rocketDelta;
            }
            else if (instruction.opcode == OpCodes.Call && Equals(instruction.operand, fixedDeltaTimeGetter))
            {
                CodeInstruction loadSelf = new CodeInstruction(OpCodes.Ldarg_0);
                MoveInstructionMetadata(instruction, loadSelf);
                yield return loadSelf;
                instruction.operand = rocketFixedDelta;
            }
            yield return instruction;
        }
    }

    // ---- Enemy Sandevistan scope ------------------------------------------
    // A boosted enemy runs on the player's clock. The scope prefix resolves the
    // factor once per method; the transpiled reads below use it.
    internal struct EnemyScopeState
    {
        internal SandevistanEnemyBoost Boost;
        internal float Factor;
        internal float Rate;
        internal SandevistanEnemyDesignation Designation;
    }

    public static void EnterEnemyScope(object __instance, out EnemyScopeState __state)
    {
        __state = new EnemyScopeState
        {
            Boost = SandevistanEnemyBoost.CurrentBoost,
            Factor = SandevistanEnemyBoost.CurrentFactor,
            Rate = SandevistanEnemyBoost.CurrentRate,
            Designation = CurrentDesignation
        };
        SandevistanEnemyBoost boost = SandevistanEnemyBoost.BoostForExecutionInstance(__instance);
        SandevistanEnemyBoost.CurrentBoost = boost;
        SandevistanEnemyBoost.CurrentFactor = boost != null ? boost.Factor : 0f;
        SandevistanEnemyBoost.CurrentRate = boost != null ? boost.Rate : 0f;
        CurrentDesignation = SandevistanEnemyDesignation.For(__instance);
    }

    public static Exception ExitEnemyScope(EnemyScopeState __state, Exception __exception)
    {
        SandevistanEnemyBoost.CurrentBoost = __state.Boost;
        SandevistanEnemyBoost.CurrentFactor = __state.Factor;
        SandevistanEnemyBoost.CurrentRate = __state.Rate;
        CurrentDesignation = __state.Designation;
        return __exception;
    }

    public static float EnemyDeltaTime => SandevistanEnemyBoost.CurrentFactor > 0f
        ? Time.unscaledDeltaTime * SandevistanEnemyBoost.CurrentRate
        : Time.deltaTime;

    public static float EnemyFixedDeltaTime => SandevistanEnemyBoost.CurrentFactor > 0f
        ? Time.fixedUnscaledDeltaTime * SandevistanEnemyBoost.CurrentRate
        : Time.fixedDeltaTime;

    public static float EnemyAbsoluteTime => SandevistanEnemyBoost.CurrentBoost != null
        ? SandevistanEnemyBoost.CurrentBoost.Now
        : Time.time + (CurrentDesignation != null ? CurrentDesignation.ClockOffset : 0f);

    public static float EnemyAbsoluteFixedTime => SandevistanEnemyBoost.CurrentBoost != null
        ? SandevistanEnemyBoost.CurrentBoost.Now
        : Time.fixedTime + (CurrentDesignation != null ? CurrentDesignation.ClockOffset : 0f);

    public static float EnemyTimeSinceElapsed(TimeSince timeSince)
    {
        return SandevistanEnemyBoost.CurrentBoost != null
            ? SandevistanEnemyBoost.CurrentBoost.Elapsed(timeSince)
            : (float)timeSince;
    }

    public static TimeSince EnemyTimeSinceFromSeconds(float seconds)
    {
        return SandevistanEnemyBoost.CurrentBoost != null
            ? SandevistanEnemyBoost.CurrentBoost.FromSeconds(seconds)
            : (TimeSince)seconds;
    }

    private sealed class PendingEnemyInvoke
    {
        internal MonoBehaviour Behaviour;
        internal MonoBehaviour Runner;
        internal Coroutine Routine;
        internal string MethodName;
        internal float Time;
        internal SandevistanEnemyBoost Boost;
        internal SandevistanEnemyDesignation Owner;
    }

    // Set while a Sandevistan enemy's code runs, boosted or not.
    internal static SandevistanEnemyDesignation CurrentDesignation;

    public static bool IsEnemyInvoking(MonoBehaviour behaviour, string methodName)
    {
        return behaviour.IsInvoking(methodName) || PendingEnemyInvokes.Exists(
            p => p.Behaviour == behaviour && p.MethodName == methodName);
    }

    private static readonly List<PendingEnemyInvoke> PendingEnemyInvokes =
        new List<PendingEnemyInvoke>();

    public static void InvokeEnemy(MonoBehaviour behaviour, string methodName, float time)
    {
        if (behaviour == null)
        {
            return;
        }
        SandevistanEnemyBoost boost = SandevistanEnemyBoost.CurrentBoost;
        bool designated = CurrentDesignation != null;
        if (!designated && (boost == null || !SandevistanPlugin.IsActive))
        {
            behaviour.Invoke(methodName, time);
            return;
        }
        PendingEnemyInvoke pending = new PendingEnemyInvoke
        {
            Behaviour = behaviour,
            Runner = SandevistanPlugin.CoroutineRunner != null
                ? SandevistanPlugin.CoroutineRunner
                : behaviour,
            MethodName = methodName,
            Time = time,
            Boost = boost,
            Owner = CurrentDesignation
        };
        // Register before Unity starts the iterator so even a zero-delay callback
        // cannot complete first and leave a stale entry behind.
        PendingEnemyInvokes.Add(pending);
        try
        {
            pending.Routine = pending.Runner.StartCoroutine(InvokeEnemyRoutine(pending));
        }
        catch (Exception)
        {
            PendingEnemyInvokes.Remove(pending);
            throw;
        }
    }

    private static IEnumerator InvokeEnemyRoutine(PendingEnemyInvoke pending)
    {
        EnemyWaitForSeconds wait;
        SandevistanEnemyDesignation previous = CurrentDesignation;
        CurrentDesignation = pending.Owner;
        wait = new EnemyWaitForSeconds(pending.Time, pending.Boost);
        CurrentDesignation = previous;
        yield return wait;
        PendingEnemyInvokes.Remove(pending);
        if (pending.Behaviour == null)
        {
            yield break;
        }
        MethodInfo method = AccessTools.Method(
            pending.Behaviour.GetType(), pending.MethodName, Type.EmptyTypes);
        if (method != null)
        {
            method.Invoke(pending.Behaviour, null);
        }
    }

    public static void CancelEnemyInvoke(MonoBehaviour behaviour, string methodName)
    {
        if (behaviour == null)
        {
            return;
        }
        behaviour.CancelInvoke(methodName);
        for (int i = PendingEnemyInvokes.Count - 1; i >= 0; i--)
        {
            PendingEnemyInvoke pending = PendingEnemyInvokes[i];
            if (pending.Behaviour != behaviour || pending.MethodName != methodName)
            {
                continue;
            }
            if (pending.Runner != null && pending.Routine != null)
            {
                pending.Runner.StopCoroutine(pending.Routine);
            }
            PendingEnemyInvokes.RemoveAt(i);
        }
    }

    public static void CancelAllEnemyInvokes(MonoBehaviour behaviour)
    {
        if (behaviour == null)
        {
            return;
        }
        behaviour.CancelInvoke();
        for (int i = PendingEnemyInvokes.Count - 1; i >= 0; i--)
        {
            PendingEnemyInvoke pending = PendingEnemyInvokes[i];
            if (pending.Behaviour != behaviour)
            {
                continue;
            }
            if (pending.Runner != null && pending.Routine != null)
            {
                pending.Runner.StopCoroutine(pending.Routine);
            }
            PendingEnemyInvokes.RemoveAt(i);
        }
    }

    public static void CancelAllPendingEnemyInvokes()
    {
        foreach (PendingEnemyInvoke pending in PendingEnemyInvokes)
        {
            if (pending.Runner != null && pending.Routine != null)
            {
                pending.Runner.StopCoroutine(pending.Routine);
            }
        }
        PendingEnemyInvokes.Clear();
    }

    public static void BoostedSetVelocity(Rigidbody body, Vector3 value)
    {
        float factor = SandevistanEnemyBoost.CurrentFactor;
        body.velocity = factor > 0f ? value * factor : value;
    }

    public static Vector3 BoostedGetVelocity(Rigidbody body)
    {
        float factor = SandevistanEnemyBoost.CurrentFactor;
        Vector3 velocity = body.velocity;
        return factor > 0f ? velocity / factor : velocity;
    }

    public static float BoostedGetAnimatorSpeed(Animator animator)
    {
        float factor = SandevistanEnemyBoost.CurrentFactor;
        float speed = animator.speed;
        // ZombieMelee/Guttertank/ZombieProjectiles feed Animator.speed into a
        // Rigidbody assignment. Return the logical base speed so the Rigidbody
        // setter applies the temporal factor exactly once.
        return factor > 0f ? speed / factor : speed;
    }

    public static void BoostedAddForce(Rigidbody body, Vector3 force, ForceMode mode)
    {
        float factor = SandevistanEnemyBoost.CurrentFactor;
        if (factor > 0f)
        {
            force = mode == ForceMode.Impulse || mode == ForceMode.VelocityChange
                ? force * factor
                : force * factor * factor;
        }
        body.AddForce(force, mode);
    }

    public static void BoostedAddForce(Rigidbody body, Vector3 force)
    {
        BoostedAddForce(body, force, ForceMode.Force);
    }

    public static IEnumerable<CodeInstruction> ReplaceBoostedEnemyTimeReads(
        IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo deltaTimeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.deltaTime));
        MethodInfo fixedDeltaTimeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedDeltaTime));
        MethodInfo timeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.time));
        MethodInfo fixedTimeGetter = AccessTools.PropertyGetter(typeof(Time), nameof(Time.fixedTime));
        MethodInfo enemyDelta = AccessTools.PropertyGetter(typeof(Patches), nameof(Patches.EnemyDeltaTime));
        MethodInfo enemyFixedDelta = AccessTools.PropertyGetter(typeof(Patches), nameof(Patches.EnemyFixedDeltaTime));
        MethodInfo enemyTime = AccessTools.PropertyGetter(typeof(Patches), nameof(Patches.EnemyAbsoluteTime));
        MethodInfo enemyFixedTime = AccessTools.PropertyGetter(typeof(Patches), nameof(Patches.EnemyAbsoluteFixedTime));
        MethodInfo setVelocity = AccessTools.PropertySetter(typeof(Rigidbody), nameof(Rigidbody.velocity));
        MethodInfo getVelocity = AccessTools.PropertyGetter(typeof(Rigidbody), nameof(Rigidbody.velocity));
        MethodInfo boostedSet = AccessTools.Method(typeof(Patches), nameof(Patches.BoostedSetVelocity));
        MethodInfo boostedGet = AccessTools.Method(typeof(Patches), nameof(Patches.BoostedGetVelocity));
        MethodInfo addForce = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForce), new[] { typeof(Vector3), typeof(ForceMode) });
        MethodInfo addForceDefault = AccessTools.Method(typeof(Rigidbody), nameof(Rigidbody.AddForce), new[] { typeof(Vector3) });
        MethodInfo boostedForce = AccessTools.Method(typeof(Patches), nameof(Patches.BoostedAddForce), new[] { typeof(Rigidbody), typeof(Vector3), typeof(ForceMode) });
        MethodInfo boostedForceDefault = AccessTools.Method(typeof(Patches), nameof(Patches.BoostedAddForce), new[] { typeof(Rigidbody), typeof(Vector3) });
        MethodInfo invoke = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.Invoke), new[] { typeof(string), typeof(float) });
        MethodInfo enemyInvoke = AccessTools.Method(typeof(Patches), nameof(Patches.InvokeEnemy));
        MethodInfo cancelInvoke = AccessTools.Method(
            typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), new[] { typeof(string) });
        MethodInfo cancelAllInvokes = AccessTools.Method(
            typeof(MonoBehaviour), nameof(MonoBehaviour.CancelInvoke), Type.EmptyTypes);
        MethodInfo enemyCancelInvoke = AccessTools.Method(typeof(Patches), nameof(Patches.CancelEnemyInvoke));
        MethodInfo enemyCancelAllInvokes = AccessTools.Method(typeof(Patches), nameof(Patches.CancelAllEnemyInvokes));
        MethodInfo isInvoking = AccessTools.Method(typeof(MonoBehaviour), nameof(MonoBehaviour.IsInvoking), new[] { typeof(string) });
        MethodInfo enemyIsInvoking = AccessTools.Method(typeof(Patches), nameof(Patches.IsEnemyInvoking));
        MethodInfo timeSinceElapsed = AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(TimeSince) });
        MethodInfo timeSinceFromSeconds = AccessTools.Method(typeof(TimeSince), "op_Implicit", new[] { typeof(float) });
        MethodInfo enemyTimeSinceElapsed = AccessTools.Method(typeof(Patches), nameof(Patches.EnemyTimeSinceElapsed));
        MethodInfo enemyTimeSinceFromSeconds = AccessTools.Method(typeof(Patches), nameof(Patches.EnemyTimeSinceFromSeconds));
        ConstructorInfo waitForSeconds = AccessTools.Constructor(typeof(WaitForSeconds), new[] { typeof(float) });
        ConstructorInfo enemyWaitForSeconds = AccessTools.Constructor(typeof(EnemyWaitForSeconds), new[] { typeof(float) });

        foreach (CodeInstruction instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt)
            {
                if (Equals(instruction.operand, deltaTimeGetter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyDelta;
                }
                else if (Equals(instruction.operand, fixedDeltaTimeGetter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyFixedDelta;
                }
                else if (Equals(instruction.operand, timeGetter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyTime;
                }
                else if (Equals(instruction.operand, fixedTimeGetter))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyFixedTime;
                }
                else if (Equals(instruction.operand, invoke))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyInvoke;
                }
                else if (Equals(instruction.operand, isInvoking))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyIsInvoking;
                }
                else if (Equals(instruction.operand, cancelInvoke))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyCancelInvoke;
                }
                else if (Equals(instruction.operand, cancelAllInvokes))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyCancelAllInvokes;
                }
                else if (Equals(instruction.operand, timeSinceElapsed))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyTimeSinceElapsed;
                }
                else if (Equals(instruction.operand, timeSinceFromSeconds))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = enemyTimeSinceFromSeconds;
                }
                else if (Equals(instruction.operand, setVelocity))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = boostedSet;
                }
                else if (Equals(instruction.operand, getVelocity))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = boostedGet;
                }
                else if (Equals(instruction.operand, addForce))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = boostedForce;
                }
                else if (Equals(instruction.operand, addForceDefault))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = boostedForceDefault;
                }
            }
            else if (instruction.opcode == OpCodes.Newobj && Equals(instruction.operand, waitForSeconds))
            {
                instruction.operand = enemyWaitForSeconds;
            }
            yield return instruction;
        }
    }

    // Only methods proven to feed Animator.speed into Rigidbody movement use
    // this directed rewrite. Other animator reads keep their normal meaning.
    public static IEnumerable<CodeInstruction> ReplaceBoostedEnemyAnimatorSpeedReads(
        IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo getAnimatorSpeed = AccessTools.PropertyGetter(typeof(Animator), nameof(Animator.speed));
        MethodInfo boostedAnimatorSpeed = AccessTools.Method(
            typeof(Patches), nameof(Patches.BoostedGetAnimatorSpeed));
        foreach (CodeInstruction instruction in ReplaceBoostedEnemyTimeReads(instructions))
        {
            if ((instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
                Equals(instruction.operand, getAnimatorSpeed))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = boostedAnimatorSpeed;
            }
            yield return instruction;
        }
    }

    // Projectiles inherit the boost from the weapon that fired them.
    public static void MarkEnemyProjectile(Projectile __instance)
    {
        if (__instance == null || !SandevistanPlugin.IsActive ||
            __instance.GetComponent<SandevistanEnemyBoost>() != null ||
            __instance.playerBullet || __instance.friendly || __instance.decorative)
        {
            return;
        }
        GameObject source = __instance.sourceWeapon;
        bool inheritedFromSource = source != null &&
            SandevistanEnemyBoost.FactorFor(source.transform) > 0f;
        // sourceWeapon is only assigned by the player's Shotgun in the game
        // assembly. Enemy projectiles therefore inherit from the closest boosted
        // enemy at spawn, while explicitly excluding player-owned bullets.
        SandevistanEnemyBoost nearby = !inheritedFromSource
            ? SandevistanEnemyBoost.FindNearestEnemyBoost(__instance.transform.position, 20f)
            : null;
        if (inheritedFromSource || nearby != null)
        {
            __instance.gameObject.AddComponent<SandevistanEnemyBoost>();
            SandevistanPlugin.LogDebug("Enemy Sandevistan projectile inherited boost: " +
                __instance.name + (nearby != null ? " from " + nearby.name : " from sourceWeapon."));
        }
    }


    private static readonly MethodInfo CachedExternalDeltaTimeGetter = FindExternalTimeGetter("playerDeltaTime");
    private static readonly MethodInfo CachedExternalFixedDeltaTimeGetter = FindExternalTimeGetter("playerFixedDeltaTime");
    private static readonly MethodInfo CachedExternalTimeScaleGetter = FindExternalTimeGetter("playerTimeScale");

    private static MethodInfo FindExternalTimeGetter(string propertyName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type type = assembly.GetType("The_Timestopper.Timestopper", throwOnError: false);
            if (type != null)
            {
                return AccessTools.PropertyGetter(type, propertyName);
            }
        }
        return null;
    }
}
