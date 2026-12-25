using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Stops every audio source owned by ULTRAKILL's slide effects when the slide
/// ends. The vanilla cleanup only covers the current scrape hierarchy.
/// </summary>
internal static class SlideAudioCleanupPatch
{
    private static FieldInfo _slideScrape;
    private static FieldInfo _currentSlideParticle;
    private static FieldInfo _currentFrictionlessSlideParticle;
    private static FieldInfo _oilSlideEffect;

    internal static void Install(Harmony harmony, System.Type movementType)
    {
        if (harmony == null || movementType == null)
        {
            return;
        }
        MethodInfo stopSlide = AccessTools.Method(movementType, "StopSlide");
        if (stopSlide == null)
        {
            return;
        }

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        _slideScrape = movementType.GetField("slideScrape", flags);
        _currentSlideParticle = movementType.GetField("currentSlideParticle", flags);
        _currentFrictionlessSlideParticle = movementType.GetField("currentFrictionlessSlideParticle", flags);
        _oilSlideEffect = movementType.GetField("oilSlideEffect", flags);

        harmony.Patch(stopSlide, postfix: new HarmonyMethod(
            typeof(SlideAudioCleanupPatch),
            nameof(StopSlidePostfix)));
    }

    private static void StopSlidePostfix(MonoBehaviour __instance)
    {
        if (SandevistanPlugin.IsActive)
        {
            Cleanup(__instance);
        }
    }

    internal static void Cleanup(MonoBehaviour movement)
    {
        if (movement == null)
        {
            return;
        }

        StopHierarchy(_slideScrape?.GetValue(movement) as GameObject);
        StopHierarchy(_currentSlideParticle?.GetValue(movement) as GameObject);
        StopHierarchy(_currentFrictionlessSlideParticle?.GetValue(movement) as GameObject);

        if (_oilSlideEffect?.GetValue(movement) is AudioSource oilSlideEffect)
        {
            oilSlideEffect.Stop();
        }
    }

    private static void StopHierarchy(GameObject root)
    {
        if (root == null)
        {
            return;
        }

        foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true))
        {
            if (source != null)
            {
                source.Stop();
            }
        }
    }
}
