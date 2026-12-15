// TutorialSteps.cs — what the in-game tutorial teaches, and the progress through it.
//
// The tutorial is a list of steps. An action step ("walk a few blocks") finishes
// by itself when the player does what it asks; an info step waits for Enter.
// TutorialManager watches the game each frame and writes what the player did
// into a TutorialTracker. A step compares the tracker now with the tracker as
// it was when the step began, so only actions taken during that step count.
//
// Nothing here touches the scene, so the steps and the progress logic can be
// unit tested on their own.

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.InputSystem;

/// <summary>Display names for the controls, read from the player's own key bindings.</summary>
public sealed class TutorialKeys
{
    public string Forward = "W", Backward = "S", Left = "A", Right = "D";
    public string Jump = "Space", Crouch = "Left Shift", Sprint = "Left Ctrl", Pause = "Esc";
    public string Place = "Right Click", Break = "Left Click", Interact = "Right Click";
    public string ManualWire = "R", DeleteWire = "T";
    public string InventorySelect = "Left Click", InventoryQuickSelect = "Shift + Left Click";
    /// <summary>
    /// True when Place and Interact use the same key or mouse button (the default is
    /// Right Click for both). A Constant Signal is then flipped by that press, so
    /// wiring to one needs Crouch held.
    /// </summary>
    public bool PlaceAlsoInteracts = true;

    /// <summary>
    /// The bindings set in Settings > Controls, or the defaults. Read again each time
    /// the panel is drawn, so a control rebound in Settings shows up straight away.
    /// Any control may be a key or a mouse button, so every one is read as a binding.
    /// </summary>
    public static TutorialKeys Current() => new TutorialKeys
    {
        Forward = Of(ControlAction.MoveForward),
        Backward = Of(ControlAction.MoveBackward),
        Left = Of(ControlAction.MoveLeft),
        Right = Of(ControlAction.MoveRight),
        Jump = Of(ControlAction.Jump),
        Crouch = Of(ControlAction.Crouch),
        Sprint = Of(ControlAction.Sprint),
        Pause = Of(ControlAction.Pause),
        Place = Of(ControlAction.Place),
        Break = Of(ControlAction.Break),
        Interact = Of(ControlAction.Interact),
        ManualWire = Of(ControlAction.ManualWire),
        DeleteWire = Of(ControlAction.DeleteWireRun),
        InventorySelect = Of(ControlAction.InventorySelect),
        InventoryQuickSelect = Of(ControlAction.InventoryQuickSelect),
        PlaceAlsoInteracts = KeybindSettings.GetBinding(ControlAction.Place)
            .SamePrimary(KeybindSettings.GetBinding(ControlAction.Interact)),
    };

    private static string Of(ControlAction action) => Format(KeybindSettings.GetBinding(action));

    /// <summary>"LeftShift" reads as "Left Shift", "Digit3" as "3", "Escape" as "Esc".</summary>
    public static string Format(Key key)
    {
        if (key == Key.Escape) return "Esc";
        if (key >= Key.Digit1 && key <= Key.Digit9) return ((int)(key - Key.Digit1) + 1).ToString();
        if (key == Key.Digit0) return "0";
        string name = key.ToString();
        var spaced = new StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && char.IsLower(name[i - 1])) spaced.Append(' ');
            spaced.Append(name[i]);
        }
        return spaced.ToString();
    }

    /// <summary>"Left Click", "Right Click", "Middle Click", "Mouse Back" or "Mouse Forward".</summary>
    public static string FormatMouseButton(int button) => WireMouseChord.MouseButtonName(button);

    public static string Format(WireMouseChord chord) =>
        (chord.Control ? "Ctrl + " : "") + (chord.Shift ? "Shift + " : "") + (chord.Alt ? "Alt + " : "") +
        (chord.IsMouse ? FormatMouseButton(chord.MouseButton) : Format(chord.Key));
}

/// <summary>
/// Running totals of what the player has done in the tutorial world. Counters only
/// go up; the yes/no fields describe the current moment.
/// </summary>
public sealed class TutorialTracker
{
    public float LookDegrees, WalkDistance, SprintSeconds, CrouchSeconds, FlightClimb;
    public int Jumps, FlightStarts, Landings, HotbarChanges, InventoryOpens;
    public int PlainBlocksPlaced, BlocksBroken, SourcesPlaced, SourceToggles, LedsPlaced;
    public int WiresConnected, WireRowsPlaced, WireRunsDeleted, GateRowToggles, PackagesCreated;
    public int Pauses, Resumes;
    public bool InventoryOpen, NandInHotbar, PlayerLedLit, NearGateRow, WandSelected;

