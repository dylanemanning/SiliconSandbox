using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class ControlsMenuBindingTests : ProjectInputTestFixture
{
    private static readonly string[] PreferenceKeys =
    {
        "Keybind.MoveForward", "Keybind.MoveBackward", "Keybind.MoveLeft", "Keybind.MoveRight",
        "Keybind.Jump", "Keybind.FlyDown", "Keybind.Sprint", "Keybind.Pause",
        "Keybind.PlaceMouseButton", "Keybind.BreakMouseButton", "Keybind.SignalVisibility",
        KeybindSettings.InteractBindingPreference, KeybindSettings.ManualWirePreference,
        KeybindSettings.DeleteWireRunPreference, KeybindSettings.InventorySelectPreference,
        KeybindSettings.InventoryQuickSelectPreference
    };

    private readonly Dictionary<string, object> savedPreferences = new Dictionary<string, object>();
    private Keyboard keyboard;
    private Mouse mouse;
    private MenuTraversal traversal;
    private ControlsKeybindsMenu controls;

    private static IEnumerable<string> AllPreferenceKeys()
    {
        foreach (string key in PreferenceKeys)
        {
            yield return key;
            yield return key + "Binding";
        }
    }

    public override void Setup()
    {
        base.Setup();
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        savedPreferences.Clear();
        foreach (string key in AllPreferenceKeys())
        {
            if (!PlayerPrefs.HasKey(key)) continue;
            const string missing = "\u0000";
            string text = PlayerPrefs.GetString(key, missing);
            savedPreferences[key] = text != missing ? (object)text : PlayerPrefs.GetInt(key);
            PlayerPrefs.DeleteKey(key);
        }
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        foreach (string key in AllPreferenceKeys()) PlayerPrefs.DeleteKey(key);
        foreach (var pair in savedPreferences)
        {
            if (pair.Value is string text) PlayerPrefs.SetString(pair.Key, text);
            else PlayerPrefs.SetInt(pair.Key, (int)pair.Value);
        }
        PlayerPrefs.Save();
        yield return SceneManager.LoadSceneAsync("EmptyScene");
    }

    private IEnumerator OpenControls()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return null;
        traversal = Object.FindFirstObjectByType<MenuTraversal>();
        traversal.openSettings();
        yield return null;
        controls = traversal.settingsControlsPanel.GetComponent<ControlsKeybindsMenu>();
        Assert.That(controls, Is.Not.Null);
    }

    private Button ButtonNamed(string name) =>
        controls.GetComponentsInChildren<Button>(true).Single(button => button.name == name);

    private string Label(string buttonName) => ButtonNamed(buttonName).GetComponentInChildren<TMP_Text>(true).text;

    private string Feedback() =>
        controls.GetComponentsInChildren<TMP_Text>(true).Single(text => text.name == "WireBindingFeedback").text;

    private IEnumerator Tap(ButtonControl control)
    {
        Press(control);
        yield return null;
        Release(control);
        yield return null;
        yield return null;
    }

    private IEnumerator Rebind(string buttonName, ButtonControl control)
    {
        ButtonNamed(buttonName).onClick.Invoke();
        yield return null;
        yield return Tap(control);
    }

    [UnityTest]
    public IEnumerator RebindingSavesAtOnceAndRestoreDefaultsResetsEveryControl()
    {
        yield return OpenControls();
        Assert.That(ButtonNamed("RestoreDefaultsButton"), Is.Not.Null);
        Assert.That(ButtonNamed("ExitButton"), Is.Not.Null);
        Assert.That(controls.GetComponentsInChildren<Button>(true).Any(b => b.name == "SaveButton"), Is.False, "The Controls page has no Save button.");

        yield return Rebind("SpaceButton", keyboard.jKey);
        Assert.That(Label("SpaceButton"), Is.EqualTo("J"));
        Assert.That(KeybindSettings.Jump, Is.EqualTo(Key.J), "A rebinding is saved as soon as it is accepted.");
        yield return Rebind("SprintButton", keyboard.kKey);
        yield return Rebind("SignalVisibilityButton", keyboard.f9Key);
        Assert.That(KeybindSettings.SignalVisibility, Is.EqualTo(Key.F9));
        yield return Rebind("InventorySelectButton", mouse.middleButton);

        ButtonNamed("ExitButton").onClick.Invoke();
        Assert.That(KeybindSettings.Jump, Is.EqualTo(Key.J), "Exit keeps saved changes.");
        traversal.openSettings();
        yield return null;
        Assert.That(Label("SpaceButton"), Is.EqualTo("J"));

        ButtonNamed("RestoreDefaultsButton").onClick.Invoke();
        foreach (ControlAction action in KeybindSettings.AllActions)
            Assert.That(KeybindSettings.GetBinding(action), Is.EqualTo(KeybindSettings.DefaultBinding(action)), action.ToString());
        Assert.That(Label("SpaceButton"), Is.EqualTo("Space"));
        Assert.That(Label("SprintButton"), Is.EqualTo("LEFTCTRL"));
        Assert.That(Label("SignalVisibilityButton"), Is.EqualTo("TAB"));
    }

    [UnityTest]
    public IEnumerator SignalVisibilityCannotShareAKeyWithAnotherControl()
    {
        yield return OpenControls();
        ButtonNamed("SignalVisibilityButton").onClick.Invoke();
        yield return null;
        yield return Tap(keyboard.wKey);
        Assert.That(Feedback(), Does.Contain("Move forward"));
        Assert.That(KeybindSettings.SignalVisibility, Is.EqualTo(Key.Tab));
        yield return Tap(keyboard.escapeKey);
    }

    [UnityTest]
    public IEnumerator PlaceAndBreakAcceptKeysAndOtherControlsAcceptAnyMouseButton()
    {
        yield return OpenControls();
        yield return Rebind("Right ClickButton", keyboard.fKey);
        Assert.That(Label("Right ClickButton"), Is.EqualTo("F"));
        yield return Rebind("Left ClickButton", keyboard.gKey);
        Assert.That(Label("Left ClickButton"), Is.EqualTo("G"));
        yield return Rebind("SpaceButton", mouse.backButton);
        Assert.That(Label("SpaceButton"), Is.EqualTo("Mouse Back"));
        yield return Rebind("W Button", mouse.forwardButton);
        Assert.That(Label("W Button"), Is.EqualTo("Mouse Forward"));
        yield return Rebind("SprintButton", mouse.middleButton);
        Assert.That(Label("SprintButton"), Is.EqualTo("Middle Click"));

        Assert.That(KeybindSettings.GetBinding(ControlAction.Place), Is.EqualTo(new WireMouseChord { Key = Key.F }));
        Assert.That(KeybindSettings.GetBinding(ControlAction.Break), Is.EqualTo(new WireMouseChord { Key = Key.G }));
        Assert.That(KeybindSettings.GetBinding(ControlAction.Jump), Is.EqualTo(new WireMouseChord { MouseButton = 3 }));

        Press(mouse.backButton);
        yield return null;
        Assert.That(KeybindSettings.IsHeld(ControlAction.Jump), Is.True);
        Release(mouse.backButton);
        Press(keyboard.fKey);
        yield return null;
        Assert.That(KeybindSettings.WasPressedThisFrame(ControlAction.Place), Is.True);
        Release(keyboard.fKey);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ConflictingBindingIsRejectedAndNamesTheOtherControl()
    {
        yield return OpenControls();
        ButtonNamed("SpaceButton").onClick.Invoke();
        yield return null;
        yield return Tap(keyboard.wKey);
        Assert.That(Feedback(), Does.Contain("Move forward"));
        Assert.That(Label("SpaceButton"), Is.EqualTo("Press a binding..."), "The menu keeps listening.");
        Assert.That(ControlsKeybindsMenu.IsCapturingInput, Is.True);
        yield return Tap(keyboard.escapeKey);
        Assert.That(Label("SpaceButton"), Is.EqualTo("Space"));
        Assert.That(ControlsKeybindsMenu.IsCapturingInput, Is.False);

        // Place and Interact are compatible, so Interact may move onto Place's new key.
        yield return Rebind("Right ClickButton", keyboard.fKey);
        yield return Rebind("InteractButton", keyboard.fKey);
        Assert.That(Label("InteractButton"), Is.EqualTo("F"));
    }

    [UnityTest]
    public IEnumerator WasdDoNotNavigateTheControlsMenu()
    {
        yield return OpenControls();
        var module = EventSystem.current.GetComponent<InputSystemUIInputModule>();
        InputAction move = module.move.action;
        foreach (InputBinding binding in move.bindings)
        {
            if (binding.path == "<Keyboard>/w" || binding.path == "<Keyboard>/s")
                Assert.That(binding.overridePath, Is.EqualTo(""), binding.path);
            if (binding.path == "<Keyboard>/upArrow")
                Assert.That(binding.overridePath, Is.Null, "Arrow keys still navigate.");
        }

        GameObject selected = ButtonNamed("W Button").gameObject;
        EventSystem.current.SetSelectedGameObject(selected);
        yield return Tap(keyboard.sKey);
        yield return Tap(keyboard.dKey);
        Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(selected));

        ButtonNamed("ExitButton").onClick.Invoke();
        yield return null;
        foreach (InputBinding binding in move.bindings)
            Assert.That(binding.overridePath, Is.Null, "Other menus keep their navigation.");
    }

    [UnityTest]
    public IEnumerator EveryRowCaptionFitsOnOneLine()
    {
        yield return OpenControls();
        Canvas.ForceUpdateCanvases();
        var container = (RectTransform)ButtonNamed("ShiftButton").transform.parent.parent;
        foreach (RectTransform row in container)
        {
            Button button = row.GetComponentInChildren<Button>(true);
            if (button == null) continue;
            TMP_Text caption = row.GetComponentsInChildren<TMP_Text>(true).Single(t => !t.transform.IsChildOf(button.transform));
            caption.ForceMeshUpdate();
            Assert.That(caption.textInfo.lineCount, Is.EqualTo(1), row.name);
            Assert.That(caption.rectTransform.rect.height, Is.GreaterThan(20), row.name);
        }
        LogAssert.NoUnexpectedReceived();
    }
}
