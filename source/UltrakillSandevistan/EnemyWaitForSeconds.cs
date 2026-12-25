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
            if (Time.timeScale <= 0.0001f)
            {
                return true;
            }
            float delta = _boost != null && SandevistanPlugin.IsActive
                ? (Time.inFixedTimeStep ? Time.fixedUnscaledDeltaTime : Time.unscaledDeltaTime) * _boost.Rate
                : (Time.inFixedTimeStep ? Time.fixedDeltaTime : Time.deltaTime);
            _remaining -= Mathf.Max(0f, delta);
            return _remaining > 0f;
        }
    }
}