    public TutorialTracker Clone() => (TutorialTracker)MemberwiseClone();
}

public sealed class TutorialStep
{
    public readonly string Title;
    public readonly Func<TutorialKeys, string> Body;
    /// <summary>Given the tracker now and at the step's start. Null for an info step.</summary>
    public readonly Func<TutorialTracker, TutorialTracker, bool> IsDone;
    /// <summary>
    /// A one-line version shown above the inventory while it is open, since the
    /// inventory covers the panel. Null for steps not done in the inventory.
    /// </summary>
    public readonly Func<TutorialKeys, string> InventoryHint;

    public TutorialStep(string title, Func<TutorialKeys, string> body,
        Func<TutorialTracker, TutorialTracker, bool> isDone = null, Func<TutorialKeys, string> inventoryHint = null)
    {
        Title = title;
        Body = body;
        IsDone = isDone;
        InventoryHint = inventoryHint;
    }

    public bool IsInfo => IsDone == null;
}

/// <summary>Where the player is in the list of steps.</summary>
public sealed class TutorialRun
{
    private readonly IReadOnlyList<TutorialStep> steps;
    private readonly TutorialTracker tracker;
    private TutorialTracker atStepStart;

    public TutorialRun(IReadOnlyList<TutorialStep> steps, TutorialTracker tracker)
    {
        if (steps == null || steps.Count == 0) throw new ArgumentException("The tutorial needs at least one step.", nameof(steps));
        this.steps = steps;
        this.tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        GoTo(0);
    }

    public int Index { get; private set; }
    public int Count => steps.Count;
    public bool Finished { get; private set; }
    public TutorialStep Current => steps[Index];
    public event Action StepChanged;

    /// <summary>True once the player has done what the current action step asks.</summary>
    public bool CurrentStepDone => !Finished && !Current.IsInfo && Current.IsDone(tracker, atStepStart);

    /// <summary>Moves on when the current action step is done. Returns true if it moved.</summary>
    public bool Update()
    {
        if (!CurrentStepDone) return false;
        Next();
        return true;
    }

    /// <summary>Continues past an info step, or skips an action step. Past the last step the tutorial is finished.</summary>
    public void Next()
    {
        if (Finished) return;
        if (Index >= steps.Count - 1)
        {
            Finished = true;
            StepChanged?.Invoke();
            return;
        }
        GoTo(Index + 1);
    }

    public void Back()
    {
        if (!Finished && Index > 0) GoTo(Index - 1);
    }

    private void GoTo(int index)
    {
        Index = index;
        atStepStart = tracker.Clone();
        StepChanged?.Invoke();
    }
}

public static class TutorialSteps
{
    /// <summary>Formats a control name so it stands out in the panel.</summary>
    public static string K(string control) => $"<color=#F5BF57><b>{control}</b></color>";

    private static Func<TutorialTracker, TutorialTracker, bool> Gained(Func<TutorialTracker, float> value, float amount) =>
        (now, start) => value(now) - value(start) >= amount;

