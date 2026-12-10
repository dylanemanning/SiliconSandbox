using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class UserControlTests : ProjectInputTestFixture
{
    private const string GameplayScene = "SampleScene";

    private Keyboard keyboard;
    private Mouse mouse;

    public override void Setup()
    {
        base.Setup();

        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();

        PlayerPrefs.DeleteKey("Keybind.MoveForward");
        PlayerPrefs.DeleteKey("Keybind.MoveBackward");
        PlayerPrefs.DeleteKey("Keybind.MoveLeft");
        PlayerPrefs.DeleteKey("Keybind.MoveRight");
        PlayerPrefs.DeleteKey("Keybind.Pause");
    }

    public override void TearDown()
    {
        Time.timeScale = 1f;
        base.TearDown();
    }

    private IEnumerator LoadGame()
    {
        WorldSaveSystem.PendingWorldName =
            "TC_ControlTest";

        SceneManager.LoadScene(GameplayScene);

        yield return null;
        yield return null;
    }

    // ---------------------------------------------------------
    // TC-8.1.2
    // WASD movement and camera look
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_8_1_2_PlayerMovesWithWASD()
    {
        keyboard = InputSystem.AddDevice<Keyboard>();
        yield return LoadGame();

        Player player = Object.FindFirstObjectByType<Player>();
        Assert.IsNotNull(player);

        Rigidbody rb = player.GetComponent<Rigidbody>();
        Assert.IsNotNull(rb);

        Press(keyboard.wKey);
        yield return null;

        Vector3 forwardVelocity = rb.linearVelocity;

        Release(keyboard.wKey);
        yield return null;

        Assert.Greater(
            forwardVelocity.magnitude,
            0.01f,
            "W did not cause player movement."
        );

        Press(keyboard.sKey);
        yield return null;

        Vector3 backwardVelocity = rb.linearVelocity;

        Release(keyboard.sKey);
        yield return null;

        Assert.Greater(
            backwardVelocity.magnitude,
            0.01f,
            "S did not cause player movement."
        );

        Press(keyboard.aKey);
        yield return null;

        Vector3 leftVelocity = rb.linearVelocity;

        Release(keyboard.aKey);
        yield return null;

        Assert.Greater(
            leftVelocity.magnitude,
            0.01f,
            "A did not cause player movement."
        );

        Press(keyboard.dKey);
        yield return null;

        Vector3 rightVelocity = rb.linearVelocity;

        Release(keyboard.dKey);
        yield return null;

        Assert.Greater(
            rightVelocity.magnitude,
            0.01f,
            "D did not cause player movement."
        );
    }

    // ---------------------------------------------------------
    // TC-8.3.1
    // Mouse movement corresponds to camera movement
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_8_3_1_MouseMovesCamera()
    {
        yield return LoadGame();

        Player player =
            Object.FindFirstObjectByType<Player>();

        Assert.IsNotNull(player);
        Assert.IsNotNull(player.cameraSettings.camera);

        Quaternion initialPlayerRotation =
            player.transform.rotation;

        Quaternion initialCameraRotation =
            player.cameraSettings.camera.transform.localRotation;

        InputSystem.QueueStateEvent(
            mouse,
            new MouseState
            {
                position = new Vector2(500, 500),
                delta = new Vector2(100, 50)
            }
        );

        yield return null;

        bool playerRotated =
            Quaternion.Angle(
                initialPlayerRotation,
                player.transform.rotation
            ) > 0.01f;

        bool cameraRotated =
            Quaternion.Angle(
                initialCameraRotation,
                player.cameraSettings.camera.transform.localRotation
            ) > 0.01f;

        Assert.IsTrue(
            playerRotated || cameraRotated,
            "Mouse movement did not change camera/player rotation."
        );
    }
}

public class DefaultKeybindTests
{
    private static readonly string[] IntegerPreferenceKeys =
    {
        "Keybind.MoveForward",
        "Keybind.MoveBackward",
        "Keybind.MoveLeft",
        "Keybind.MoveRight",
        "Keybind.Jump",
        "Keybind.FlyDown",
        "Keybind.Sprint",
        "Keybind.Pause",
        "Keybind.PlaceMouseButton",
        "Keybind.BreakMouseButton"
    };

    private static readonly string[] StringPreferenceKeys =
    {
        KeybindSettings.InteractBindingPreference,
        KeybindSettings.ManualWirePreference,
        KeybindSettings.DeleteWireRunPreference,
        KeybindSettings.InventorySelectPreference,
        KeybindSettings.InventoryQuickSelectPreference
    };

    private readonly bool[] hadIntegerPreference = new bool[IntegerPreferenceKeys.Length];
    private readonly int[] previousIntegerPreference = new int[IntegerPreferenceKeys.Length];
    private readonly bool[] hadStringPreference = new bool[StringPreferenceKeys.Length];
    private readonly string[] previousStringPreference = new string[StringPreferenceKeys.Length];

