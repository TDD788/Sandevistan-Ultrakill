using System;
using System.IO;
using System.Reflection;
using Xunit;

namespace Sandevistan.Tests;

/// <summary>Tests unitarios mínimos sobre las curvas de easing de <see cref="SandevistanFx"/>.</summary>
/// <remarks>
/// SandevistanFx es internal, por lo que se accede por reflexión sin modificar el ensamblado del mod.
/// Solo se ejercitan funciones puras (EaseOutCubic, Smooth, Punch); no hay dependencia de runtime de Unity.
/// </remarks>
public class SandevistanFxTests
{
    private static readonly Assembly Mod = Assembly.Load(new AssemblyName("Sandevistan"));
    private static readonly Type Fx = Mod.GetType("UltrakillSandevistan.SandevistanFx")
        ?? throw new InvalidOperationException("SandevistanFx no encontrado en el ensamblado.");

    private static float Invoke(string method, params object[] args)
        => (float)Fx.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, args)!;

    [Fact]
    public void EaseOutCubic_Endpoints()
    {
        Assert.Equal(0d, Invoke("EaseOutCubic", 0f));
        Assert.Equal(1d, Invoke("EaseOutCubic", 1f));
    }

    [Fact]
    public void EaseOutCubic_Midpoint()
    {
        // 1 - (1 - 0.5)^3 = 1 - 0.125 = 0.875
        Assert.Equal(0.875d, Invoke("EaseOutCubic", 0.5f), 5);
    }

    [Fact]
    public void EaseOutCubic_ClampedOutsideRange()
    {
        Assert.Equal(0d, Invoke("EaseOutCubic", -3f));  // Clamp01(-3)=0  -> 1 - 1 = 0
        Assert.Equal(1d, Invoke("EaseOutCubic", 10f));  // Clamp01(10)=1  -> 1 - 0 = 1
    }

    [Fact]
    public void Smooth_EndpointsAndMidpoint()
    {
        Assert.Equal(0d, Invoke("Smooth", 0f));
        Assert.Equal(1d, Invoke("Smooth", 1f));
        Assert.Equal(0.5d, Invoke("Smooth", 0.5f), 5);  // 0.5^2 * (3 - 1) = 0.5
    }

    [Fact]
    public void Punch_EdgeCases()
    {
        Assert.Equal(0d, Invoke("Punch", -1f, 0.5f, 0.5f));   // age < 0 -> 0
        Assert.Equal(0d, Invoke("Punch", 0f, 0f, 0f));        // attack<=0, release<=0 -> 0
        Assert.Equal(1d, Invoke("Punch", 0.5f, 0.5f, 0.5f));  // pico del pulso -> EaseOutCubic(1) = 1
    }

    [Fact]
    public void ModAssembly_Loads()
    {
        Assert.NotNull(Mod);
        Assert.NotNull(Fx);
    }
}
