using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TestTools;

public class ProjectSelectionTests
{
    private const string MainMenuScene = "MainMenu";
    private const string GameplayScene = "SampleScene";
    private static readonly Vector3Int CircuitGatePosition = new Vector3Int(120, 1, 120);

    [System.Serializable]
    private sealed class SavedWorldRecord
    {
        public int version;
        public string worldName;
        public List<WorldSaveSystem.SavedBlock> blocks;
    }

    private sealed class BasicCircuit
    {
        public GateBlock Gate;
        public LogicSignalSource[] Sources;
        public LogicWireBlock OutputWire;
        public StateViewerBlock Led;
    }

    private string worldsDirectory;

    [SetUp]
    public void SetUp()
    {
        worldsDirectory = Path.Combine(
            Application.persistentDataPath,
            "Worlds"
        );

        Directory.CreateDirectory(worldsDirectory);

        DeleteTestWorlds();

        WorldSaveSystem.PendingWorldName = null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        DeleteTestWorlds();

        WorldSaveSystem.PendingWorldName = null;

        SceneManager.LoadScene("EmptyScene");
        yield return null;
        yield return null;
    }

    private void DeleteTestWorlds()
    {
        if (!Directory.Exists(worldsDirectory))
            return;

        string[] files = Directory.GetFiles(
            worldsDirectory,
            "TC_*.json"
        );

        foreach (string file in files)
        {
            File.Delete(file);
        }
    }

    private IEnumerator LoadMainMenu()
    {
        SceneManager.LoadScene(MainMenuScene);

        yield return null;
        yield return null;
    }

    private IEnumerator LoadGameplay()
    {
        SceneManager.LoadScene(GameplayScene);

        yield return null;
        yield return null;
    }

    private MenuTraversal GetMenu()
    {
        MenuTraversal menu =
            Object.FindFirstObjectByType<MenuTraversal>();

        Assert.IsNotNull(
            menu,
            "MenuTraversal was not found in MainMenu."
        );

        return menu;
    }

    private static GameObject GetPalettePrefab(string prefabName)
    {
        Player player = Object.FindFirstObjectByType<Player>();
        Assert.IsNotNull(player, "Player was not found in the gameplay scene.");

        Block prefab = player.blockPalette.SingleOrDefault(block =>
            block != null && block.name == prefabName);
        Assert.IsNotNull(prefab, $"The block palette does not contain '{prefabName}'.");
        return prefab.gameObject;
    }

    private static BasicCircuit CreateBasicCircuit()
    {
        GameObject gateObject = Object.Instantiate(
            GetPalettePrefab("AND Gate"),
            (Vector3)CircuitGatePosition,
            Quaternion.Euler(0f, 90f, 0f)
        );
        GateBlock gate = gateObject.GetComponent<GateBlock>();
        Assert.IsNotNull(gate, "The AND Gate prefab must contain a GateBlock.");

        var inputPorts = gate.WorldPorts()
            .Where(port => port.port.Role == PortRole.Input)
            .OrderBy(port => port.port.InputIndex)
            .ToArray();
        Assert.AreEqual(2, inputPorts.Length, "An AND gate must expose two inputs.");

        LogicSignalSource[] sources = new LogicSignalSource[inputPorts.Length];
        for (int index = 0; index < inputPorts.Length; index++)
        {
            var input = inputPorts[index];
            GameObject sourceObject = Object.Instantiate(
                GetPalettePrefab("Voltage Source"),
                (Vector3)(input.cell + input.face),
                Quaternion.LookRotation(-(Vector3)input.face)
            );
            sources[index] = sourceObject.GetComponent<LogicSignalSource>();
            Assert.IsNotNull(sources[index], "The Voltage Source prefab must contain a LogicSignalSource.");
            sources[index].SetState(1);
        }

        var outputPort = gate.WorldPorts().Single(port => port.port.Role == PortRole.Output);
        Vector3Int wirePosition = outputPort.cell + outputPort.face;
        GameObject wireObject = Object.Instantiate(
            GetPalettePrefab("Wires"),
            (Vector3)wirePosition,
            Quaternion.identity
        );
        LogicWireBlock outputWire = wireObject.GetComponent<LogicWireBlock>();
        Assert.IsNotNull(outputWire, "The Wires prefab must contain a LogicWireBlock.");
        outputWire.SetEndpointMask(
            LogicWireBlock.GetDirectionBit(outputPort.face) |
            LogicWireBlock.GetDirectionBit(-outputPort.face)
        );

        GameObject ledObject = Object.Instantiate(
            GetPalettePrefab("Viewer Block"),
            (Vector3)(wirePosition + outputPort.face),
            Quaternion.identity
        );
        StateViewerBlock led = ledObject.GetComponent<StateViewerBlock>();
        Assert.IsNotNull(led, "The Viewer Block prefab must contain a StateViewerBlock.");

        return new BasicCircuit
        {
            Gate = gate,
            Sources = sources,
            OutputWire = outputWire,
            Led = led
        };
    }

