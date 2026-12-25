using UnityEngine;

namespace UltrakillSandevistan;

internal sealed class EnemyWaitForSeconds : CustomYieldInstruction
{
    private readonly SandevistanEnemyDesignation _owner;
    private SandevistanEnemyBoost _boost;
    private float _remaining;

    public EnemyWaitForSeconds(float seconds)
        : this(seconds, SandevistanEnemyBoost.CurrentBoost)
    {
    }

    public EnemyWaitForSeconds(float seconds, SandevistanEnemyBoost boost)
    {
        _remaining = Mathf.Max(0f, seconds);
        _boost = boost;
        _owner = boost != null
            ? boost.GetComponent<SandevistanEnemyDesignation>()
            : Patches.CurrentDesignation;
    }

    public override bool keepWaiting
    {
        get
        {
            if (Time.timeScale <= 0.0001f)
            {
                return true;
            }
            // The boost is recreated on every activation: follow the current one.
            if (_boost == null && _owner != null && SandevistanPlugin.IsActive)
            {
                _boost = _owner.GetComponent<SandevistanEnemyBoost>();
            }
            float delta = _boost != null && SandevistanPlugin.IsActive
                ? (Time.inFixedTimeStep ? Time.fixedUnscaledDeltaTime : Time.unscaledDeltaTime) * _boost.Rate
                : (Time.inFixedTimeStep ? Time.fixedDeltaTime : Time.deltaTime);
            _remaining -= Mathf.Max(0f, delta);
            return _remaining > 0f;
        }
    }
}
