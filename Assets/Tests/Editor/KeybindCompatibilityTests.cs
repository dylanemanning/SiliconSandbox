using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

public class KeybindCompatibilityTests
{
    private static readonly string[] PreferenceKeys =
    {
        "Keybind.MoveForward", "Keybind.MoveBackward", "Keybind.MoveLeft", "Keybind.MoveRight",
        "Keybind.Jump", "Keybind.FlyDown", "Keybind.Sprint", "Keybind.Pause",
        "Keybind.PlaceMouseButton", "Keybind.BreakMouseButton",
        KeybindSettings.InteractBindingPreference, KeybindSettings.ManualWirePreference,
        KeybindSettings.DeleteWireRunPreference, KeybindSettings.InventorySelectPreference,
        KeybindSettings.InventoryQuickSelectPreference
    };

    private readonly Dictionary<string, object> savedPreferences = new Dictionary<string, object>();
    private Dictionary<ControlAction, WireMouseChord> bindings;

    private static IEnumerable<string> AllPreferenceKeys()
    {
        foreach (string key in PreferenceKeys)
        {
            yield return key;
            yield return key + "Binding";
        }
    }

    [SetUp]
    public void SetUp()
    {
        savedPreferences.Clear();
        foreach (string key in AllPreferenceKeys())
        {
            if (!PlayerPrefs.HasKey(key)) continue;
            const string missing = "\u0000";
            string text = PlayerPrefs.GetString(key, missing);
            savedPreferences[key] = text != missing ? (object)text : PlayerPrefs.GetInt(key);
            PlayerPrefs.DeleteKey(key);
        }

        bindings = new Dictionary<ControlAction, WireMouseChord>();
        foreach (ControlAction action in KeybindSettings.AllActions)
            bindings[action] = KeybindSettings.DefaultBinding(action);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (string key in AllPreferenceKeys()) PlayerPrefs.DeleteKey(key);
        foreach (var pair in savedPreferences)
        {
            if (pair.Value is string text) PlayerPrefs.SetString(pair.Key, text);
            else PlayerPrefs.SetInt(pair.Key, (int)pair.Value);
        }
        PlayerPrefs.Save();
    }

    private string ErrorFor(ControlAction action, WireMouseChord binding) =>
        KeybindSettings.GetBindingError(action, binding, other => bindings[other]);

    private static WireMouseChord KeyBinding(Key key) => new WireMouseChord { Key = key };
    private static WireMouseChord Mouse(int button) => new WireMouseChord { MouseButton = button };

    [Test]
    public void DefaultControlsHaveNoConflicts()
    {
        foreach (ControlAction action in KeybindSettings.AllActions)
            Assert.That(ErrorFor(action, bindings[action]), Is.Null, action.ToString());
    }

    [Test]
    public void PlaceAndInteractMayShareAButtonButOtherControlsMayNot()
    {
        Assert.That(ErrorFor(ControlAction.Interact, KeyBinding(Key.F)), Is.Null);
        bindings[ControlAction.Interact] = KeyBinding(Key.F);
        Assert.That(ErrorFor(ControlAction.Place, KeyBinding(Key.F)), Is.Null, "Place and Interact are compatible.");

        Assert.That(ErrorFor(ControlAction.Jump, KeyBinding(Key.W)), Does.Contain("Move forward"));
        Assert.That(ErrorFor(ControlAction.Break, Mouse(1)), Does.Contain("Place"));
        Assert.That(ErrorFor(ControlAction.Sprint, KeyBinding(Key.F)), Does.Contain("Interact"));
        Assert.That(ErrorFor(ControlAction.Pause, KeyBinding(Key.Space)), Does.Contain("Jump"));
    }

    [Test]
    public void InventoryControlsMayReuseGameplayInputsExceptPause()
    {
        // The inventory blocks gameplay input while it is open, and gameplay never sees inventory input.
        Assert.That(ErrorFor(ControlAction.InventorySelect, KeyBinding(Key.W)), Is.Null);
        Assert.That(ErrorFor(ControlAction.Break, Mouse(0)), Is.Null, "Break and Inventory select share Left Click.");

        // Pause also closes the inventory, so it may not share an inventory control.
        bindings[ControlAction.Pause] = KeyBinding(Key.P);
        Assert.That(ErrorFor(ControlAction.InventorySelect, KeyBinding(Key.P)), Does.Contain("Pause"));
        Assert.That(ErrorFor(ControlAction.InventoryQuickSelect, new WireMouseChord { Key = Key.P, Shift = true }), Does.Contain("Pause"));
    }

    [Test]
    public void ModifiedWireShortcutsMayShareMouseActionsOnly()
    {
        Assert.That(ErrorFor(ControlAction.ManualWire, new WireMouseChord { MouseButton = 0, Control = true }), Is.Null,
            "The wire shortcut consumes the click before Break runs.");
        Assert.That(ErrorFor(ControlAction.ManualWire, Mouse(0)), Does.Contain("Break"));
        Assert.That(ErrorFor(ControlAction.DeleteWireRun, new WireMouseChord { Key = Key.W, Alt = true }), Does.Contain("Move forward"));
        // Crouch (Shift) + Place places against interactive blocks.
        Assert.That(ErrorFor(ControlAction.ManualWire, new WireMouseChord { MouseButton = 1, Shift = true }), Does.Contain("Place"));

        bindings[ControlAction.ManualWire] = new WireMouseChord { MouseButton = 1, Control = true };
        bindings[ControlAction.Sprint] = KeyBinding(Key.RightCtrl);
        Assert.That(ErrorFor(ControlAction.Crouch, KeyBinding(Key.LeftCtrl)), Does.Contain("Manual wire"));
        Assert.That(ErrorFor(ControlAction.DeleteWireRun, new WireMouseChord { MouseButton = 1, Control = true }), Does.Contain("Manual wire"));
        Assert.That(ErrorFor(ControlAction.DeleteWireRun, new WireMouseChord { MouseButton = 1, Alt = true }), Is.Null);
    }