    private static BasicCircuit FindBasicCircuit()
    {
        GateBlock gate = Object.FindObjectsByType<GateBlock>(FindObjectsSortMode.None)
            .Single(candidate => candidate.GateType == GateType.And);
        var inputPorts = gate.WorldPorts()
            .Where(port => port.port.Role == PortRole.Input)
            .OrderBy(port => port.port.InputIndex)
            .ToArray();
        LogicSignalSource[] sources = inputPorts
            .Select(port => FindComponentAt<LogicSignalSource>(port.cell + port.face))
            .ToArray();

        var outputPort = gate.WorldPorts().Single(port => port.port.Role == PortRole.Output);
        Vector3Int wirePosition = outputPort.cell + outputPort.face;
        return new BasicCircuit
        {
            Gate = gate,
            Sources = sources,
            OutputWire = FindComponentAt<LogicWireBlock>(wirePosition),
            Led = FindComponentAt<StateViewerBlock>(wirePosition + outputPort.face)
        };
    }

    private static T FindComponentAt<T>(Vector3Int position) where T : Component
    {
        return Object.FindObjectsByType<T>(FindObjectsSortMode.None)
            .Single(component => Vector3Int.RoundToInt(component.transform.position) == position);
    }

    private static Netlist AssertBasicCircuitConnections(BasicCircuit circuit)
    {
        Netlist netlist = NetlistBuilder.FromBlocks(
            Object.FindObjectsByType<LogicSignalBlock>(FindObjectsSortMode.None)
        );

        Assert.AreEqual(3, netlist.Connections.Length, "The circuit must have two inputs and one output connection.");
        Assert.IsTrue(HasConnection(netlist, circuit.Sources[0], circuit.Gate, 0), "Source A must feed AND input 0.");
        Assert.IsTrue(HasConnection(netlist, circuit.Sources[1], circuit.Gate, 1), "Source B must feed AND input 1.");
        Assert.IsTrue(HasConnection(netlist, circuit.Gate, circuit.Led, 0), "The AND output must feed the LED.");
        return netlist;
    }

    private static bool HasConnection(Netlist netlist, LogicSignalBlock from, LogicSignalBlock to, int pin)
    {
        int fromId = FindNodeId(netlist, from);
        int toId = FindNodeId(netlist, to);
        return netlist.Connections.Contains(new NetlistConnection(fromId, toId, pin));
    }

    private static int FindNodeId(Netlist netlist, LogicSignalBlock block)
    {
        for (int node = 0; node < netlist.NodeCount; node++)
        {
            if (netlist.NodeBlock(node) == block) return node;
        }

        return -1;
    }

    private static string[] ConnectionSignatures(Netlist netlist)
    {
        return netlist.Connections
            .Select(connection =>
                $"{netlist.NodeBlock(connection.FromId).GridPosition}>" +
                $"{netlist.NodeBlock(connection.ToId).GridPosition}:{connection.ToPin}")
            .OrderBy(signature => signature)
            .ToArray();
    }

    private SavedWorldRecord ReadSavedWorld(string worldName)
    {
        string path = Path.Combine(worldsDirectory, worldName + ".json");
        Assert.IsTrue(File.Exists(path), $"Save file was not created: {path}");

        SavedWorldRecord save = JsonUtility.FromJson<SavedWorldRecord>(File.ReadAllText(path));
        Assert.IsNotNull(save, "Save file was not valid JSON.");
        Assert.IsNotNull(save.blocks, "Save JSON did not contain a blocks array.");
        return save;
    }

