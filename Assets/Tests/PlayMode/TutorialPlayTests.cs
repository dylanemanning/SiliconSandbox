using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// The main menu's Tutorial button: the tutorial world, its panel, its steps and its gate row.
public class TutorialPlayTests : ProjectInputTestFixture
{
    private Keyboard keyboard;
    private string otherWorld;

    public override void Setup()
    {
        base.Setup();
        keyboard = InputSystem.AddDevice<Keyboard>();
        PlayerPrefs.DeleteKey("Keybind.Pause");
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        Time.timeScale = 1f;
        WorldSaveSystem.PendingWorldName = null;
        yield return SceneManager.LoadSceneAsync("EmptyScene");
        WorldSaveSystem.DeleteSavedWorld(WorldSaveSystem.TutorialWorldName);
        if (otherWorld != null) WorldSaveSystem.DeleteSavedWorld(otherWorld);
        otherWorld = null;
    }

    private static string WorldsFolder => Path.Combine(Application.persistentDataPath, "Worlds");

    private static IEnumerator OpenTutorialFromMainMenu()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return null;
        var menu = Object.FindFirstObjectByType<MenuTraversal>(FindObjectsInactive.Include);
        Assert.That(menu, Is.Not.Null, "The main menu has its menu controller.");
        menu.openTutorial();
        for (int i = 0; i < 5 || SceneManager.GetActiveScene().name != "SampleScene"; i++)
        {
            Assert.That(i, Is.LessThan(600), "The tutorial world loads.");
            yield return null;
        }
        yield return null; yield return null; yield return null;
    }

    private static IEnumerator Settle()
    {
        for (int i = 0; i < 5; i++) yield return null;
        for (int i = 0; i < 5000 && !SimulationDriver.Instance.IsSettled; i++) yield return null;
        Assert.That(SimulationDriver.Instance.IsSettled, Is.True, "The circuit must settle.");
    }

    private static int Expected(GateType gate, int a, int b)
    {
        switch (gate)
        {
            case GateType.Buffer: return a;
            case GateType.Not: return 1 - a;
            case GateType.And: return a & b;
            case GateType.Nand: return 1 - (a & b);
            case GateType.Or: return a | b;
            case GateType.Nor: return 1 - (a | b);
            case GateType.Xor: return a ^ b;
            default: return 1 - (a ^ b);
        }
    }

    [UnityTest]
    public IEnumerator TutorialButton_OpensTheTutorialWithItsPanelAndGateRow()
    {
        yield return OpenTutorialFromMainMenu();

        Assert.That(WorldSaveSystem.Instance.IsTutorialWorld, Is.True);
        var tutorial = TutorialManager.Instance;
        Assert.That(tutorial, Is.Not.Null, "The tutorial starts in the tutorial world.");
        Assert.That(tutorial.Run.Index, Is.EqualTo(0));
        Assert.That(tutorial.Panel.activeSelf, Is.True);
        Assert.That(tutorial.TitleText.text, Is.EqualTo("Welcome to Silicon Sandbox"));
        StringAssert.Contains($"STEP 1 OF {tutorial.Run.Count}", tutorial.ProgressText.text);

        var gates = Object.FindObjectsByType<GateBlock>(FindObjectsSortMode.None);
        Assert.That(gates.Select(g => g.GateType), Is.EquivalentTo(TutorialGateRow.Gates));
        Assert.That(Object.FindObjectsByType<LogicClockSource>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        Assert.That(tutorial.GateRow.Signs.transform.childCount, Is.EqualTo(TutorialGateRow.Gates.Length + 1));
        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest]
    public IEnumerator GateRow_EveryGateShowsItsTruthTableAndTheClockBlinks()
    {
        yield return OpenTutorialFromMainMenu();
        var row = TutorialManager.Instance.GateRow;
        yield return Settle();
        if (!SimulationDriver.SimulationAvailable)
        {
            Assert.Ignore("The native simulation library is not available on this machine.");
            yield break;
        }

        foreach (GateType gate in TutorialGateRow.Gates)
        {
            var inputs = row.Inputs[gate];
            for (int a = 0; a <= 1; a++)
            for (int b = 0; b <= (inputs.Count > 1 ? 1 : 0); b++)
            {
                inputs[0].SetState(a);
                if (inputs.Count > 1) inputs[1].SetState(b);
                yield return Settle();
                Assert.That(row.Leds[gate].CurrentState, Is.EqualTo(Expected(gate, a, b)), $"{gate}({a}, {b})");
            }
        }

        int first = row.ClockLed.CurrentState;
        float until = Time.time + 3f;
        while (row.ClockLed.CurrentState == first && Time.time < until) yield return null;
        Assert.That(row.ClockLed.CurrentState, Is.Not.EqualTo(first), "The clock's LED blinks.");
    }

    [UnityTest]
    public IEnumerator TutorialWorld_StartsFreshEveryTime()
    {
        Directory.CreateDirectory(WorldsFolder);
        // A save from an earlier visit, holding one Building Block.
        var block = new WorldSaveSystem.SavedBlock { prefabName = "Block", position = new Vector3(3, 1, 3), rotation = Quaternion.identity };
        string stale = "{\"version\":" + WorldSaveSystem.CurrentSaveVersion + ",\"worldName\":\"" +
            WorldSaveSystem.TutorialWorldName + "\",\"blocks\":[" + JsonUtility.ToJson(block) + "],\"packages\":[]}";
        File.WriteAllText(Path.Combine(WorldsFolder, "tutorial.json"), stale);

        yield return OpenTutorialFromMainMenu();
        for (int i = 0; i < 10; i++) yield return null;

        bool leftover = Object.FindObjectsByType<Block>(FindObjectsSortMode.None)
            .Any(b => !b.isGround && Vector3Int.RoundToInt(b.transform.position) == new Vector3Int(3, 1, 3));
        Assert.That(leftover, Is.False, "Blocks from the last visit are gone.");
        Assert.That(WorldSaveSystem.GetSavedWorldNames(), Does.Not.Contain(WorldSaveSystem.TutorialWorldName),
            "The tutorial stays out of the Load list.");
    }

    [UnityTest]
    public IEnumerator OrdinaryWorld_HasNoTutorial()
    {
        otherWorld = "TC_Tutorial_" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
        WorldSaveSystem.PendingWorldName = otherWorld;
        yield return SceneManager.LoadSceneAsync("SampleScene");
        yield return null; yield return null; yield return null;
        Assert.That(TutorialManager.Instance, Is.Null);
        Assert.That(Object.FindObjectsByType<GateBlock>(FindObjectsSortMode.None), Is.Empty);
    }

    [UnityTest]
    public IEnumerator Keyboard_ContinuesSkipsGoesBackAndCompletesSteps()
    {
        yield return OpenTutorialFromMainMenu();
        var tutorial = TutorialManager.Instance;

        PressAndRelease(keyboard.enterKey); yield return null; yield return null;
        Assert.That(tutorial.Run.Current.Title, Is.EqualTo("Look around"));
        StringAssert.Contains("skip", tutorial.FooterText.text);

        PressAndRelease(keyboard.backspaceKey); yield return null; yield return null;
        Assert.That(tutorial.Run.Index, Is.EqualTo(0));

        PressAndRelease(keyboard.enterKey); yield return null; yield return null;
        PressAndRelease(keyboard.enterKey); yield return null; yield return null;
        Assert.That(tutorial.Run.Current.Title, Is.EqualTo("Walk"), "Enter skips the look step.");

        // Walking forward finishes the walk step by itself. The finished step stays
        // on screen, marked done, for a moment before the next one replaces it.
        Press(keyboard.wKey);
        float until = Time.time + 10f;
        while (!tutorial.IsAdvancing && Time.time < until) yield return null;
        Release(keyboard.wKey);
        Assert.That(tutorial.IsAdvancing, Is.True, "Walking finishes the walk step.");
        Assert.That(tutorial.Run.Current.Title, Is.EqualTo("Walk"));
        StringAssert.Contains("Done!", tutorial.FooterText.text);
        float finished = Time.unscaledTime;
        while (tutorial.Run.Current.Title == "Walk" && Time.unscaledTime < finished + 5f) yield return null;
        Assert.That(Time.unscaledTime - finished, Is.GreaterThan(TutorialManager.AdvanceDelaySeconds - .1f),
            "The next step waits about half a second.");
        Assert.That(tutorial.Run.Current.Title, Is.EqualTo("Jump"));
        StringAssert.Contains("Done: Walk", tutorial.FooterText.text);

        // The panel steps aside for the pause menu.
        PressAndRelease(keyboard.escapeKey); yield return null; yield return null;
        Assert.That(PauseManager.IsPaused, Is.True);
        Assert.That(tutorial.Panel.activeSelf, Is.False);
        PressAndRelease(keyboard.escapeKey); yield return null; yield return null;
        Assert.That(PauseManager.IsPaused, Is.False);
        Assert.That(tutorial.Panel.activeSelf, Is.True);

        // The inventory covers the panel, so a line above it takes over.
        PressAndRelease(keyboard.eKey); yield return null; yield return null;
        Assert.That(InventoryGrid.IsOpen, Is.True);
        Assert.That(tutorial.Panel.activeSelf, Is.False);
        Assert.That(tutorial.Banner.activeSelf, Is.True);
        StringAssert.Contains("Jump", tutorial.BannerText.text);
        PressAndRelease(keyboard.eKey); yield return null; yield return null;
        Assert.That(InventoryGrid.IsOpen, Is.False);
        Assert.That(tutorial.Panel.activeSelf, Is.True);
        Assert.That(tutorial.Banner.activeSelf, Is.False);
    }
}