    public static List<TutorialStep> Create() => new List<TutorialStep>
    {
        new TutorialStep("Welcome to Silicon Sandbox",
            k => "In Silicon Sandbox every block is part of a working logic circuit. This tutorial shows you each control, " +
                 "one step at a time. A step moves on by itself once you do what it asks.\n\n" +
                 $"Press {K("Enter")} to begin."),

        new TutorialStep("Look around",
            k => "Move the mouse to look around.",
            Gained(t => t.LookDegrees, 90)),

        new TutorialStep("Walk",
            k => $"Walk with {K(k.Forward)} {K(k.Left)} {K(k.Backward)} {K(k.Right)} (forward, left, back, right). Walk a few blocks.",
            Gained(t => t.WalkDistance, 5)),

        new TutorialStep("Jump",
            k => $"Press {K(k.Jump)} to jump. A jump lifts you onto a block one high.",
            Gained(t => t.Jumps, 1)),

        new TutorialStep("Sprint",
            k => $"Hold {K(k.Sprint)} while walking forward to run.",
            Gained(t => t.SprintSeconds, 1)),

        new TutorialStep("Crouch",
            k => $"Hold {K(k.Crouch)} to crouch. While crouching you won't walk off the edge of a block.",
            Gained(t => t.CrouchSeconds, .5f)),

        new TutorialStep("Start flying",
            k => $"Press {K(k.Jump)} twice quickly to start flying.",
            Gained(t => t.FlightStarts, 1)),

        new TutorialStep("Fly up and down",
            k => $"While flying, hold {K(k.Jump)} to rise and {K(k.Crouch)} to go down. Rise a few blocks.\n\n" +
                 $"Tip: hold {K("Ctrl")} and scroll the mouse wheel to change your flying speed.",
            Gained(t => t.FlightClimb, 3)),

        new TutorialStep("Land",
            k => $"Press {K(k.Jump)} twice quickly again to stop flying and drop to the ground.",
            Gained(t => t.Landings, 1)),

        new TutorialStep("Hotbar",
            k => "The bar at the bottom of the screen is your hotbar. It holds the blocks you are ready to use. " +
                 $"Choose a slot with {K("1")}-{K("9")} or by scrolling the mouse wheel. Try a few slots.",
            Gained(t => t.HotbarChanges, 2)),

        new TutorialStep("Open the inventory",
            k => $"Press {K("E")} to open your inventory. It holds every block in the game.",
            Gained(t => t.InventoryOpens, 1)),

        new TutorialStep("Fill a hotbar slot",
            k => "Point at the NAND gate and either:\n" +
                 $"• press {K("1")}-{K("9")} to put it in that slot,\n" +
                 $"• double-click it ({K(k.InventorySelect)}) to put it in the selected slot,\n" +
                 $"• use {K(k.InventoryQuickSelect)} to put it in the first empty slot, or\n" +
                 "• drag it onto a slot.\n" +
                 $"Then close the inventory with {K("E")} or {K("Esc")}.",
            (now, start) => now.NandInHotbar && !now.InventoryOpen,
            k => $"Point at the NAND gate, then press {K("1")}-{K("9")}, double-click it, use {K(k.InventoryQuickSelect)} " +
                 $"or drag it onto a slot. Close the inventory with {K("E")} or {K("Esc")}."),

        new TutorialStep("Place a block",
            k => $"Select the Building Block (the plain cube), look at the ground and press {K(k.Place)} to place it. " +
                 "Blocks can go on any face of another block.",
            Gained(t => t.PlainBlocksPlaced, 1)),

        new TutorialStep("Break a block",
            k => $"Look at a block you placed and hold {K(k.Break)} until it breaks.",
            Gained(t => t.BlocksBroken, 1)),

        new TutorialStep("Constant Signal",
            k => "Place a Constant Signal. It is a switch whose signal is either ON or OFF. " +
                 "Circuit parts face the way you are looking when you place them, and a Constant Signal " +
                 "sends its signal out of its front and back faces.",
            Gained(t => t.SourcesPlaced, 1)),

        new TutorialStep("Flip the switch",
            k => $"Look at your Constant Signal and press {K(k.Interact)} to switch it ON and OFF." +
                 (k.PlaceAlsoInteracts
                     ? $"\n\nTo place a block against it instead, hold {K(k.Crouch)} while you press {K(k.Place)}."
                     : ""),
            Gained(t => t.SourceToggles, 1)),

        new TutorialStep("LED",
            k => "Place an LED. It lights up when the signal reaching it is ON.",
            Gained(t => t.LedsPlaced, 1)),

        new TutorialStep("Wiring to a Constant Signal",
            k => k.PlaceAlsoInteracts
                ? $"With the Wire selected, {K(k.Place)} on most blocks (an LED, a gate pin, another wire or the ground) " +
                  "starts or finishes a wire.\n\n" +
                  $"A Constant Signal is different: {K(k.Place)} also flips its switch (it is the Interact control too), " +
                  "so pressing it on a Constant Signal turns the signal ON or OFF instead of connecting the wire. " +
                  "To start or finish a wire on a " +
                  $"Constant Signal, hold {K(k.Crouch)} while you press {K(k.Place)} on its front or back face.\n\n" +
                  $"Press {K("Enter")} to continue."
                : $"With the Wire selected, {K(k.Place)} starts or finishes a wire on any block: an LED, a gate pin, " +
                  $"another wire, the ground, or the front or back face of a Constant Signal.\n\n" +
                  $"You flip a Constant Signal with {K(k.Interact)}. Because that is a different control from " +
                  $"{K(k.Place)}, you don't need to hold {K(k.Crouch)} to wire to one.\n\n" +
                  $"Press {K("Enter")} to continue."),

        new TutorialStep("Connect with a wire",
            k => (k.PlaceAlsoInteracts
                     ? $"Select the Wire. Hold {K(k.Crouch)} and press {K(k.Place)} on the front or back face of your " +
                       $"Constant Signal, then let go of {K(k.Crouch)} and press {K(k.Place)} on your LED. "
                     : $"Select the Wire. Press {K(k.Place)} on the front or back face of your Constant Signal, then " +
                       "on your LED. ") +
                 "The wire finds its own path. Turn the signal ON to light the LED.\n" +
                 "• Start on an existing wire to branch off it.\n" +
                 $"• {K(k.Pause)} or {K(k.Break)} cancels a wire you have started.",
            (now, start) => now.PlayerLedLit),

        new TutorialStep("Wire colors",
            k => "A wire's color shows the signal on it:\n" +
                 "• Gray: OFF.\n" +
                 "• Yellow: ON.\n" +
                 "• Dark red: an error. Two sources or gate outputs are driving the same wire, so the wire can't " +
                 "tell which signal to carry. Give each one its own wire and join them through a gate such as OR or AND.\n\n" +
                 $"Break a wire with {K(k.Break)}, just like any other block.\n\n" +
                 $"Press {K("Enter")} to continue."),

        new TutorialStep("Lay a straight wire",
            k => $"With the Wire selected, look at a block face, hold {K(k.ManualWire)} and turn to sweep " +
                 "along the row you want. Let go to place a straight row of wire.",
            Gained(t => t.WireRowsPlaced, 1)),

        new TutorialStep("Delete a wire run",
            k => $"Look at a wire and press {K(k.DeleteWire)}. The whole run is removed, up to the next junction.",
            Gained(t => t.WireRunsDeleted, 1)),

        new TutorialStep("The gate row",
            k => "Walk to the row of logic gates with signs above them, in front of where you started.",
            (now, start) => now.NearGateRow),

        new TutorialStep("Try every gate",
            k => "A gate's inputs are on its back and its output is on its front. Each gate here has " +
                 "switches on its inputs and an LED on its output.\n\n" +
                 $"Flip the switches with {K(k.Interact)} and watch the LEDs. The signs tell you when each output is ON.",
            Gained(t => t.GateRowToggles, 4)),

        new TutorialStep("The Clock",
            k => "At the end of the row is a Clock. It switches itself ON and OFF once a second, so its LED blinks. " +
                 "Use a Clock for circuits that change over time.\n\n" +
                 $"Press {K("Enter")} to continue."),

        new TutorialStep("Packaging wand",
            k => $"Open the inventory with {K("E")}, put the Packaging wand in your hotbar and select it. " +
                 "The wand turns a circuit into a single block you can reuse.",
            (now, start) => now.WandSelected,
            k => $"Point at the Packaging wand, then press {K("1")}-{K("9")}, double-click it, use {K(k.InventoryQuickSelect)} " +
                 $"or drag it onto a slot. Close the inventory with {K("E")} and select the wand."),

        new TutorialStep("Make a package",
            k => $"With the wand, press {K(k.Place)} on one corner of a circuit and then on the opposite corner. " +
                 "Try one gate from the row with its wires, leaving its switches and LED outside the box.\n\n" +
                 "In the window that opens, name the package, rename or move its pins, and choose Create package. " +
                 "The new block appears in your inventory.\n" +
                 "• Box not right? Choose Back instead: the window closes and your first corner stays, so pick a " +
                 "different second corner to resize the box.\n" +
                 $"• {K(k.Break)} clears the corners you picked, to stop packaging.",
            Gained(t => t.PackagesCreated, 1)),

        new TutorialStep("Pause menu",
            k => $"Press {K(k.Pause)} to open the pause menu. From there you can:\n" +
                 "• change the tick speed (how fast circuits update),\n" +
                 "• open Settings to change controls, video and accessibility options,\n" +
                 "• restore Backups or Download the world as a file,\n" +
                 "• Save & Exit to the main menu.\n" +
                 $"Choose Resume or press {K(k.Pause)} again to come back.",
            Gained(t => t.Resumes, 1)),

        new TutorialStep("You're ready",
            k => "You know every control in Silicon Sandbox. Keep building here if you like: the tutorial world " +
                 "starts fresh each time you open it. To build a world that is saved, choose Save & Exit, " +
                 "then Play > New Project on the main menu.\n\n" +
                 $"Press {K("Enter")} to close this panel."),
    };
}