    private IEnumerator OpenSavedWorldFromMenu(string worldName)
    {
        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();
        menu.openLoad();
        yield return null;

        Transform row = menu.savedWorldContainer.Find("SavedWorldRow_" + worldName);
        Assert.IsNotNull(row, "The saved world should have a row in the load list.");
        row.Find("LoadWorldButton").GetComponent<Button>().onClick.Invoke();

        for (int frame = 0; frame < 10 && SceneManager.GetActiveScene().name != GameplayScene; frame++)
        {
            yield return null;
        }

        Assert.AreEqual(GameplayScene, SceneManager.GetActiveScene().name);
        for (int frame = 0; frame < 4; frame++)
        {
            yield return null;
        }

        Assert.IsNotNull(WorldSaveSystem.Instance);
        Assert.AreEqual(worldName, WorldSaveSystem.Instance.WorldName);
    }

    // ---------------------------------------------------------
    // TC-1.1.1
    // Create a project
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_1_1_CreateProject()
    {
        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();

        Assert.IsNotNull(menu.worldNameInput);

        menu.worldNameInput.text = "TC_CreateProject";

        menu.createWorld();

        yield return null;

        Assert.AreEqual(
            GameplayScene,
            SceneManager.GetActiveScene().name
        );
    }

    // ---------------------------------------------------------
    // TC-1.1.2
    // Create multiple projects
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_1_2_CreateMultipleProjects()
    {
        string[] projectNames =
        {
            "TC_Project_A",
            "TC_Project_B",
            "TC_Project_C"
        };

        foreach (string projectName in projectNames)
        {
            WorldSaveSystem.PendingWorldName = projectName;

            yield return LoadGameplay();

            WorldSaveSystem saveSystem =
                Object.FindFirstObjectByType<WorldSaveSystem>();

            Assert.IsNotNull(saveSystem);

            saveSystem.SaveNow();

            yield return null;
        }

        string[] savedWorlds =
            WorldSaveSystem.GetSavedWorldNames();

        foreach (string projectName in projectNames)
        {
            Assert.Contains(
                projectName,
                savedWorlds
            );
        }
    }

    // ---------------------------------------------------------
    // TC-1.1.3
    // New projects enter the same environment
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_1_3_NewProjectsUseSameEnvironment()
    {
        WorldSaveSystem.PendingWorldName = "TC_Environment_A";

        yield return LoadGameplay();

        string firstScene =
            SceneManager.GetActiveScene().name;

        WorldSaveSystem.PendingWorldName = "TC_Environment_B";

        yield return LoadGameplay();

        string secondScene =
            SceneManager.GetActiveScene().name;

        Assert.AreEqual(GameplayScene, firstScene);
        Assert.AreEqual(GameplayScene, secondScene);
        Assert.AreEqual(firstScene, secondScene);
    }

    // ---------------------------------------------------------
    // TC-1.1 Integration
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_1_CanCreateNewProject()
    {
        WorldSaveSystem.PendingWorldName =
            "TC_IntegrationCreate";

        yield return LoadGameplay();

        WorldSaveSystem saveSystem =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        Assert.IsNotNull(saveSystem);

        Assert.AreEqual(
            "TC_IntegrationCreate",
            saveSystem.WorldName
        );

        Assert.AreEqual(
            GameplayScene,
            SceneManager.GetActiveScene().name
        );
    }

    // ---------------------------------------------------------
    // TC-1.2.1
    // Save a project
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_2_1_SaveProject()
    {
        WorldSaveSystem.PendingWorldName =
            "TC_SaveProject";

        yield return LoadGameplay();

        WorldSaveSystem saveSystem =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        Assert.IsNotNull(saveSystem);

        saveSystem.SaveNow();

        yield return null;

        Assert.Contains(
            "TC_SaveProject",
            WorldSaveSystem.GetSavedWorldNames()
        );
    }

