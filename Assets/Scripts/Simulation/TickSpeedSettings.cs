// TickSpeedSettings.cs — the simulation speed setting.
//
// One tick is one gate's propagation delay (SimulationDriver, #10). The tick
// rate decides how fast signals visibly ripple through a circuit: slow it down
// to watch a ripple-carry adder or a latch settle one gate at a time, speed it
// up for big circuits.
//
// The speed steps through Presets, is saved in PlayerPrefs and is applied to
// the SimulationDriver whenever a scene loads, so it carries across worlds and
// sessions. The pause menu row that changes it is TickSpeedControl.

using System;
using UnityEngine;

public static class TickSpeedSettings
{
    // Ticks per second the buttons step through. The driver default (20) is one.
    public static readonly float[] Presets = { 1f, 2f, 5f, 10f, 20f, 50f, 100f };
    public const float Default = 20f;
    public const string PrefsKey = "Simulation.TicksPerSecond";

    public static float Min => Presets[0];
    public static float Max => Presets[Presets.Length - 1];

    // Raised after the speed changes, with the new ticks per second.
    public static event Action<float> Changed;

    // The next preset above `current` (the top preset stays where it is).
    public static float Faster(float current)
    {
        foreach (float preset in Presets)
        {
            if (preset > current + 0.001f) return preset;
        }
        return Max;
    }

    // The next preset below `current` (the bottom preset stays where it is).
    public static float Slower(float current)
    {
        for (int index = Presets.Length - 1; index >= 0; index--)
        {
            if (Presets[index] < current - 0.001f) return Presets[index];
        }
        return Min;
    }

    // Any stored or typed value made safe: NaN/infinity give the default, the
    // rest is clamped to [Min, Max].
    public static float Sanitize(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) return Default;
        return Mathf.Clamp(value, Min, Max);
    }

    public static float Saved => Sanitize(PlayerPrefs.GetFloat(PrefsKey, Default));

    // The speed in use: the running driver's, or the saved one before it exists.
    public static float Current
    {
        get
        {
            SimulationDriver driver = SimulationDriver.Instance;
            return driver != null ? driver.TicksPerSecond : Saved;
        }
    }

    // Sets the speed on the driver and saves it.
    public static void Set(float ticksPerSecond)
    {
        float value = Sanitize(ticksPerSecond);
        SimulationDriver driver = SimulationDriver.Instance;
        if (driver != null) driver.TicksPerSecond = value;
        PlayerPrefs.SetFloat(PrefsKey, value);
        PlayerPrefs.Save();
        Changed?.Invoke(value);
    }

    // Puts the saved speed on the driver (scene load).
    public static void ApplySaved()
    {
        SimulationDriver driver = SimulationDriver.Instance;
        if (driver != null) driver.TicksPerSecond = Saved;
    }

    public static string Describe(float ticksPerSecond) => $"Tick speed: {ticksPerSecond:0.##}/s";
}