    [SetUp]
    public void ClearBindingsToUseDefaults()
    {
        for (int index = 0; index < IntegerPreferenceKeys.Length; index++)
        {
            hadIntegerPreference[index] = PlayerPrefs.HasKey(IntegerPreferenceKeys[index]);
            previousIntegerPreference[index] = PlayerPrefs.GetInt(IntegerPreferenceKeys[index]);
            PlayerPrefs.DeleteKey(IntegerPreferenceKeys[index]);
        }

        for (int index = 0; index < StringPreferenceKeys.Length; index++)
        {
            hadStringPreference[index] = PlayerPrefs.HasKey(StringPreferenceKeys[index]);
            previousStringPreference[index] = PlayerPrefs.GetString(StringPreferenceKeys[index]);
            PlayerPrefs.DeleteKey(StringPreferenceKeys[index]);
        }
    }

    [TearDown]
    public void RestoreBindings()
    {
        for (int index = 0; index < IntegerPreferenceKeys.Length; index++)
        {
            if (hadIntegerPreference[index])
                PlayerPrefs.SetInt(IntegerPreferenceKeys[index], previousIntegerPreference[index]);
            else
                PlayerPrefs.DeleteKey(IntegerPreferenceKeys[index]);
        }

        for (int index = 0; index < StringPreferenceKeys.Length; index++)
        {
            if (hadStringPreference[index])
                PlayerPrefs.SetString(StringPreferenceKeys[index], previousStringPreference[index]);
            else
                PlayerPrefs.DeleteKey(StringPreferenceKeys[index]);
        }

        PlayerPrefs.Save();
    }

    [Test]
    public void TC_8_1_1_DefaultKeybindsMatchCommonControls()
    {
        Assert.That(KeybindSettings.MoveForward, Is.EqualTo(Key.W));
        Assert.That(KeybindSettings.MoveBackward, Is.EqualTo(Key.S));
        Assert.That(KeybindSettings.MoveLeft, Is.EqualTo(Key.A));
        Assert.That(KeybindSettings.MoveRight, Is.EqualTo(Key.D));
        Assert.That(KeybindSettings.Jump, Is.EqualTo(Key.Space));
        Assert.That(KeybindSettings.FlyDown, Is.EqualTo(Key.LeftShift));
        Assert.That(KeybindSettings.Sprint, Is.EqualTo(Key.LeftCtrl));
        Assert.That(KeybindSettings.Pause, Is.EqualTo(Key.Escape));
        Assert.That(KeybindSettings.InteractBinding, Is.EqualTo(KeybindSettings.DefaultInteract));
        Assert.That(KeybindSettings.PlaceMouseButton, Is.EqualTo(1), "Right click places.");
        Assert.That(KeybindSettings.BreakMouseButton, Is.EqualTo(0), "Left click breaks.");
        Assert.That(KeybindSettings.ManualWireBinding, Is.EqualTo(KeybindSettings.DefaultManualWire));
        Assert.That(KeybindSettings.DeleteWireRunBinding, Is.EqualTo(KeybindSettings.DefaultDeleteWireRun));
        Assert.That(KeybindSettings.InventorySelectBinding, Is.EqualTo(KeybindSettings.DefaultInventorySelect));
        Assert.That(KeybindSettings.InventoryQuickSelectBinding, Is.EqualTo(KeybindSettings.DefaultInventoryQuickSelect));
    }
}

public class ControlsKeybindTests
{
    private const string MoveForwardPreference = "Keybind.MoveForward";
    private const string MainMenuScene = "MainMenu";
    private const string GameplayScene = "SampleScene";

    private Keyboard keyboard;
    private Mouse mouse;
    private bool hadMoveForwardPreference;
    private int previousMoveForwardPreference;

    [SetUp]
    public void Setup()
    {
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        keyboard.MakeCurrent();
        mouse.MakeCurrent();

        hadMoveForwardPreference = PlayerPrefs.HasKey(MoveForwardPreference);
        previousMoveForwardPreference = PlayerPrefs.GetInt(MoveForwardPreference);
        PlayerPrefs.DeleteKey(MoveForwardPreference);
    }

    [TearDown]
    public void TearDown()
    {
        if (hadMoveForwardPreference)
            PlayerPrefs.SetInt(MoveForwardPreference, previousMoveForwardPreference);
        else
            PlayerPrefs.DeleteKey(MoveForwardPreference);
        PlayerPrefs.Save();

        Time.timeScale = 1f;
    }

    [UnityTearDown]
    public IEnumerator CleanupScene()
    {
        WorldSaveSystem.PendingWorldName = null;
        yield return SceneManager.LoadSceneAsync("EmptyScene");
        yield return null;
        if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
        if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
    }

    private void Press(Key key)
    {
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
    }

    private void Release()
    {
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
    }

    private IEnumerator LoadControlsPage()
    {
        SceneManager.LoadScene(MainMenuScene);
        yield return null;
        yield return null;

        MenuTraversal menu = Object.FindFirstObjectByType<MenuTraversal>();
        Assert.IsNotNull(menu);
        menu.openSettings();
        menu.openControlsTab();
        yield return null;

        Assert.IsTrue(menu.settingsControlsPanel.activeInHierarchy);
        Assert.IsNotNull(menu.settingsControlsPanel.GetComponent<ControlsKeybindsMenu>());
    }

