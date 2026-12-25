using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Keeps coin hit detection and beam follow-up callbacks on the armament clock.
/// Coin physics, deletion timing and ricochet power windows stay on the world clock.
/// </summary>
internal static class CoinInteractionPatch
{
    private static readonly HashSet<string> PlayerClockCallbacks = new HashSet<string>
    {
        "StartCheckingSpeed",
        "ReflectRevolver",
        "PiercingShotCheck",
        "TripleTime",
        "TripleTimeEnd",
        "DoubleTime"
    };

    internal static int Install(Harmony harmony)
    {
        if (harmony == null)
        {
            return 0;
        }

        RewrittenCallbacks = 0;
        int patchedMethods = 0;
        patchedMethods += PatchMethods(harmony, typeof(Coin),
            new[] { "Start", "DelayedReflectRevolver", "ReflectRevolver" });
        patchedMethods += PatchMethods(harmony, typeof(RevolverBeam),
            new[] { "PiercingShotCheck" });
        return patchedMethods;
    }

    internal static int RewrittenCallbacks { get; private set; }

    private static int PatchMethods(Harmony harmony, Type type, string[] methodNames)
    {
        int patched = 0;
        foreach (string methodName in methodNames)
        {
            MethodInfo method = type.GetMethod(methodName,
                BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (method == null)
            {
                UnityEngine.Debug.LogWarning(
                    "[Sandevistan] Coin interaction method not found: " + type.Name + "." + methodName);
                continue;
            }

            int before = RewrittenCallbacks;
            harmony.Patch(method, transpiler: new HarmonyMethod(
                typeof(CoinInteractionPatch).GetMethod(nameof(ReplaceInteractionInvokes))));
            if (RewrittenCallbacks > before)
            {
                patched++;
            }
        }

        return patched;
    }

    public static IEnumerable<CodeInstruction> ReplaceInteractionInvokes(
        IEnumerable<CodeInstruction> instructions)
    {
        MethodInfo invoke = typeof(MonoBehaviour).GetMethod(
            nameof(MonoBehaviour.Invoke), new[] { typeof(string), typeof(float) });
        MethodInfo playerInvoke = typeof(Patches).GetMethod(
            nameof(Patches.InvokePlayerArmament), BindingFlags.Static | BindingFlags.Public);
        MethodInfo cancelInvoke = typeof(MonoBehaviour).GetMethod(
            nameof(MonoBehaviour.CancelInvoke), new[] { typeof(string) });
        MethodInfo cancelAll = typeof(MonoBehaviour).GetMethod(
            nameof(MonoBehaviour.CancelInvoke), Type.EmptyTypes);
        MethodInfo playerCancel = typeof(Patches).GetMethod(
            nameof(Patches.CancelPlayerArmamentInvoke), BindingFlags.Static | BindingFlags.Public);
        MethodInfo playerCancelAll = typeof(Patches).GetMethod(
            nameof(Patches.CancelAllPlayerArmamentInvokes), BindingFlags.Static | BindingFlags.Public);
        MethodInfo redirectDelay = typeof(Patches).GetMethod(
            nameof(Patches.CoinRedirectDelay), BindingFlags.Static | BindingFlags.Public);
        List<CodeInstruction> rewritten = new List<CodeInstruction>(instructions);

        for (int i = 0; i < rewritten.Count; i++)
        {
            CodeInstruction instruction = rewritten[i];
            if (instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt)
            {
                continue;
            }
            if (Equals(instruction.operand, cancelInvoke) && playerCancel != null)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = playerCancel;
            }
            else if (Equals(instruction.operand, cancelAll) && playerCancelAll != null)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = playerCancelAll;
            }
            else if (Equals(instruction.operand, invoke) && playerInvoke != null &&
                TryGetCallbackName(rewritten, i, out string callback) &&
                PlayerClockCallbacks.Contains(callback))
            {
                if (callback == "ReflectRevolver" && redirectDelay != null)
                {
                    // Insert call CoinRedirectDelay right before Invoke so it
                    // transforms whatever float delay is on top of the stack:
                    //   ldstr "ReflectRevolver"   (stack: string)
                    //   <delay expression>         (stack: string, float)
                    //   call CoinRedirectDelay     (stack: string, float)
                    //   call InvokePlayerArmament  (stack: empty)
                    CodeInstruction redirectCall = new CodeInstruction(OpCodes.Call, redirectDelay);
                    Patches.MoveInstructionMetadata(instruction, redirectCall);
                    rewritten.Insert(i, redirectCall);
                    i++;
                }
                instruction.opcode = OpCodes.Call;
                instruction.operand = playerInvoke;
                RewrittenCallbacks++;
            }
            else if (Equals(instruction.operand, invoke) && playerInvoke != null)
            {
                // An Invoke call was found but its callback name could not be
                // resolved within the scan window. If the name is one of the
                // six armament callbacks it may stay on the slowed world clock
                // and never fire during Sandevistan.
                if (TryGetCallbackName(rewritten, i, out string unresolved))
                {
                    if (PlayerClockCallbacks.Contains(unresolved))
                    {
                        UnityEngine.Debug.LogWarning(
                            "[Sandevistan] Armament Invoke(\"" + unresolved +
                            "\") could not be rewritten to the armament clock — it will fire on the slowed world clock.");
                    }
                }
                else
                {
                    UnityEngine.Debug.LogWarning(
                        "[Sandevistan] Coin/RevolverBeam Invoke with unresolved method name at IL index " +
                        i + " — verify CoinInteractionPatch is covering all call sites.");
                }
            }
        }

        return rewritten;
    }

    private static bool TryGetCallbackName(
        List<CodeInstruction> instructions, int invokeIndex, out string callback)
    {
        // The game emits ldstr, the delay and then Invoke. The window is widened
        // to 8 instructions so that compiler-emitted intermediate expressions
        // (e.g. a conditional or a method call producing the delay float) do not
        // push the ldstr out of the original 4-instruction scan range.
        for (int i = invokeIndex - 1; i >= 0 && i >= invokeIndex - 8; i--)
        {
            if (instructions[i].opcode == OpCodes.Ldstr)
            {
                callback = instructions[i].operand as string;
                return callback != null;
            }
        }

        callback = null;
        return false;
    }
}