    // ---------------------------------------------------------
    // TC-1.2.2
    // Name and save a project
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_2_2_NameAndSaveProject()
    {
        const string expectedName =
            "TC_CustomWorldName";

        WorldSaveSystem.PendingWorldName =
            expectedName;

        yield return LoadGameplay();

        WorldSaveSystem saveSystem =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        Assert.AreEqual(
            expectedName,
            saveSystem.WorldName
        );

        saveSystem.SaveNow();

        yield return null;

        Assert.Contains(
            expectedName,
            WorldSaveSystem.GetSavedWorldNames()
        );
    }

    // ---------------------------------------------------------
    // TC-1.2.3
    // View existing project list
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_2_3_ViewExistingProjects()
    {
        WorldSaveSystem.PendingWorldName =
            "TC_ListProject";

        yield return LoadGameplay();

        WorldSaveSystem saveSystem =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        saveSystem.SaveNow();

        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();

        menu.openLoad();

        yield return null;

        Assert.IsTrue(menu.LoadPanel.activeSelf);

        string[] saved =
            WorldSaveSystem.GetSavedWorldNames();

        Assert.Contains(
            "TC_ListProject",
            saved
        );
    }

    [UnityTest]
    public IEnumerator TC_1_3_DeleteProjectRequiresConfirmation()
    {
        const string worldName = "TC_DeleteConfirmed";
        const string remainingWorldName = "TC_DeleteConfirmed_Remaining";
        string savePath = Path.Combine(worldsDirectory, worldName + ".json");
        string remainingSavePath = Path.Combine(worldsDirectory, remainingWorldName + ".json");
        File.WriteAllText(savePath, "{\"worldName\":\"" + worldName + "\",\"blocks\":[]}");
        File.WriteAllText(remainingSavePath, "{\"worldName\":\"" + remainingWorldName + "\",\"blocks\":[]}");

        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();
        menu.openLoad();

        Transform row = menu.savedWorldContainer.Find("SavedWorldRow_" + worldName);
        Assert.IsNotNull(row, "The saved world should have a row in the load list.");

        Button deleteButton = row.Find("DeleteWorldButton").GetComponent<Button>();
        Assert.AreEqual(new Color(0.72f, 0.24f, 0.22f, 1f), deleteButton.colors.normalColor);
        deleteButton.onClick.Invoke();

        Assert.IsTrue(File.Exists(savePath), "Opening confirmation must not delete the save.");
        TMPro.TMP_Text confirmationMessage = menu.LoadPanel.transform
            .Find("DeleteWorldConfirmation/ConfirmationDialog/ConfirmationMessage")
            .GetComponent<TMPro.TMP_Text>();
        Assert.AreEqual(TMPro.TextWrappingModes.Normal, confirmationMessage.textWrappingMode);
        Assert.AreEqual(TMPro.TextOverflowModes.Ellipsis, confirmationMessage.overflowMode);
        Assert.IsTrue(confirmationMessage.enableAutoSizing);

        Button cancelButton = menu.LoadPanel.transform
            .Find("DeleteWorldConfirmation/ConfirmationDialog/ConfirmationButtons/CancelDeleteButton")
            .GetComponent<Button>();
        cancelButton.onClick.Invoke();
        Assert.IsTrue(File.Exists(savePath), "Cancel must preserve the save.");

        yield return null;

        deleteButton.onClick.Invoke();
        Button confirmButton = menu.LoadPanel.transform
            .Find("DeleteWorldConfirmation/ConfirmationDialog/ConfirmationButtons/ConfirmDeleteButton")
            .GetComponent<Button>();
        confirmButton.onClick.Invoke();

        Assert.IsFalse(File.Exists(savePath), "Confirm should remove the save file.");
        Assert.IsFalse(
            WorldSaveSystem.GetSavedWorldNames().Contains(worldName),
            "Deleted worlds should no longer appear in the saved-world list."
        );
        yield return null;

        Transform remainingRow = menu.savedWorldContainer.Find("SavedWorldRow_" + remainingWorldName);
        Assert.IsNotNull(remainingRow, "The remaining world should still have a row.");
        Button remainingLoadButton = remainingRow.Find("LoadWorldButton").GetComponent<Button>();
        Assert.AreEqual(menu.menuStyler.buttonBackground, remainingLoadButton.colors.normalColor);
    }

