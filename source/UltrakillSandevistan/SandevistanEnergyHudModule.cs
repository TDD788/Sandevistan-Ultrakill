using ThornClient.HUD;

namespace UltrakillSandevistan;

/// <summary>
/// Native Thorn HUD widget backed by the plugin's real energy state. Thorn owns
/// placement, style, colors, persistence and the client-side configuration UI.
/// </summary>
public sealed class SandevistanEnergyHudModule : BoundedValueHudModule
{
    public override string[] Tags => new[]
    {
        "sandevistan", "sandy", "cyberpunk", "time slow", "energy", "cyberpsychosis"
    };

    public SandevistanEnergyHudModule()
        : base(
            "com.sadevgod.sandevistan.energyhud",
            "Sandevistan Energy",
            "Shows Sandevistan's remaining energy, active state and cyberpsychosis countdown.",
            bound: 1f,
            displayName: "Sandevistan",
            displayIcon: null,
            decimalPlaces: 1)
    {
    }

    public override void OnUpdate()
    {
        if (!SandevistanPlugin.TryGetEnergyHudState(
                out float remaining,
                out float capacity,
                out bool active,
                out bool cyberpsychosis))
        {
            Bound = 1f;
            Value = 0f;
            ChargeValue = 0f;
            SetDisplayName("Sandevistan // OFFLINE");
            return;
        }

        Bound = capacity;
        Value = remaining;
        ChargeValue = remaining;
        SetDisplayName(cyberpsychosis
            ? SandevistanCyberFx.Corrupt("CYBERPSYCHOSIS", 0.2f)
            : active
                ? "SANDEVISTAN // ACTIVE"
                : remaining >= capacity - 0.001f
                    ? "SANDEVISTAN // READY"
                    : "SANDEVISTAN // RECHARGING");
    }

    private void SetDisplayName(string value)
    {
        if (DisplayName != value)
        {
            DisplayName = value;
        }
    }
}