    [Test]
    public void PlainControlOnAModifierKeyCannotShareAChordModifier()
    {
        bindings[ControlAction.ManualWire] = new WireMouseChord { Key = Key.R, Alt = true };
        Assert.That(ErrorFor(ControlAction.Jump, KeyBinding(Key.LeftAlt)), Does.Contain("Manual wire"));
        Assert.That(ErrorFor(ControlAction.Sprint, KeyBinding(Key.LeftAlt)), Is.Null, "Sprint only changes movement while held.");
    }

    [Test]
    public void AnyControlAcceptsKeysAndEveryMouseButton()
    {
        bindings[ControlAction.Break] = KeyBinding(Key.G);
        bindings[ControlAction.Place] = KeyBinding(Key.F);
        bindings[ControlAction.Interact] = KeyBinding(Key.F);
        bindings[ControlAction.InventorySelect] = Mouse(2);
        foreach (int button in new[] { 0, 1, 2, 3, 4 })
            Assert.That(ErrorFor(ControlAction.Jump, Mouse(button)), Is.Null, WireMouseChord.MouseButtonName(button));
        Assert.That(ErrorFor(ControlAction.Pause, Mouse(4)), Is.Null);
        Assert.That(ErrorFor(ControlAction.Jump, Mouse(5)), Is.Not.Null);
        Assert.That(Mouse(3).ToString(), Is.EqualTo("Mouse Back"));
        Assert.That(Mouse(4).ToString(), Is.EqualTo("Mouse Forward"));
    }

    [Test]
    public void FixedGameKeysAreReserved()
    {
        Assert.That(ErrorFor(ControlAction.Jump, KeyBinding(Key.E)), Does.Contain("inventory"));
        Assert.That(ErrorFor(ControlAction.Place, KeyBinding(Key.Digit3)), Does.Contain("hotbar"));
        Assert.That(ErrorFor(ControlAction.Jump, KeyBinding(Key.Escape)), Does.Contain("Escape"));
        Assert.That(ErrorFor(ControlAction.Pause, KeyBinding(Key.Escape)), Is.Null);
        Assert.That(ErrorFor(ControlAction.Jump, new WireMouseChord { Key = Key.J, Control = true }), Does.Contain("modifier"));
    }

    [Test]
    public void DraftChangesAreSavedOnlyBySave()
    {
        var draft = new KeybindDraft();
        Assert.That(draft.TrySet(ControlAction.Place, KeyBinding(Key.F), out _), Is.True);
        Assert.That(draft.TrySet(ControlAction.Jump, Mouse(3), out _), Is.True);
        Assert.That(draft.HasChanges, Is.True);
        Assert.That(KeybindSettings.GetBinding(ControlAction.Place), Is.EqualTo(Mouse(1)), "Nothing changes before Save.");

        Assert.That(draft.TrySet(ControlAction.Break, KeyBinding(Key.F), out string error), Is.False);
        Assert.That(error, Does.Contain("Place"), "Conflicts are checked against unsaved changes.");

        draft.Save();
        Assert.That(KeybindSettings.GetBinding(ControlAction.Place), Is.EqualTo(KeyBinding(Key.F)));
        Assert.That(KeybindSettings.GetBinding(ControlAction.Jump), Is.EqualTo(Mouse(3)));
        Assert.That(KeybindSettings.PlaceMouseButton, Is.EqualTo(-1));
        Assert.That(KeybindSettings.Jump, Is.EqualTo(Key.None));
        Assert.That(new KeybindDraft().HasChanges, Is.False);
    }

    [Test]
    public void OlderIntegerSavesStillLoadAndRestoringDefaultsClearsThem()
    {
        PlayerPrefs.SetInt("Keybind.MoveForward", (int)Key.I);
        PlayerPrefs.SetInt("Keybind.PlaceMouseButton", 2);
        Assert.That(KeybindSettings.GetBinding(ControlAction.MoveForward), Is.EqualTo(KeyBinding(Key.I)));
        Assert.That(KeybindSettings.GetBinding(ControlAction.Place), Is.EqualTo(Mouse(2)));

        var draft = new KeybindDraft();
        Assert.That(draft.TrySet(ControlAction.MoveForward, KeyBinding(Key.W), out _), Is.True);
        draft.Save();
        Assert.That(PlayerPrefs.HasKey("Keybind.MoveForward"), Is.False, "A default binding needs no saved value.");
    }

    [Test]
    public void RestoringWireDefaultsReportsAConflictAndChangesNothing()
    {
        var draft = new KeybindDraft();
        Assert.That(draft.TrySet(ControlAction.ManualWire, KeyBinding(Key.G), out _), Is.True);
        Assert.That(draft.TrySet(ControlAction.Jump, KeyBinding(Key.R), out _), Is.True);
        Assert.That(draft.TryRestoreDefaults(KeybindSettings.WireAndInventoryActions, out string error), Is.False);
        Assert.That(error, Does.Contain("Jump"));
        Assert.That(draft[ControlAction.ManualWire], Is.EqualTo(KeyBinding(Key.G)));
    }
}