    [UnityTest]
    public IEnumerator SavedWorldRowShowsAndLoadsWorldNameButton()
    {
        const string worldName = "TC_LoadButtonVisible";
        string savePath = Path.Combine(worldsDirectory, worldName + ".json");
        File.WriteAllText(savePath, "{\"worldName\":\"" + worldName + "\",\"blocks\":[]}");

        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();
        menu.openLoad();

        Transform row = menu.savedWorldContainer.Find("SavedWorldRow_" + worldName);
        Assert.IsNotNull(row);

        Button loadButton = row.Find("LoadWorldButton").GetComponent<Button>();
        Assert.IsNotNull(loadButton);
        Assert.AreEqual(worldName, loadButton.GetComponentInChildren<TMPro.TMP_Text>(true).text);
        Assert.IsTrue(loadButton.interactable);
        Canvas.ForceUpdateCanvases();
        Assert.Greater(
            loadButton.GetComponent<RectTransform>().rect.width,
            300f,
            "The world-name load button should remain visible beside the delete button."
        );

        loadButton.onClick.Invoke();
        yield return null;

        Assert.AreEqual(GameplayScene, SceneManager.GetActiveScene().name);
        WorldSaveSystem saveSystem = Object.FindFirstObjectByType<WorldSaveSystem>();
        Assert.IsNotNull(saveSystem);
        Assert.AreEqual(worldName, saveSystem.WorldName);
    }

    // ---------------------------------------------------------
    // TC-1.2.4
    // Saved project exists in filesystem
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_2_4_SaveExistsInFilesystem()
    {
        WorldSaveSystem.PendingWorldName =
            "TC_FileSystem";

        yield return LoadGameplay();

        WorldSaveSystem saveSystem =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        saveSystem.SaveNow();

        yield return null;

        string expectedPath = Path.Combine(
            worldsDirectory,
            "TC_FileSystem.json"
        );

        Assert.IsTrue(
            File.Exists(expectedPath),
            "Expected save file was not found: "
            + expectedPath
        );
    }

    // ---------------------------------------------------------
    // TC-1.2.5
    // Duplicate names must be rejected
    //
    // IMPORTANT:
    // TODO: Not Yet Implemented
    // ---------------------------------------------------------

    /*[UnityTest]
    public IEnumerator TC_1_2_5_DuplicateNameRejected()
    {
        const string name = "TC_Duplicate";

        WorldSaveSystem.PendingWorldName = name;

        yield return LoadGameplay();

        WorldSaveSystem first =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        first.SaveNow();

        yield return null;

        int before =
            WorldSaveSystem.GetSavedWorldNames()
                .Count(x => x == name);

        Assert.AreEqual(1, before);

        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();

        menu.worldNameInput.text = name;

        // Requirement:
        // duplicate creation should be rejected.
        menu.createWorld();

        yield return null;

        Assert.AreEqual(
            MainMenuScene,
            SceneManager.GetActiveScene().name,
            "Duplicate world name was accepted. " +
            "SR-1.2 requires duplicate names to be rejected."
        );
    }*/

    // ---------------------------------------------------------
    // TC-1.2 Integration
    // Multiple projects
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_2_CanHoldMultipleProjects()
    {
        string[] names =
        {
            "TC_Multiple_1",
            "TC_Multiple_2",
            "TC_Multiple_3"
        };

        foreach (string name in names)
        {
            WorldSaveSystem.PendingWorldName = name;

            yield return LoadGameplay();

            WorldSaveSystem saveSystem =
                Object.FindFirstObjectByType<WorldSaveSystem>();

            saveSystem.SaveNow();

            yield return null;
        }

        string[] saved =
            WorldSaveSystem.GetSavedWorldNames();

        foreach (string name in names)
        {
            Assert.Contains(name, saved);
        }
    }

