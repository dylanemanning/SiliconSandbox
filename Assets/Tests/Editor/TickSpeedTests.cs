// TickSpeedTests.cs — EditMode tests for the in-game tick speed (TickSpeedSettings).
//
// TickSpeedPresetTests: the slower / faster stepping and value clamping (pure).
// TickSpeedRateTests: each preset really changes how many ticks run per second
// of game time (needs the native plugin).

using NUnit.Framework;
using UnityEngine;

public class TickSpeedPresetTests
{
    [Test]
    public void Faster_StepsUpThroughThePresets_AndStopsAtTheTop()
    {
        float speed = TickSpeedSettings.Min;
        var seen = new System.Collections.Generic.List<float> { speed };
        for (int i = 0; i < TickSpeedSettings.Presets.Length + 2; i++)
        {
            speed = TickSpeedSettings.Faster(speed);
            seen.Add(speed);
        }

        CollectionAssert.AreEqual(
            new[] { 1f, 2f, 5f, 10f, 20f, 50f, 100f, 100f, 100f, 100f },
            seen.ToArray());
    }

    [Test]
    public void Slower_StepsDownThroughThePresets_AndStopsAtTheBottom()
    {
        Assert.AreEqual(50f, TickSpeedSettings.Slower(100f));
        Assert.AreEqual(10f, TickSpeedSettings.Slower(20f));
        Assert.AreEqual(1f, TickSpeedSettings.Slower(2f));
        Assert.AreEqual(1f, TickSpeedSettings.Slower(1f));
    }

    [Test]
    public void ASpeedBetweenPresets_StepsToTheNeighbouringPreset()
    {
        Assert.AreEqual(20f, TickSpeedSettings.Faster(12f));
        Assert.AreEqual(10f, TickSpeedSettings.Slower(12f));
    }

    [Test]
    public void TheDriverDefaultIsAPreset()
    {
        CollectionAssert.Contains(TickSpeedSettings.Presets, TickSpeedSettings.Default);
    }

    [Test]
    public void Sanitize_ClampsToThePresetRange_AndReplacesNonsense()
    {
        Assert.AreEqual(1f, TickSpeedSettings.Sanitize(0f));
        Assert.AreEqual(1f, TickSpeedSettings.Sanitize(-5f));
        Assert.AreEqual(100f, TickSpeedSettings.Sanitize(10000f));
        Assert.AreEqual(TickSpeedSettings.Default, TickSpeedSettings.Sanitize(float.NaN));
        Assert.AreEqual(TickSpeedSettings.Default, TickSpeedSettings.Sanitize(float.PositiveInfinity));
        Assert.AreEqual(7f, TickSpeedSettings.Sanitize(7f), "a value inside the range is kept");
    }

    [Test]
    public void Describe_ShowsTicksPerSecond()
    {
        Assert.AreEqual("Tick speed: 20/s", TickSpeedSettings.Describe(20f));
        Assert.AreEqual("Tick speed: 1/s", TickSpeedSettings.Describe(1f));
    }
}

public class TickSpeedRateTests : DriverFixture
{
    [OneTimeSetUp]
    public void RequireNativeSimulation()
    {
        if (!SimulationDriver.SimulationAvailable)
        {
            Assert.Ignore($"Native simulation is unsupported on {Application.platform}.");
        }
    }

    // A NOT wired round to its own input ticks forever, so the tick count over
    // one second of game time is exactly the tick rate (up to the per-frame cap).
    [TestCase(1f)]
    [TestCase(2f)]
    [TestCase(5f)]
    [TestCase(10f)]
    [TestCase(20f)]
    [TestCase(50f)]
    [TestCase(100f)]
    public void EachPreset_RunsThatManyTicksPerSecondOfGameTime(float ticksPerSecond)
    {
        GateBlock not = Gate(GateType.Not, 0, 0, 0, 90f);
        var wires = new[] { Wire(1, 0, 0), Wire(1, 0, 1), Wire(0, 0, 1), Wire(-1, 0, 1), Wire(-1, 0, 0) };
        for (int i = 1; i < wires.Length; i++) WireTopology.Join(wires[i - 1], wires[i]);
        Driver.Rebuild(AllPlaced());
        Driver.TicksPerSecond = ticksPerSecond;

        long before = Driver.TickCount;
        // One second as 64 frames of 1/64 s: every per-frame increment is exact
        // in binary floating point, and at 100/s only ~1.6 ticks fall due per
        // frame, so the 8-ticks-per-frame cap never applies.
        for (int frame = 0; frame < 64; frame++) Driver.Advance(1f / 64f);

        Assert.AreEqual((int)ticksPerSecond, (int)(Driver.TickCount - before));
    }
}
