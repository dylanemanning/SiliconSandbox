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
                     "Backups", "Save & Exit", "Gray", "Yellow", "error", "Back",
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
        Assert.That(TutorialKeys.Format(new WireMouseChord { MouseButton = 3 }), Is.EqualTo("Mouse Back"));
        Assert.That(TutorialKeys.Format(new WireMouseChord { MouseButton = 4 }), Is.EqualTo("Mouse Forward"));
    }

    private static readonly string[] KeybindPreferences =
    {
        "Keybind.MoveForward", "Keybind.MoveBackward", "Keybind.MoveLeft", "Keybind.MoveRight",
        "Keybind.Jump", "Keybind.FlyDown", "Keybind.Sprint", "Keybind.Pause", "Keybind.SignalVisibility",
        "Keybind.PlaceMouseButton", "Keybind.BreakMouseButton",
        KeybindSettings.InteractBindingPreference, KeybindSettings.ManualWirePreference,
        KeybindSettings.DeleteWireRunPreference, KeybindSettings.InventorySelectPreference,
        KeybindSettings.InventoryQuickSelectPreference,
    };

    /// <summary>Runs <paramref name="test"/> with default controls, then puts the player's own back.</summary>
    private static void WithDefaultBindings(System.Action test)
    {
        var saved = new Dictionary<string, object>();
        foreach (string preference in KeybindPreferences)
        foreach (string key in new[] { preference, preference + "Binding" })
        {
            if (!PlayerPrefs.HasKey(key)) continue;
            const string missing = "\u0000";
            string text = PlayerPrefs.GetString(key, missing);
            saved[key] = text != missing ? (object)text : PlayerPrefs.GetInt(key);
            PlayerPrefs.DeleteKey(key);
        }
        try { test(); }
        finally
        {
            foreach (string preference in KeybindPreferences)
            {
                PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.DeleteKey(preference + "Binding");
            }
            foreach (var pair in saved)
            {
                if (pair.Value is string text) PlayerPrefs.SetString(pair.Key, text);
                else PlayerPrefs.SetInt(pair.Key, (int)pair.Value);
            }
            PlayerPrefs.Save();
        }
    }

    [Test]
    public void Keys_DefaultControlsNeedCrouchToWireAConstantSignal() => WithDefaultBindings(() =>
    {
        TutorialKeys keys = TutorialKeys.Current();
        Assert.That(keys.Place, Is.EqualTo("Right Click"));
        Assert.That(keys.Interact, Is.EqualTo("Right Click"));
        Assert.That(keys.Crouch, Is.EqualTo("Left Shift"));
        Assert.That(keys.PlaceAlsoInteracts, Is.True);
    });

    [Test]
    public void Keys_FollowControlsReboundToAnyKeyOrMouseButton() => WithDefaultBindings(() =>
    {
        var draft = new KeybindDraft();
        Assert.That(draft.TrySet(ControlAction.Place, new WireMouseChord { Key = Key.F }, out string error), Is.True, error);
        Assert.That(draft.TrySet(ControlAction.Break, new WireMouseChord { MouseButton = 4 }, out error), Is.True, error);
        Assert.That(draft.TrySet(ControlAction.Jump, new WireMouseChord { MouseButton = 3 }, out error), Is.True, error);
        Assert.That(draft.TrySet(ControlAction.Crouch, new WireMouseChord { Key = Key.C }, out error), Is.True, error);
        draft.Save();

        TutorialKeys keys = TutorialKeys.Current();
        Assert.That(keys.Place, Is.EqualTo("F"));
        Assert.That(keys.Break, Is.EqualTo("Mouse Forward"));
        Assert.That(keys.Jump, Is.EqualTo("Mouse Back"));
        Assert.That(keys.Crouch, Is.EqualTo("C"));
        Assert.That(keys.PlaceAlsoInteracts, Is.False, "Place on F no longer flips a Constant Signal.");

        var steps = TutorialSteps.Create();
        StringAssert.Contains(TutorialSteps.K("F"), steps[IndexOf(steps, "Place a block")].Body(keys));
        StringAssert.Contains(TutorialSteps.K("Mouse Forward"), steps[IndexOf(steps, "Break a block")].Body(keys));
        StringAssert.Contains(TutorialSteps.K("Mouse Back"), steps[IndexOf(steps, "Jump")].Body(keys));
    });

    [Test]
    public void WireColorsStep_ExplainsOffOnAndErrorWires()
    {
        var steps = TutorialSteps.Create();
        int colors = IndexOf(steps, "Wire colors");
        Assert.That(colors, Is.GreaterThan(IndexOf(steps, "Connect with a wire")));
        Assert.That(steps[colors].IsInfo, Is.True);
        string body = steps[colors].Body(new TutorialKeys { Break = "B-BUTTON" });
        foreach (string text in new[] { "Gray: OFF", "Yellow: ON", "Dark red: an error", TutorialSteps.K("B-BUTTON") })
            StringAssert.Contains(text, body);
    }

    [Test]
    public void PackageStep_ExplainsResizingAndLeavingTheBox()
    {
        var steps = TutorialSteps.Create();
        string body = steps[IndexOf(steps, "Make a package")].Body(new TutorialKeys { Break = "B-BUTTON" });
        StringAssert.Contains("Back", body);
        StringAssert.Contains("first corner stays", body);
        StringAssert.Contains($"{TutorialSteps.K("B-BUTTON")} clears the corners", body);
    }

    [Test]
    public void WiringStep_ExplainsHoldingCrouchOnAConstantSignal()
    {
        var steps = TutorialSteps.Create();
        int wiring = IndexOf(steps, "Wiring to a Constant Signal");
        Assert.That(wiring, Is.GreaterThan(IndexOf(steps, "LED")));
        Assert.That(wiring, Is.LessThan(IndexOf(steps, "Connect with a wire")));
        Assert.That(steps[wiring].IsInfo, Is.True);

        var shared = new TutorialKeys { Place = "P-BUTTON", Interact = "P-BUTTON", Crouch = "C-KEY", PlaceAlsoInteracts = true };
        string body = steps[wiring].Body(shared);
        StringAssert.Contains($"hold {TutorialSteps.K("C-KEY")} while you press {TutorialSteps.K("P-BUTTON")}", body);
        StringAssert.Contains("LED", body, "It names a block that needs no Crouch.");
        StringAssert.Contains($"Hold {TutorialSteps.K("C-KEY")}", steps[IndexOf(steps, "Connect with a wire")].Body(shared));

        var separate = new TutorialKeys { Place = "P-BUTTON", Interact = "I-KEY", Crouch = "C-KEY", PlaceAlsoInteracts = false };
        body = steps[wiring].Body(separate);
        StringAssert.Contains("don't need to hold", body);
        StringAssert.Contains(TutorialSteps.K("I-KEY"), body);
        StringAssert.DoesNotContain($"Hold {TutorialSteps.K("C-KEY")}",
            steps[IndexOf(steps, "Connect with a wire")].Body(separate));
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