    // ---------------------------------------------------------
    // TC-1.4.1
    // Blank save loads default world
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_4_1_BlankSaveLoadsDefaultWorld()
    {
        WorldSaveSystem.PendingWorldName =
            "TC_BlankWorld";

        yield return LoadGameplay();

        Assert.AreEqual(
            GameplayScene,
            SceneManager.GetActiveScene().name
        );

        WorldSaveSystem saveSystem =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        Assert.IsNotNull(saveSystem);

        Assert.AreEqual(
            "TC_BlankWorld",
            saveSystem.WorldName
        );
    }

    // ---------------------------------------------------------
    // TC-1.4.2
    // Circuit connections remain intact after loading a save
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_4_2_CircuitConnectionsSurviveSaveLoad()
    {
        const string worldName = "TC_1_4_2_CircuitConnections";
        WorldSaveSystem.PendingWorldName = worldName;
        yield return LoadGameplay();

        BasicCircuit placed = CreateBasicCircuit();
        yield return null;
        Netlist beforeLoad = AssertBasicCircuitConnections(placed);
        string[] originalConnections = ConnectionSignatures(beforeLoad);

        WorldSaveSystem saveSystem = Object.FindFirstObjectByType<WorldSaveSystem>();
        Assert.IsNotNull(saveSystem);
        saveSystem.SaveNow();

        yield return OpenSavedWorldFromMenu(worldName);

        BasicCircuit restored = FindBasicCircuit();
        Netlist afterLoad = AssertBasicCircuitConnections(restored);
        CollectionAssert.AreEquivalent(originalConnections, ConnectionSignatures(afterLoad));
    }

    // ---------------------------------------------------------
    // TC-1.4.3
    // Circuit logic remains intact after loading a save
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_4_3_CircuitLogicalBehaviorSurvivesSaveLoad()
    {
        if (!SimulationDriver.SimulationAvailable)
            Assert.Ignore("Native signal evaluation requires a supported platform.");

        const string worldName = "TC_1_4_3_CircuitBehavior";
        WorldSaveSystem.PendingWorldName = worldName;
        yield return LoadGameplay();

        CreateBasicCircuit();
        yield return null;
        WorldSaveSystem.Instance.SaveNow();

        yield return OpenSavedWorldFromMenu(worldName);

        BasicCircuit restored = FindBasicCircuit();
        AssertBasicCircuitConnections(restored);
        foreach (LogicSignalSource source in restored.Sources)
        {
            source.SetState(1);
        }

        SimulationDriver driver = Object.FindFirstObjectByType<SimulationDriver>();
        Assert.IsNotNull(driver);
        driver.Simulate(Object.FindObjectsByType<LogicSignalBlock>(FindObjectsSortMode.None));
        Assert.AreEqual(1, restored.Gate.DisplayedState, "AND(1, 1) should be high after loading.");
        Assert.AreEqual(1, restored.Led.SignalState);

        restored.Sources[0].SetState(0);
        driver.Simulate(Object.FindObjectsByType<LogicSignalBlock>(FindObjectsSortMode.None));
        Assert.AreEqual(0, restored.Gate.DisplayedState, "AND(0, 1) should be low after loading.");
        Assert.AreEqual(0, restored.Led.SignalState);
    }

    // ---------------------------------------------------------
    // TC-1.4 Integration
    // Existing save can open
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_4_OpenExistingSave()
    {
        const string worldName = "TC_OpenExistingCircuit";
        WorldSaveSystem.PendingWorldName = worldName;
        yield return LoadGameplay();

        CreateBasicCircuit();
        yield return null;
        WorldSaveSystem.Instance.SaveNow();

        yield return OpenSavedWorldFromMenu(worldName);

        BasicCircuit restored = FindBasicCircuit();
        AssertBasicCircuitConnections(restored);
    }