    private static Button GetMoveForwardButton(MenuTraversal menu)
    {
        foreach (Button button in menu.settingsControlsPanel.GetComponentsInChildren<Button>(true))
        {
            if (button.name == "W Button") return button;
        }

        Assert.Fail("The controls page must show the Move Forward binding.");
        return null;
    }

    private static TMP_Text GetMoveForwardLabel(MenuTraversal menu)
    {
        return GetMoveForwardButton(menu).GetComponentInChildren<TMP_Text>(true);
    }

    private IEnumerator RebindMoveForwardToI(MenuTraversal menu)
    {
        GetMoveForwardButton(menu).onClick.Invoke();
        yield return null;

        Press(Key.I);
        yield return null;
        Release();
        yield return null;
    }

    private static Button GetControlsSaveButton(MenuTraversal menu)
    {
        foreach (Button button in menu.settingsControlsPanel.GetComponentsInChildren<Button>(true))
        {
            if (button.name == "SaveButton") return button;
        }

        Assert.Fail("The controls page must contain a Save button.");
        return null;
    }

    [UnityTest]
    public IEnumerator TC_8_2_1_ControlsPageShowsDefaultsAndUpdatedBinding()
    {
        yield return LoadControlsPage();
        MenuTraversal menu = Object.FindFirstObjectByType<MenuTraversal>();

        Assert.AreEqual(Key.W, KeybindSettings.MoveForward);
        Assert.AreEqual("W", GetMoveForwardLabel(menu).text);

        yield return RebindMoveForwardToI(menu);

        Assert.AreEqual("I", GetMoveForwardLabel(menu).text);
        Assert.AreEqual(Key.W, KeybindSettings.MoveForward, "A change applies only after Save.");
        GetControlsSaveButton(menu).onClick.Invoke();
        Assert.AreEqual(Key.I, KeybindSettings.MoveForward);
    }

    [UnityTest]
    public IEnumerator TC_8_2_2_ChangedMovementBindingControlsThePlayer()
    {
        KeybindSettings.SetKey(MoveForwardPreference, Key.I);
        WorldSaveSystem.PendingWorldName = "TC_8_2_2_" + System.Guid.NewGuid().ToString("N");
        SceneManager.LoadScene(GameplayScene);
        yield return null;
        yield return null;

        Player player = Object.FindFirstObjectByType<Player>();
        Assert.IsNotNull(player);
        Rigidbody rigidbody = player.GetComponent<Rigidbody>();
        Assert.IsNotNull(rigidbody);

        Press(Key.I);
        yield return null;

        Assert.Greater(
            Vector3.Dot(rigidbody.linearVelocity, player.transform.forward),
            0.01f,
            "The player did not move forward using the changed I binding."
        );
    }

    [UnityTest]
    public IEnumerator TC_8_2_ControlsCanBeEditedAndPersisted()
    {
        yield return LoadControlsPage();
        MenuTraversal menu = Object.FindFirstObjectByType<MenuTraversal>();
        yield return RebindMoveForwardToI(menu);

        GetControlsSaveButton(menu).onClick.Invoke();
        menu.closeSettings();
        yield return null;

        menu.openSettings();
        menu.openControlsTab();
        yield return null;

        Assert.AreEqual(Key.I, KeybindSettings.MoveForward);
        Assert.AreEqual("I", GetMoveForwardLabel(menu).text);
    }

    [UnityTest]
    public IEnumerator TC_8_UserControlsApplySavedMovementAndMouseInput()
    {
        yield return LoadControlsPage();
        MenuTraversal menu = Object.FindFirstObjectByType<MenuTraversal>();
        yield return RebindMoveForwardToI(menu);
        GetControlsSaveButton(menu).onClick.Invoke();
        menu.closeSettings();

        WorldSaveSystem.PendingWorldName = "TC_8_" + System.Guid.NewGuid().ToString("N");
        SceneManager.LoadScene(GameplayScene);
        yield return null;
        yield return null;

        Player player = Object.FindFirstObjectByType<Player>();
        Assert.IsNotNull(player);
        Rigidbody rigidbody = player.GetComponent<Rigidbody>();
        Assert.IsNotNull(rigidbody);

        Press(Key.I);
        yield return null;
        Assert.Greater(
            Vector3.Dot(rigidbody.linearVelocity, player.transform.forward),
            0.01f,
            "The saved movement binding did not work in gameplay."
        );
        Release();

        Quaternion initialPlayerRotation = player.transform.rotation;
        Quaternion initialCameraRotation = player.cameraSettings.camera.transform.localRotation;
        mouse.MakeCurrent();
        InputSystem.QueueStateEvent(
            mouse,
            new MouseState
            {
                position = new Vector2(500, 500),
                delta = new Vector2(100, 50)
            }
        );
        yield return null;

        Assert.IsTrue(
            Quaternion.Angle(initialPlayerRotation, player.transform.rotation) > 0.01f ||
            Quaternion.Angle(initialCameraRotation, player.cameraSettings.camera.transform.localRotation) > 0.01f,
            "Mouse input did not change the player or camera rotation."
        );
    }
}