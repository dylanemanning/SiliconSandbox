using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

// The tutorial's steps, its progress logic and the gate row's layout, without a scene.
public class TutorialTests
{
    private static int IndexOf(List<TutorialStep> steps, string title) => steps.FindIndex(s => s.Title == title);

    private static TutorialRun RunAt(string title, TutorialTracker tracker, out List<TutorialStep> steps)
    {
        steps = TutorialSteps.Create();
        var run = new TutorialRun(steps, tracker);
        int target = IndexOf(steps, title);
        Assert.That(target, Is.GreaterThanOrEqualTo(0), $"No step is titled {title}.");
        while (run.Index < target) run.Next();
        return run;
    }

    [Test]
    public void Steps_StartWithAWelcomeAndEndWithAWrapUp()
    {
        var steps = TutorialSteps.Create();
        Assert.That(steps.First().IsInfo, Is.True);
        Assert.That(steps.Last().IsInfo, Is.True);
        Assert.That(steps.Select(s => s.Title).Distinct().Count(), Is.EqualTo(steps.Count), "Step titles are unique.");
        foreach (var step in steps)
            Assert.That(step.Body(new TutorialKeys()), Is.Not.Empty, step.Title);
    }

    [Test]
    public void Steps_CoverEveryControlAndBlock()
    {
        string all = string.Join("\n", TutorialSteps.Create().Select(s => s.Title + " " + s.Body(new TutorialKeys())));
        foreach (string topic in new[]
                 {
                     "look around", "Walk", "jump", "run", "crouch", "flying", "hotbar", "inventory",
                     "Building Block", "breaks", "Constant Signal", "LED", "Wire", "straight row", "Delete",
                     "gate", "Clock", "Packaging wand", "package", "pause menu", "tick speed", "Settings",
                     "Backups", "Save & Exit",
                 })
            StringAssert.Contains(topic.ToLowerInvariant(), all.ToLowerInvariant());
    }

    [Test]
    public void Steps_ShowThePlayersOwnBindings()
    {
        var keys = new TutorialKeys { Jump = "J-KEY", Place = "P-BUTTON", ManualWire = "M-KEY" };
        var steps = TutorialSteps.Create();
        StringAssert.Contains("J-KEY", steps[IndexOf(steps, "Jump")].Body(keys));
        StringAssert.Contains("P-BUTTON", steps[IndexOf(steps, "Place a block")].Body(keys));
        StringAssert.Contains("M-KEY", steps[IndexOf(steps, "Lay a straight wire")].Body(keys));
    }

    [TestCase(Key.W, "W")]
    [TestCase(Key.Space, "Space")]
    [TestCase(Key.LeftShift, "Left Shift")]
    [TestCase(Key.LeftCtrl, "Left Ctrl")]
    [TestCase(Key.Escape, "Esc")]
    [TestCase(Key.Digit3, "3")]
    public void Keys_ReadNaturally(Key key, string expected)
    {
        Assert.That(TutorialKeys.Format(key), Is.EqualTo(expected));
    }

    [Test]
    public void Keys_DescribeChords()
    {
        Assert.That(TutorialKeys.Format(new WireMouseChord { MouseButton = 0, Shift = true }), Is.EqualTo("Shift + Left Click"));
        Assert.That(TutorialKeys.Format(new WireMouseChord { Key = Key.R }), Is.EqualTo("R"));
    }

    [Test]
    public void Run_InfoStepWaitsForEnter()
    {
        var tracker = new TutorialTracker();
        var run = new TutorialRun(TutorialSteps.Create(), tracker);
        tracker.LookDegrees = 1000;
        Assert.That(run.Update(), Is.False);
        Assert.That(run.Index, Is.EqualTo(0));
        run.Next();
        Assert.That(run.Index, Is.EqualTo(1));
    }

    [Test]
    public void Run_CountsOnlyWhatIsDoneDuringTheStep()
    {
        var tracker = new TutorialTracker { WalkDistance = 50 };
        var run = RunAt("Walk", tracker, out _);
        Assert.That(run.Update(), Is.False, "Walking before the step does not count.");
        tracker.WalkDistance += 3;
        Assert.That(run.Update(), Is.False);
        Assert.That(run.CurrentStepDone, Is.False);
        tracker.WalkDistance += 2;
        Assert.That(run.CurrentStepDone, Is.True);
        Assert.That(run.Current.Title, Is.EqualTo("Walk"), "Being done does not move on by itself.");
        Assert.That(run.Update(), Is.True);
        Assert.That(run.Current.Title, Is.EqualTo("Jump"));
    }

    [Test]
    public void Run_StateStepsFinishWhenTheGoalHolds()
    {
        var tracker = new TutorialTracker { NandInHotbar = true, InventoryOpen = true };
        var run = RunAt("Fill a hotbar slot", tracker, out _);
        Assert.That(run.Update(), Is.False, "The inventory must be closed first.");
        tracker.InventoryOpen = false;
        Assert.That(run.Update(), Is.True);
    }

