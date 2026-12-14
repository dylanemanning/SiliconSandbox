using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// One control binding: a keyboard key or a mouse button, with optional held
/// modifiers. Every control in the Controls menu is stored as one of these;
/// only the wire and inventory actions use the modifiers.
/// </summary>
[Serializable]
public struct WireMouseChord : IEquatable<WireMouseChord>
{
    public const int MouseButtonCount = 5;

    // Key.None selects MouseButton: 0 left, 1 right, 2 middle, 3 back, 4 forward.
    public int MouseButton;
    public Key Key;
    public bool Control, Shift, Alt;

    public static bool ControlHeld => KeybindSettings.IsPressed(UnityEngine.InputSystem.Key.LeftCtrl) || KeybindSettings.IsPressed(UnityEngine.InputSystem.Key.RightCtrl);
    public static bool ShiftHeld => KeybindSettings.IsPressed(UnityEngine.InputSystem.Key.LeftShift) || KeybindSettings.IsPressed(UnityEngine.InputSystem.Key.RightShift);
    public static bool AltHeld => KeybindSettings.IsPressed(UnityEngine.InputSystem.Key.LeftAlt) || KeybindSettings.IsPressed(UnityEngine.InputSystem.Key.RightAlt);

    public bool IsMouse => Key == UnityEngine.InputSystem.Key.None;
    public bool HasModifiers => Control || Shift || Alt;
    public bool ModifiersMatch() => Control == ControlHeld && Shift == ShiftHeld && Alt == AltHeld;
    public bool SameModifiers(WireMouseChord other) => Control == other.Control && Shift == other.Shift && Alt == other.Alt;
    /// <summary>True when both bindings use the same key or mouse button, whatever their modifiers.</summary>
    public bool SamePrimary(WireMouseChord other) => Key == other.Key && (!IsMouse || MouseButton == other.MouseButton);

    public bool PrimaryIsPressed() => IsMouse
        ? KeybindSettings.IsMouseButtonPressed(MouseButton) : KeybindSettings.IsPressed(Key);
    public bool PrimaryWasPressedThisFrame() => IsMouse
        ? KeybindSettings.WasMouseButtonPressedThisFrame(MouseButton) : KeybindSettings.WasPressedThisFrame(Key);
    public bool IsPressed() => ModifiersMatch() && PrimaryIsPressed();
    public bool WasPressedThisFrame() => ModifiersMatch() && PrimaryWasPressedThisFrame();
    public bool WasReleasedThisFrame()
    {
        if (!IsMouse) return Keyboard.current != null && Keyboard.current[Key].wasReleasedThisFrame;
        ButtonControl button = KeybindSettings.GetMouseButton(MouseButton);
        return button != null && button.wasReleasedThisFrame;
    }

    public bool Equals(WireMouseChord other) => SamePrimary(other) && SameModifiers(other);
    public override bool Equals(object value) => value is WireMouseChord other && Equals(other);
    public override int GetHashCode() => ((int)Key * 31 + (IsMouse ? MouseButton : 0)) * 8 +
        (Control ? 1 : 0) + (Shift ? 2 : 0) + (Alt ? 4 : 0);
    public override string ToString() => (Control ? "Ctrl + " : "") + (Shift ? "Shift + " : "") + (Alt ? "Alt + " : "") +
        (IsMouse ? MouseButtonName(MouseButton) : Key.ToString());

    public static string MouseButtonName(int button)
    {
        switch (button)
        {
            case 0: return "Left Click";
            case 1: return "Right Click";
            case 2: return "Middle Click";
            case 3: return "Mouse Back";
            case 4: return "Mouse Forward";
            default: return "Mouse " + button;
        }
    }
}

/// <summary>Every control the player can rebind in the Controls menu.</summary>
public enum ControlAction
{
    MoveForward,
    MoveBackward,
    MoveLeft,
    MoveRight,
    Jump,
    Crouch,
    Sprint,
    Pause,
    Place,
    Break,
    Interact,
    ManualWire,
    DeleteWireRun,
    InventorySelect,
    InventoryQuickSelect,
    SignalVisibility
}

