using UnityEngine;

namespace UltrakillSandevistan;

internal sealed class PlayerWaitForSeconds : CustomYieldInstruction
{
	private float _remaining;

	public PlayerWaitForSeconds(float seconds)
	{
		_remaining = Mathf.Max(0f, seconds);
	}

	public override bool keepWaiting
	{
		get
		{
			_remaining -= Mathf.Max(0f, SandevistanPlugin.PlayerDeltaTime);
			return _remaining > 0f;
		}
	}
}