    // ---------------------------------------------------------
    // TC-5.1.1
    // World files serialize their blocks as valid JSON
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_5_1_1_SaveSerializesWorldBlocksAsJson()
    {
        const string worldName = "TC_5_1_1_Json";
        WorldSaveSystem.PendingWorldName = worldName;
        yield return LoadGameplay();

        BasicCircuit circuit = CreateBasicCircuit();
        WorldSaveSystem.Instance.SaveNow();

        SavedWorldRecord save = ReadSavedWorld(worldName);
        Assert.AreEqual(WorldSaveSystem.CurrentSaveVersion, save.version);
        Assert.AreEqual(worldName, save.worldName);

        Vector3Int[] circuitCells =
        {
            circuit.Gate.GridPosition,
            circuit.Sources[0].GridPosition,
            circuit.Sources[1].GridPosition,
            circuit.OutputWire.GridPosition,
            circuit.Led.GridPosition
        };
        WorldSaveSystem.SavedBlock[] circuitBlocks = save.blocks
            .Where(block => circuitCells.Contains(Vector3Int.RoundToInt(block.position)))
            .ToArray();

        CollectionAssert.AreEquivalent(
            new[] { "AND Gate", "Voltage Source", "Voltage Source", "Wires", "Viewer Block" },
            circuitBlocks.Select(block => block.prefabName)
        );

        WorldSaveSystem.SavedBlock savedWire =
            circuitBlocks.Single(block => block.prefabName == "Wires");
        Assert.IsTrue(savedWire.hasWireEndpointMask);
        Assert.AreEqual(circuit.OutputWire.EndpointMask, savedWire.wireEndpointMask);
    }

    // ---------------------------------------------------------
    // TC-5.1.2
    // World names with filesystem-special characters can be saved
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_5_1_2_SpecialCharactersInWorldNameAreSaved()
    {
        string worldName = "TC_5_1_2_Special" + Path.DirectorySeparatorChar + "Name";
        WorldSaveSystem.PendingWorldName = worldName;
        yield return LoadGameplay();

        WorldSaveSystem.Instance.SaveNow();

        string[] savePaths = Directory.GetFiles(worldsDirectory, "TC_5_1_2_Special*.json");
        Assert.AreEqual(1, savePaths.Length, "A sanitized save file should exist in the Worlds directory.");
        Assert.IsFalse(
            Path.GetFileName(savePaths[0]).Contains(Path.DirectorySeparatorChar.ToString()),
            "The path separator must not remain in the save filename."
        );

        SavedWorldRecord save = JsonUtility.FromJson<SavedWorldRecord>(File.ReadAllText(savePaths[0]));
        Assert.IsNotNull(save);
        Assert.AreEqual(worldName, save.worldName);
        CollectionAssert.Contains(WorldSaveSystem.GetSavedWorldNames(), worldName);
    }

    // ---------------------------------------------------------
    // TC-5.2.1
    // Modified component transforms survive saving and loading
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_5_2_1_ComponentTransformPersistsAfterSaveLoad()
    {
        const string worldName = "TC_5_2_1_ComponentTransform";
        WorldSaveSystem.PendingWorldName = worldName;
        yield return LoadGameplay();

        BasicCircuit placed = CreateBasicCircuit();
        Vector3 expectedPosition = placed.Led.transform.position + new Vector3(4f, 0f, 0f);
        Quaternion expectedRotation = Quaternion.Euler(0f, 45f, 0f);
        placed.Led.transform.position = expectedPosition;
        placed.Led.transform.rotation = expectedRotation;

        WorldSaveSystem.Instance.SaveNow();
        SavedWorldRecord save = ReadSavedWorld(worldName);
        WorldSaveSystem.SavedBlock savedLed = save.blocks.Single(block =>
            block.prefabName == "Viewer Block");
        Assert.That(Vector3.Distance(savedLed.position, expectedPosition), Is.LessThan(0.001f));
        Assert.That(Quaternion.Angle(savedLed.rotation, expectedRotation), Is.LessThan(0.01f));

        yield return OpenSavedWorldFromMenu(worldName);

        StateViewerBlock restoredLed = Object.FindObjectsByType<StateViewerBlock>(FindObjectsSortMode.None)
            .Single();
        Assert.That(Vector3.Distance(restoredLed.transform.position, expectedPosition), Is.LessThan(0.001f));
        Assert.That(Quaternion.Angle(restoredLed.transform.rotation, expectedRotation), Is.LessThan(0.01f));
    }