public static class KeybindSettings
{
    public const string ManualWirePreference = "Keybind.ManualWire";
    public const string DeleteWireRunPreference = "Keybind.DeleteWireRun";
    public const string InteractBindingPreference = "Keybind.InteractBinding";
    public const string InventorySelectPreference = "Keybind.InventorySelect";
    public const string InventoryQuickSelectPreference = "Keybind.InventoryQuickSelect";
    private const string MoveForwardKey = "Keybind.MoveForward";
    private const string MoveBackwardKey = "Keybind.MoveBackward";
    private const string MoveLeftKey = "Keybind.MoveLeft";
    private const string MoveRightKey = "Keybind.MoveRight";
    private const string JumpKey = "Keybind.Jump";
    private const string FlyDownKey = "Keybind.FlyDown";
    private const string SprintKey = "Keybind.Sprint";
    private const string PauseKey = "Keybind.Pause";
    private const string SignalVisibilityKey = "Keybind.SignalVisibility";
    private const string PlaceMouseButtonKey = "Keybind.PlaceMouseButton";
    private const string BreakMouseButtonKey = "Keybind.BreakMouseButton";

    public static readonly ControlAction[] AllActions = (ControlAction[])Enum.GetValues(typeof(ControlAction));
    public static readonly ControlAction[] WireAndInventoryActions =
        { ControlAction.ManualWire, ControlAction.DeleteWireRun, ControlAction.InventorySelect, ControlAction.InventoryQuickSelect };

    [Flags]
    private enum ControlContext { Gameplay = 1, Inventory = 2 }

    // ---- Reading bindings -------------------------------------------------

    public static WireMouseChord GetBinding(ControlAction action)
    {
        WireMouseChord fallback = DefaultBinding(action);
        string json = PlayerPrefs.GetString(JsonPreference(action), "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                WireMouseChord saved = JsonUtility.FromJson<WireMouseChord>(json);
                return GetStructuralError(action, saved) == null ? saved : fallback;
            }
            catch (ArgumentException) { return fallback; }
        }