    [Test]
    public void Run_BackRestartsTheEarlierStep()
    {
        var tracker = new TutorialTracker();
        var run = RunAt("Jump", tracker, out _);
        tracker.WalkDistance = 20;
        run.Back();
        Assert.That(run.Current.Title, Is.EqualTo("Walk"));
        Assert.That(run.Update(), Is.False, "Progress made before going back does not count.");
    }

    [Test]
    public void Run_FinishesAfterTheLastStep()
    {
        var tracker = new TutorialTracker();
        var run = new TutorialRun(TutorialSteps.Create(), tracker);
        int changes = 0;
        run.StepChanged += () => changes++;
        for (int i = 0; i < run.Count; i++) run.Next();
        Assert.That(run.Finished, Is.True);
        Assert.That(changes, Is.EqualTo(run.Count));
        run.Next();
        run.Back();
        Assert.That(run.Finished, Is.True);
    }

    [Test]
    public void Run_EveryActionStepCanBeCompleted()
    {
        // Doing a lot of everything finishes every action step.
        var tracker = new TutorialTracker();
        var run = new TutorialRun(TutorialSteps.Create(), tracker);
        run.Next();
        while (!run.Finished)
        {
            if (run.Current.IsInfo) { run.Next(); continue; }
            string title = run.Current.Title;
            tracker.LookDegrees += 1000; tracker.WalkDistance += 1000; tracker.SprintSeconds += 1000;
            tracker.CrouchSeconds += 1000; tracker.FlightClimb += 1000;
            tracker.Jumps += 100; tracker.FlightStarts += 100; tracker.Landings += 100; tracker.HotbarChanges += 100;
            tracker.InventoryOpens += 100; tracker.PlainBlocksPlaced += 100; tracker.BlocksBroken += 100;
            tracker.SourcesPlaced += 100; tracker.SourceToggles += 100; tracker.LedsPlaced += 100;
            tracker.WiresConnected += 100; tracker.WireRowsPlaced += 100; tracker.WireRunsDeleted += 100;
            tracker.GateRowToggles += 100; tracker.PackagesCreated += 100; tracker.Pauses += 100; tracker.Resumes += 100;
            tracker.NandInHotbar = tracker.PlayerLedLit = tracker.NearGateRow = tracker.WandSelected = true;
            tracker.InventoryOpen = false;
            Assert.That(run.Update(), Is.True, title);
        }
    }

    [Test]
    public void GateRow_HasEveryGateWiredToSwitchesAndAnLed()
    {
        var origin = TutorialGateRow.DefaultOrigin;
        var plan = TutorialGateRow.Plan(origin);
        Assert.That(plan.Where(p => p.Kind == TutorialPieceKind.Gate).Select(p => p.Gate),
            Is.EquivalentTo(TutorialGateRow.Gates));
        Assert.That(plan.Count(p => p.Kind == TutorialPieceKind.Clock), Is.EqualTo(1));

        var used = new Dictionary<Vector3Int, TutorialPiece>();
        void Claim(Vector3Int cell, TutorialPiece piece)
        {
            Assert.That(used.ContainsKey(cell), Is.False, $"{piece.Kind} {piece.Gate} overlaps {cell}.");
            used[cell] = piece;
        }

        foreach (var piece in plan)
        {
            if (piece.Kind != TutorialPieceKind.Gate) { Claim(piece.Cell, piece); continue; }
            int size = GatePorts.For(piece.Gate).Count == 3 ? 2 : 1;
            for (int x = 0; x < size; x++)
                for (int z = 0; z < size; z++)
                    Claim(piece.Cell + new Vector3Int(x, 0, z), piece);
        }

        foreach (GateType gate in TutorialGateRow.Gates)
        {
            var anchor = plan.Single(p => p.Kind == TutorialPieceKind.Gate && p.Gate == gate).Cell;
            foreach (GatePort port in GatePorts.For(gate))
            {
                var (cell, face) = GatePorts.ToWorld(port, anchor, Quaternion.identity);
                Assert.That(used.TryGetValue(cell + face, out var wire) && wire.Kind == TutorialPieceKind.Wire,
                    $"{gate} {port}: a wire touches the pin.");
                Assert.That(wire.Axis, Is.EqualTo(face));
                var expected = port.Role == PortRole.Input ? TutorialPieceKind.Source : TutorialPieceKind.Led;
                Assert.That(used.TryGetValue(cell + face * 2, out var end) && end.Kind == expected,
                    $"{gate} {port}: a {expected} is on the wire's other end.");
            }
        }

        Assert.That(plan.All(p => p.Cell.y == origin.y), Is.True, "Everything stands on the ground.");
    }

    [Test]
    public void GateRow_DescribesEveryGate()
    {
        var descriptions = TutorialGateRow.Gates.Select(TutorialGateRow.Describe).ToList();
        Assert.That(descriptions.Distinct().Count(), Is.EqualTo(descriptions.Count));
    }
}
