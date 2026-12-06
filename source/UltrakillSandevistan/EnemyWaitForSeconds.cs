using UnityEngine;

namespace UltrakillSandevistan;

internal sealed class EnemyWaitForSeconds : CustomYieldInstruction
{
    private readonly SandevistanEnemyBoost _boost;
    private float _remaining;

    public EnemyWaitForSeconds(float seconds)
        : this(seconds, SandevistanEnemyBoost.CurrentBoost)
    {
    }

    public EnemyWaitForSeconds(float seconds, SandevistanEnemyBoost boost)
    {
        _remaining = Mathf.Max(0f, seconds);
        _boost = boost;
    }

    public override bool keepWaiting
    {
        get
        {
            float delta = _boost != null && SandevistanPlugin.IsActive
                ? Time.unscaledDeltaTime * _boost.Rate
                : Time.deltaTime;
            _remaining -= Mathf.Max(0f, delta);
            return _remaining > 0f;
        }
    }
}