    // ---------------------------------------------------------
    // TC-5.2.2
    // Logic gate output remains consistent after saving and loading
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_5_2_2_LogicGateStateRemainsConsistentAfterSaveLoad()
    {
        if (!SimulationDriver.SimulationAvailable)
            Assert.Ignore("Native signal evaluation requires a supported platform.");

        const string worldName = "TC_5_2_2_GateState";
        WorldSaveSystem.PendingWorldName = worldName;
        yield return LoadGameplay();

        BasicCircuit placed = CreateBasicCircuit();
        yield return null;

        SimulationDriver driver = Object.FindFirstObjectByType<SimulationDriver>();
        Assert.IsNotNull(driver);
        placed.Sources[0].SetState(0);
        driver.Simulate(Object.FindObjectsByType<LogicSignalBlock>(FindObjectsSortMode.None));
        Assert.AreEqual(0, placed.Gate.DisplayedState, "AND(0, 1) should be low before saving.");

        WorldSaveSystem.Instance.SaveNow();
        SavedWorldRecord save = ReadSavedWorld(worldName);
        WorldSaveSystem.SavedBlock[] savedSources = save.blocks
            .Where(block => block.prefabName == "Voltage Source")
            .ToArray();
        Assert.AreEqual(2, savedSources.Length);

        yield return OpenSavedWorldFromMenu(worldName);

        BasicCircuit restored = FindBasicCircuit();
        AssertBasicCircuitConnections(restored);
        restored.Sources[0].SetState(0);
        restored.Sources[1].SetState(1);

        driver = Object.FindFirstObjectByType<SimulationDriver>();
        Assert.IsNotNull(driver);
        driver.Simulate(Object.FindObjectsByType<LogicSignalBlock>(FindObjectsSortMode.None));
        Assert.AreEqual(0, restored.Gate.DisplayedState, "AND(0, 1) should remain low after loading.");
        Assert.AreEqual(0, restored.Led.SignalState);

        restored.Sources[0].SetState(1);
        driver.Simulate(Object.FindObjectsByType<LogicSignalBlock>(FindObjectsSortMode.None));
        Assert.AreEqual(1, restored.Gate.DisplayedState, "AND(1, 1) should become high after loading.");
        Assert.AreEqual(1, restored.Led.SignalState);
    }

    // ---------------------------------------------------------
    // TC-5 System
    // Save and reopen a complete circuit world
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_5_SaveLoadRoundTripPreservesCircuitWorld()
    {
        const string worldName = "TC_5_SaveLoadCircuit";
        WorldSaveSystem.PendingWorldName = worldName;
        yield return LoadGameplay();

        BasicCircuit placed = CreateBasicCircuit();
        yield return null;
        Netlist beforeLoad = AssertBasicCircuitConnections(placed);
        string[] originalConnections = ConnectionSignatures(beforeLoad);
        WorldSaveSystem.Instance.SaveNow();

        SavedWorldRecord save = ReadSavedWorld(worldName);
        CollectionAssert.AreEquivalent(
            new[] { "AND Gate", "Voltage Source", "Voltage Source", "Wires", "Viewer Block" },
            save.blocks
                .Where(block => block.prefabName == "AND Gate" ||
                                block.prefabName == "Voltage Source" ||
                                block.prefabName == "Wires" ||
                                block.prefabName == "Viewer Block")
                .Select(block => block.prefabName)
                .ToArray()
        );

        yield return OpenSavedWorldFromMenu(worldName);

        BasicCircuit restored = FindBasicCircuit();
        Netlist afterLoad = AssertBasicCircuitConnections(restored);
        CollectionAssert.AreEquivalent(originalConnections, ConnectionSignatures(afterLoad));
    }

    // ---------------------------------------------------------
    // TC-1 System
    // Project Selection
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_ProjectSelectionSystem()
    {
        const string name =
            "TC_SystemProject";

        WorldSaveSystem.PendingWorldName = name;

        yield return LoadGameplay();

        WorldSaveSystem saveSystem =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        Assert.IsNotNull(saveSystem);

        saveSystem.SaveNow();

        yield return null;

        Assert.Contains(
            name,
            WorldSaveSystem.GetSavedWorldNames()
        );

        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();

        menu.openLoad();

        yield return null;

        Assert.IsTrue(menu.LoadPanel.activeSelf);
    }
}