        string legacy = LegacyPreference(action);
        if (legacy == null || !PlayerPrefs.HasKey(legacy)) return fallback;
        int value = PlayerPrefs.GetInt(legacy);
        // Place and Break were saved as mouse button numbers; the others as keys.
        WireMouseChord binding = IsMouseDefault(action)
            ? new WireMouseChord { MouseButton = value }
            : new WireMouseChord { Key = (Key)value };
        return GetStructuralError(action, binding) == null ? binding : fallback;
    }

    public static WireMouseChord DefaultBinding(ControlAction action)
    {
        switch (action)
        {
            case ControlAction.MoveForward: return new WireMouseChord { Key = Key.W };
            case ControlAction.MoveBackward: return new WireMouseChord { Key = Key.S };
            case ControlAction.MoveLeft: return new WireMouseChord { Key = Key.A };
            case ControlAction.MoveRight: return new WireMouseChord { Key = Key.D };
            case ControlAction.Jump: return new WireMouseChord { Key = Key.Space };
            case ControlAction.Crouch: return new WireMouseChord { Key = Key.LeftShift };
            case ControlAction.Sprint: return new WireMouseChord { Key = Key.LeftCtrl };
            case ControlAction.Pause: return new WireMouseChord { Key = Key.Escape };
            case ControlAction.Place: return new WireMouseChord { MouseButton = 1 };
            case ControlAction.Break: return new WireMouseChord { MouseButton = 0 };
            // Right click, like opening a block in Minecraft. Holding Crouch skips
            // interaction so the same click places the selected block instead.
            case ControlAction.Interact: return new WireMouseChord { MouseButton = 1 };
            // Temporary single-key defaults until the combination-binding UI is improved.
            case ControlAction.ManualWire: return new WireMouseChord { Key = Key.R };
            case ControlAction.DeleteWireRun: return new WireMouseChord { Key = Key.T };
            case ControlAction.InventorySelect: return new WireMouseChord { MouseButton = 0 };
            case ControlAction.InventoryQuickSelect: return new WireMouseChord { MouseButton = 0, Shift = true };
            case ControlAction.SignalVisibility: return new WireMouseChord { Key = Key.Tab };
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    /// <summary>Wire and inventory actions are chords: their held modifiers must match exactly.</summary>
    public static bool AllowsModifiers(ControlAction action) =>
        action == ControlAction.ManualWire || action == ControlAction.DeleteWireRun ||
        action == ControlAction.InventorySelect || action == ControlAction.InventoryQuickSelect;

    public static string DisplayName(ControlAction action)
    {
        switch (action)
        {
            case ControlAction.MoveForward: return "Move forward";
            case ControlAction.MoveBackward: return "Move backward";
            case ControlAction.MoveLeft: return "Move left";
            case ControlAction.MoveRight: return "Move right";
            case ControlAction.Jump: return "Jump";
            case ControlAction.Crouch: return "Crouch / Fly down";
            case ControlAction.Sprint: return "Sprint";
            case ControlAction.Pause: return "Pause";
            case ControlAction.Place: return "Place";
            case ControlAction.Break: return "Break";
            case ControlAction.Interact: return "Interact";
            case ControlAction.ManualWire: return "Manual wire";
            case ControlAction.DeleteWireRun: return "Delete wire run";
            case ControlAction.InventorySelect: return "Inventory select";
            case ControlAction.InventoryQuickSelect: return "Inventory quick select";
            case ControlAction.SignalVisibility: return "Toggle signal labels";
            default: return action.ToString();
        }
    }

    /// <summary>Held: plain controls ignore modifiers (Sprint and Crouch are often held with them).</summary>
    public static bool IsHeld(ControlAction action)
    {
        WireMouseChord binding = GetBinding(action);
        return AllowsModifiers(action) ? binding.IsPressed() : binding.PrimaryIsPressed();
    }

    public static bool WasPressedThisFrame(ControlAction action)
    {
        WireMouseChord binding = GetBinding(action);
        return AllowsModifiers(action) ? binding.WasPressedThisFrame() : binding.PrimaryWasPressedThisFrame();
    }

    // Key-only views kept for existing callers; Key.None when the control is a mouse button.
    public static Key MoveForward => KeyOf(ControlAction.MoveForward);
    public static Key MoveBackward => KeyOf(ControlAction.MoveBackward);
    public static Key MoveLeft => KeyOf(ControlAction.MoveLeft);
    public static Key MoveRight => KeyOf(ControlAction.MoveRight);
    public static Key Jump => KeyOf(ControlAction.Jump);
    /// <summary>Crouch while walking; descend while flying.</summary>
    public static Key FlyDown => KeyOf(ControlAction.Crouch);
    public static Key Sprint => KeyOf(ControlAction.Sprint);
    public static Key Pause => KeyOf(ControlAction.Pause);
    public static Key SignalVisibility => KeyOf(ControlAction.SignalVisibility);
    /// <summary>Mouse button for Place, or -1 when Place is bound to a key.</summary>
    public static int PlaceMouseButton => MouseButtonOf(ControlAction.Place);
    /// <summary>Mouse button for Break, or -1 when Break is bound to a key.</summary>
    public static int BreakMouseButton => MouseButtonOf(ControlAction.Break);

    public static WireMouseChord InteractBinding => GetBinding(ControlAction.Interact);
    public static WireMouseChord DefaultInteract => DefaultBinding(ControlAction.Interact);
    public static bool InteractPressedThisFrame() => WasPressedThisFrame(ControlAction.Interact);
    public static bool CrouchHeld => IsHeld(ControlAction.Crouch);

    /// <summary>In the inventory: double-click puts an item in the selected hotbar slot; hold to drag it.</summary>
    public static WireMouseChord InventorySelectBinding => GetBinding(ControlAction.InventorySelect);
    /// <summary>In the inventory: puts an item in the leftmost empty hotbar slot (slot 9 when full).</summary>
    public static WireMouseChord InventoryQuickSelectBinding => GetBinding(ControlAction.InventoryQuickSelect);
    public static WireMouseChord DefaultInventorySelect => DefaultBinding(ControlAction.InventorySelect);
    public static WireMouseChord DefaultInventoryQuickSelect => DefaultBinding(ControlAction.InventoryQuickSelect);

    public static WireMouseChord ManualWireBinding => GetBinding(ControlAction.ManualWire);
    public static WireMouseChord DeleteWireRunBinding => GetBinding(ControlAction.DeleteWireRun);
    public static WireMouseChord DefaultManualWire => DefaultBinding(ControlAction.ManualWire);
    public static WireMouseChord DefaultDeleteWireRun => DefaultBinding(ControlAction.DeleteWireRun);

    public static bool IsWirePrimaryKey(Key key) => ManualWireBinding.Key == key || DeleteWireRunBinding.Key == key;

    private static Key KeyOf(ControlAction action) => GetBinding(action).Key;

    private static int MouseButtonOf(ControlAction action)
    {
        WireMouseChord binding = GetBinding(action);
        return binding.IsMouse ? binding.MouseButton : -1;
    }

    // ---- Validation ---------------------------------------------------------

    /// <summary>
    /// Returns why <paramref name="binding"/> cannot be used for <paramref name="action"/>
    /// while the other controls are bound as <paramref name="current"/> reports, or null.
    /// </summary>
    public static string GetBindingError(ControlAction action, WireMouseChord binding, Func<ControlAction, WireMouseChord> current)
    {
        string error = GetStructuralError(action, binding);
        if (error != null) return error;

        WireMouseChord Lookup(ControlAction other) => other == action ? binding : current(other);
        foreach (ControlAction other in AllActions)
        {
            if (other == action) continue;
            if (!CanShare(action, binding, other, current(other), Lookup))
                return $"{binding} is already used by {DisplayName(other)}.";
        }

        // Crouch + Place places a block against interactive blocks; a new Crouch
        // key must not turn that combination into a wire shortcut.
        if (action == ControlAction.Crouch)
        {
            foreach (ControlAction chord in new[] { ControlAction.ManualWire, ControlAction.DeleteWireRun })
                if (!CanShare(chord, current(chord), ControlAction.Place, current(ControlAction.Place), Lookup))
                    return $"Crouch + {DisplayName(ControlAction.Place)} would trigger {DisplayName(chord)}.";
        }
        return null;
    }

    /// <summary>
    /// Two controls can share a key or mouse button only where the game already tells
    /// them apart:
    /// - controls used only in the inventory never fire during gameplay, and the reverse;
    /// - Place and Interact: Interact toggles a targeted Constant Signal and otherwise the
    ///   same press places the selected block (Crouch skips Interact);
    /// - a wire shortcut that needs a modifier may share Place, Break or Interact's button,
    ///   because the wire action consumes that press before the others run;
    /// - two chord controls differ when their modifiers differ.
    /// Everything else would make one press do two unrelated things.
    /// </summary>
    private static bool CanShare(ControlAction a, WireMouseChord aBinding, ControlAction b, WireMouseChord bBinding,
        Func<ControlAction, WireMouseChord> current)
    {
        if ((ContextOf(a) & ContextOf(b)) == 0) return true;

        bool aChord = AllowsModifiers(a), bChord = AllowsModifiers(b);
        if (!aChord || !bChord)
        {
            // A plain control bound to a modifier key fires whenever a chord holds that modifier.
            ControlAction plain = aChord ? b : a;
            WireMouseChord plainBinding = aChord ? bBinding : aBinding;
            WireMouseChord other = aChord ? aBinding : bBinding;
            if ((aChord || bChord) && UsesModifierKey(other, plainBinding.Key) && !IsMovementModifier(plain))
                return false;
        }

        if (!aBinding.SamePrimary(bBinding)) return true;
        if (aChord && bChord) return !aBinding.SameModifiers(bBinding);
        if (aChord || bChord)
        {
            ControlAction chord = aChord ? a : b, plain = aChord ? b : a;
            WireMouseChord chordBinding = aChord ? aBinding : bBinding;
            if (!chordBinding.HasModifiers || ContextOf(chord) != ControlContext.Gameplay) return false;
            if (plain != ControlAction.Place && plain != ControlAction.Break && plain != ControlAction.Interact) return false;
            return plain != ControlAction.Place || !UsesModifierKey(chordBinding, current(ControlAction.Crouch).Key);
        }
        return (a == ControlAction.Place && b == ControlAction.Interact) ||
               (a == ControlAction.Interact && b == ControlAction.Place);
    }

    private static bool IsMovementModifier(ControlAction action) =>
        action == ControlAction.Sprint || action == ControlAction.Crouch;

    private static bool UsesModifierKey(WireMouseChord chord, Key key)
    {
        if (key == Key.LeftCtrl || key == Key.RightCtrl) return chord.Control;
        if (key == Key.LeftShift || key == Key.RightShift) return chord.Shift;
        if (key == Key.LeftAlt || key == Key.RightAlt) return chord.Alt;
        return false;
    }

    private static ControlContext ContextOf(ControlAction action)
    {
        if (action == ControlAction.Pause) return ControlContext.Gameplay | ControlContext.Inventory;
        if (action == ControlAction.InventorySelect || action == ControlAction.InventoryQuickSelect) return ControlContext.Inventory;
        return ControlContext.Gameplay;
    }

    /// <summary>Checks the binding on its own: supported input, modifiers, and fixed game keys.</summary>
    private static string GetStructuralError(ControlAction action, WireMouseChord binding)
    {
        if (!Enum.IsDefined(typeof(Key), binding.Key)) return "Choose a supported key or mouse button.";
        if (binding.IsMouse && (binding.MouseButton < 0 || binding.MouseButton >= WireMouseChord.MouseButtonCount))
            return "Choose a supported key or mouse button.";
        if (binding.HasModifiers && !AllowsModifiers(action)) return $"{DisplayName(action)} cannot use modifier keys.";
        if (AllowsModifiers(action) && IsModifier(binding.Key)) return "Hold modifiers together with another key or mouse button.";

        Key key = binding.Key;
        if (key == Key.Escape && action != ControlAction.Pause) return "Escape is reserved for cancelling and closing menus.";
        if (key == Key.E) return "E is reserved for opening the inventory.";
        if (key >= Key.Digit1 && key <= Key.Digit9) return $"{key.ToString().Substring(5)} is reserved for the hotbar.";
        return null;
    }

    public static bool IsModifier(Key key) => key == Key.LeftCtrl || key == Key.RightCtrl ||
        key == Key.LeftShift || key == Key.RightShift || key == Key.LeftAlt || key == Key.RightAlt ||
        key == Key.LeftMeta || key == Key.RightMeta;

    // ---- Writing bindings ---------------------------------------------------

    /// <summary>Validates against the saved controls, then saves the binding immediately.</summary>
    public static bool TrySetBinding(ControlAction action, WireMouseChord binding, out string error)
    {
        error = GetBindingError(action, binding, GetBinding);
        if (error != null) return false;
        WriteBinding(action, binding);
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>Stores a binding without calling PlayerPrefs.Save.</summary>
    public static void WriteBinding(ControlAction action, WireMouseChord binding)
    {
        string json = JsonPreference(action), legacy = LegacyPreference(action);
        if (binding.Equals(DefaultBinding(action)))
        {
            PlayerPrefs.DeleteKey(json);
            if (legacy != null) PlayerPrefs.DeleteKey(legacy);
            return;
        }

        // Keep the original integer format when it can hold the binding, so saves
        // from before mouse/key rebinding keep working both ways.
        bool fitsLegacy = legacy != null && !binding.HasModifiers && binding.IsMouse == IsMouseDefault(action);
        if (fitsLegacy)
        {
            PlayerPrefs.SetInt(legacy, binding.IsMouse ? binding.MouseButton : (int)binding.Key);
            PlayerPrefs.DeleteKey(json);
        }
        else
        {
            PlayerPrefs.SetString(json, JsonUtility.ToJson(binding));
            if (legacy != null) PlayerPrefs.DeleteKey(legacy);
        }
    }

    public static bool TrySetWireBinding(bool manual, WireMouseChord binding, out string error) =>
        TrySetBinding(manual ? ControlAction.ManualWire : ControlAction.DeleteWireRun, binding, out error);

    public static bool TrySetInventoryBinding(bool quickSelect, WireMouseChord binding, out string error) =>
        TrySetBinding(quickSelect ? ControlAction.InventoryQuickSelect : ControlAction.InventorySelect, binding, out error);

    public static bool TrySetInteractBinding(WireMouseChord binding, out string error)
    {
        binding.Control = binding.Shift = binding.Alt = false;
        return TrySetBinding(ControlAction.Interact, binding, out error);
    }

    public static bool TrySetMouseButton(string settingKey, int button, out string error)
    {
        if (settingKey != PlaceMouseButtonKey && settingKey != BreakMouseButtonKey)
        {
            error = "Choose a supported mouse button.";
            return false;
        }
        ControlAction action = settingKey == PlaceMouseButtonKey ? ControlAction.Place : ControlAction.Break;
        return TrySetBinding(action, new WireMouseChord { MouseButton = button }, out error);
    }

    /// <summary>Writes a key without validation (used by tests and old callers).</summary>
    public static void SetKey(string settingKey, Key key)
    {
        PlayerPrefs.SetInt(settingKey, (int)key);
        PlayerPrefs.DeleteKey(settingKey + "Binding");
        PlayerPrefs.Save();
    }

    /// <summary>Writes a mouse button without validation (used by tests and old callers).</summary>
    public static void SetMouseButton(string settingKey, int button)
    {
        PlayerPrefs.SetInt(settingKey, button);
        if (settingKey == PlaceMouseButtonKey) PlayerPrefs.DeleteKey(JsonPreference(ControlAction.Place));
        if (settingKey == BreakMouseButtonKey) PlayerPrefs.DeleteKey(JsonPreference(ControlAction.Break));
        PlayerPrefs.Save();
    }

    public static void ResetBindings(IEnumerable<ControlAction> actions)
    {
        foreach (ControlAction action in actions)
        {
            PlayerPrefs.DeleteKey(JsonPreference(action));
            string legacy = LegacyPreference(action);
            if (legacy != null) PlayerPrefs.DeleteKey(legacy);
        }
        PlayerPrefs.Save();
    }

    public static void ResetAllBindings() => ResetBindings(AllActions);
    public static void ResetWireBindings() => ResetBindings(new[] { ControlAction.ManualWire, ControlAction.DeleteWireRun });
    public static void ResetInventoryBindings() => ResetBindings(new[] { ControlAction.InventorySelect, ControlAction.InventoryQuickSelect });

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    private static bool IsMouseDefault(ControlAction action) => DefaultBinding(action).IsMouse;

    private static string JsonPreference(ControlAction action)
    {
        switch (action)
        {
            case ControlAction.Interact: return InteractBindingPreference;
            case ControlAction.ManualWire: return ManualWirePreference;
            case ControlAction.DeleteWireRun: return DeleteWireRunPreference;
            case ControlAction.InventorySelect: return InventorySelectPreference;
            case ControlAction.InventoryQuickSelect: return InventoryQuickSelectPreference;
            // The key/mouse-button controls first saved an integer; a binding of the
            // other kind is stored next to it as JSON.
            default: return (LegacyPreference(action) ?? "Keybind." + action) + "Binding";
        }
    }

    private static string LegacyPreference(ControlAction action)
    {
        switch (action)
        {
            case ControlAction.MoveForward: return MoveForwardKey;
            case ControlAction.MoveBackward: return MoveBackwardKey;
            case ControlAction.MoveLeft: return MoveLeftKey;
            case ControlAction.MoveRight: return MoveRightKey;
            case ControlAction.Jump: return JumpKey;
            case ControlAction.Crouch: return FlyDownKey;
            case ControlAction.Sprint: return SprintKey;
            case ControlAction.Pause: return PauseKey;
            case ControlAction.Place: return PlaceMouseButtonKey;
            case ControlAction.Break: return BreakMouseButtonKey;
            case ControlAction.SignalVisibility: return SignalVisibilityKey;
            default: return null;
        }
    }

    // ---- Raw input ------------------------------------------------------------

    /// <summary>Holding Ctrl turns the scroll wheel into the flight-speed control.</summary>
    public static bool FlightSpeedModifierHeld => WireMouseChord.ControlHeld;

    /// <summary>
    /// Vertical scroll. macOS reports Shift + wheel as horizontal scrolling, so a
    /// horizontal value stands in when there is no vertical one (descending in
    /// flight holds Shift).
    /// </summary>
    public static float ReadScroll()
    {
        if (Mouse.current == null) return 0f;
        Vector2 scroll = Mouse.current.scroll.ReadValue();
        return scroll.y != 0f ? scroll.y : scroll.x;
    }

    /// <summary>Scroll intended for the hotbar: none while Ctrl adjusts flight speed.</summary>
    public static float ReadHotbarScroll() => FlightSpeedModifierHeld ? 0f : ReadScroll();

    public static bool IsPressed(Key key)
    {
        return key != Key.None && Keyboard.current != null && Keyboard.current[key].isPressed;
    }

    public static bool WasPressedThisFrame(Key key)
    {
        return key != Key.None && Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
    }

    public static ButtonControl GetMouseButton(int button)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return null;
        switch (button)
        {
            case 0: return mouse.leftButton;
            case 1: return mouse.rightButton;
            case 2: return mouse.middleButton;
            case 3: return mouse.backButton;
            case 4: return mouse.forwardButton;
            default: return null;
        }
    }

    public static bool IsMouseButtonPressed(int button)
    {
        ButtonControl control = GetMouseButton(button);
        return control != null && control.isPressed;
    }

    public static bool WasMouseButtonPressedThisFrame(int button)
    {
        ButtonControl control = GetMouseButton(button);
        return control != null && control.wasPressedThisFrame;
    }
}

/// <summary>
/// The Controls menu's working copy of every binding, used to check a change against
/// the other controls before <see cref="Save"/> writes it to the game's settings.
/// </summary>
public sealed class KeybindDraft
{
    private readonly Dictionary<ControlAction, WireMouseChord> bindings = new Dictionary<ControlAction, WireMouseChord>();

    public KeybindDraft()
    {
        foreach (ControlAction action in KeybindSettings.AllActions)
            bindings[action] = KeybindSettings.GetBinding(action);
    }

    public WireMouseChord this[ControlAction action] => bindings[action];

    public bool HasChanges
    {
        get
        {
            foreach (var pair in bindings)
                if (!pair.Value.Equals(KeybindSettings.GetBinding(pair.Key))) return true;
            return false;
        }
    }

    public bool TrySet(ControlAction action, WireMouseChord binding, out string error)
    {
        error = KeybindSettings.GetBindingError(action, binding, other => bindings[other]);
        if (error != null) return false;
        bindings[action] = binding;
        return true;
    }

    /// <summary>Restores the defaults of <paramref name="actions"/> together, or none of them.</summary>
    public bool TryRestoreDefaults(IEnumerable<ControlAction> actions, out string error)
    {
        var restored = new Dictionary<ControlAction, WireMouseChord>(bindings);
        var changed = new List<ControlAction>(actions);
        foreach (ControlAction action in changed) restored[action] = KeybindSettings.DefaultBinding(action);
        foreach (ControlAction action in changed)
        {
            error = KeybindSettings.GetBindingError(action, restored[action], other => restored[other]);
            if (error != null)
            {
                error = $"Could not restore {KeybindSettings.DisplayName(action)}: {error}";
                return false;
            }
        }
        foreach (ControlAction action in changed) bindings[action] = restored[action];
        error = null;
        return true;
    }

    public void Save()
    {
        foreach (var pair in bindings)
            if (!pair.Value.Equals(KeybindSettings.GetBinding(pair.Key)))
                KeybindSettings.WriteBinding(pair.Key, pair.Value);
        PlayerPrefs.Save();
    }
}
