using UnityEngine;

namespace UltrakillSandevistan;

/// <summary>
/// Wait driven by the armament's fixed real-time 1.0 clock, rather than the
/// player's configurable movement clock or Unity's slowed world clock.
/// </summary>
internal sealed class PlayerWeaponWaitForSeconds : CustomYieldInstruction
{
    private float _remaining;

    public PlayerWeaponWaitForSeconds(float seconds)
    {
        _remaining = Mathf.Max(0f, seconds);
    }

    public override bool keepWaiting
    {
        get
        {
            _remaining -= Mathf.Max(0f, SandevistanPlugin.PlayerWeaponDeltaTime);
            return _remaining > 0f;
        }
    }
}
