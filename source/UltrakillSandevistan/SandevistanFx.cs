using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>Shared easing curves for the mod's animations. All inputs are clamped.</summary>
internal static class SandevistanFx
{
	internal static float EaseOutCubic(float t)
	{
		float inverse = 1f - Mathf.Clamp01(t);
		return 1f - inverse * inverse * inverse;
	}

	internal static float EaseOutBack(float t)
	{
		const float overshoot = 1.70158f;
		float shifted = Mathf.Clamp01(t) - 1f;
		return 1f + (overshoot + 1f) * shifted * shifted * shifted + overshoot * shifted * shifted;
	}

	internal static float Smooth(float t)
	{
		t = Mathf.Clamp01(t);
		return t * t * (3f - 2f * t);
	}

	/// <summary>0 → 1 during <paramref name="attack"/>, then eases back to 0 during <paramref name="release"/>.</summary>
	internal static float Punch(float age, float attack, float release)
	{
		if (age < 0f)
		{
			return 0f;
		}
		if (attack <= 0f)
		{
			return release <= 0f ? 0f : 1f - EaseOutCubic(age / release);
		}
		if (age < attack)
		{
			return EaseOutCubic(age / attack);
		}
		return release <= 0f ? 0f : 1f - EaseOutCubic((age - attack) / release);
	}
}
