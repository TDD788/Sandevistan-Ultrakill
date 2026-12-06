using System;
using System.Reflection;
using HarmonyLib;

namespace UltrakillSandevistan;

/// <summary>
/// Shows the player's logical speed on ULTRAKILL's speedometer while the
/// Rigidbody itself keeps running on the converted physical clock.
/// </summary>
internal static class SpeedometerPatch
{
    public static int Install(Harmony harmony)
    {
        if (harmony == null)
        {
            return 0;
        }

        Type speedometer = AccessTools.TypeByName("Speedometer");
        if (speedometer == null)
        {
            return 0;
        }

        MethodInfo fixedUpdate = AccessTools.Method(speedometer, "FixedUpdate");
        if (fixedUpdate == null)
        {
            return 0;
        }

        harmony.Patch(
            fixedUpdate,
            prefix: new HarmonyMethod(typeof(SpeedometerPatch), nameof(Prefix)),
            finalizer: new HarmonyMethod(typeof(SpeedometerPatch), nameof(Finalizer)));
        return 1;
    }

    public static void Prefix(out bool __state)
    {
        __state = SandevistanPlayerVelocityScaler.BeginDisplayRead();
    }

    public static Exception Finalizer(bool __state, Exception __exception)
    {
        SandevistanPlayerVelocityScaler.EndDisplayRead(__state);
        return __exception;
    }
}
