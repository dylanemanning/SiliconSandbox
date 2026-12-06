using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TestTools;

public class ProjectSelectionTests
{
    private const string MainMenuScene = "MainMenu";
    private const string GameplayScene = "SampleScene";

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

    [UnityTest]
    public IEnumerator NewWorldNameCannotExceedTheDisplayedCharacterLimit()
    {
        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();
        menu.worldNameInput.text = new string('W', MenuTraversal.MaxWorldNameCharacters + 1);
        Assert.IsTrue(menu.duplicateWorldNameMessage.activeSelf);

        menu.createWorld();

        Assert.AreEqual(MainMenuScene, SceneManager.GetActiveScene().name);
        Assert.IsTrue(menu.duplicateWorldNameMessage.activeSelf);
        StringAssert.Contains(MenuTraversal.MaxWorldNameCharacters.ToString(),
            menu.duplicateWorldNameMessage.GetComponent<TMPro.TMP_Text>().text);
    }

    [UnityTest]
    public IEnumerator ExitingGameplayImmediatelySavesTheCurrentSourceState()
    {
        const string worldName = "TC_SourceStateOnExit";
        WorldSaveSystem.PendingWorldName = worldName;
        yield return LoadGameplay();

        GameObject sourceObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
        sourceObject.name = "TC exit source";
        sourceObject.AddComponent<Block>();
        LogicSignalSource source = sourceObject.AddComponent<LogicSignalSource>();
        source.SetState(1);

        Object.FindFirstObjectByType<PauseManager>().ReturnToMainMenu();
        yield return null;
        yield return null;

        string savePath = Path.Combine(worldsDirectory, worldName + ".json");
        Assert.IsTrue(File.Exists(savePath));
        string saveJson = File.ReadAllText(savePath, Encoding.UTF8);
        StringAssert.Contains("\"hasSourceState\": true", saveJson);
        StringAssert.Contains("\"sourceState\": 1", saveJson);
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
        File.WriteAllText(savePath, "{\"version\":4,\"worldName\":\"" + worldName + "\",\"blocks\":[]}");
        File.WriteAllText(remainingSavePath, "{\"version\":4,\"worldName\":\"" + remainingWorldName + "\",\"blocks\":[]}");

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
        File.WriteAllText(savePath, "{\"version\":4,\"worldName\":\"" + worldName + "\",\"blocks\":[]}");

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

    [UnityTest]
    public IEnumerator SavedWorldCopyButtonCopiesWorldWithoutLeavingLoadScreen()
    {
        const string worldName = "TC_CopyButton";
        string sourcePath = Path.Combine(worldsDirectory, worldName + ".json");
        string copyPath = Path.Combine(worldsDirectory, worldName + "_2.json");
        File.WriteAllText(sourcePath, "{\"version\":4,\"worldName\":\"" + worldName + "\",\"blocks\":[]}");

        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();
        menu.openLoad();
        Transform row = menu.savedWorldContainer.Find("SavedWorldRow_" + worldName);
        Assert.IsNotNull(row);

        Button copyButton = row.Find("CopyWorldButton").GetComponent<Button>();
        Assert.IsNotNull(copyButton);
        Assert.AreNotEqual(Color.red, copyButton.colors.normalColor);
        copyButton.onClick.Invoke();

        Assert.AreEqual(MainMenuScene, SceneManager.GetActiveScene().name);
        Assert.IsTrue(File.Exists(sourcePath));
        Assert.IsTrue(File.Exists(copyPath));
        StringAssert.Contains("\"worldName\": \"TC_CopyButton_2\"", File.ReadAllText(copyPath));
        Assert.IsNotNull(menu.savedWorldContainer.Find("SavedWorldRow_" + worldName + "_2"));
    }

    [UnityTest]
    public IEnumerator CopyingOriginalWorldAgainUsesHighestExistingCopyNumber()
    {
        const string worldName = "TC_CopySequence";
        File.WriteAllText(
            Path.Combine(worldsDirectory, worldName + ".json"),
            "{\"version\":4,\"worldName\":\"" + worldName + "\",\"blocks\":[]}"
        );

        yield return LoadMainMenu();

        MenuTraversal menu = GetMenu();
        menu.openLoad();

        for (int copyNumber = 2; copyNumber <= 4; copyNumber++)
        {
            Transform sourceRow = menu.savedWorldContainer.Find("SavedWorldRow_" + worldName);
            Assert.IsNotNull(sourceRow);
            sourceRow.Find("CopyWorldButton").GetComponent<Button>().onClick.Invoke();

            string expectedCopyName = worldName + "_" + copyNumber;
            string expectedPath = Path.Combine(worldsDirectory, expectedCopyName + ".json");
            Assert.IsTrue(File.Exists(expectedPath), $"Expected copy '{expectedCopyName}' to be created.");
            StringAssert.Contains(
                "\"worldName\": \"" + expectedCopyName + "\"",
                File.ReadAllText(expectedPath)
            );
        }

        Transform numberedCopyRow = menu.savedWorldContainer.Find("SavedWorldRow_" + worldName + "_2");
        Assert.IsNotNull(numberedCopyRow);
        numberedCopyRow.Find("CopyWorldButton").GetComponent<Button>().onClick.Invoke();
        Assert.IsTrue(File.Exists(Path.Combine(worldsDirectory, worldName + "_5.json")));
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

    [UnityTest]
    public IEnumerator ExportWorldWritesACopyOfTheCurrentSave()
    {
        const string worldName = "TC_ExportSource";
        string exportPath = Path.Combine(worldsDirectory, "TC_ExportCopy.json");
        WorldSaveSystem.PendingWorldName = worldName;

        yield return LoadGameplay();

        WorldSaveSystem saveSystem = Object.FindFirstObjectByType<WorldSaveSystem>();
        Assert.IsNotNull(saveSystem);
        saveSystem.ExportWorld(exportPath);

        Assert.IsTrue(File.Exists(exportPath));
        StringAssert.Contains("\"worldName\": \"TC_ExportSource\"", File.ReadAllText(exportPath));
    }

    [Test]
    public void CopySavedWorldCreatesRenamedSaveAndPreservesOriginal()
    {
        const string sourceWorldName = "TC_CopySource";
        const string copyWorldName = "TC_CopySource_2";
        string sourcePath = Path.Combine(worldsDirectory, sourceWorldName + ".json");
        string copyPath = Path.Combine(worldsDirectory, copyWorldName + ".json");
        File.WriteAllText(
            sourcePath,
            "{\"version\":4,\"worldName\":\"TC_CopySource\",\"blocks\":[{" +
            "\"prefabName\":\"Cube\",\"position\":{\"x\":0,\"y\":0,\"z\":0}," +
            "\"rotation\":{\"x\":0,\"y\":0,\"z\":0,\"w\":1},\"scale\":{\"x\":1,\"y\":1,\"z\":1}," +
            "\"footprintSize\":{\"x\":1,\"y\":1,\"z\":1},\"isGround\":false," +
            "\"hasWireEndpointMask\":false,\"wireEndpointMask\":0,\"hasSourceState\":false,\"sourceState\":0}]}"
        );

        Assert.IsTrue(
            WorldSaveSystem.TryCopySavedWorld(sourceWorldName, copyWorldName, out string error),
            error
        );
        Assert.IsTrue(File.Exists(sourcePath));
        Assert.IsTrue(File.Exists(copyPath));
        StringAssert.Contains("\"worldName\": \"TC_CopySource_2\"", File.ReadAllText(copyPath));
        StringAssert.Contains("\"prefabName\": \"Cube\"", File.ReadAllText(copyPath));

        Assert.IsFalse(WorldSaveSystem.TryCopySavedWorld(sourceWorldName, copyWorldName, out error));
        StringAssert.Contains("Already Exists", error);
    }

    [UnityTest]
    public IEnumerator RenameWorldUpdatesItsSaveNameAndPath()
    {
        const string originalName = "TC_RenameSource";
        const string renamedName = "TC_RenameTarget";
        WorldSaveSystem.PendingWorldName = originalName;

        yield return LoadGameplay();

        WorldSaveSystem saveSystem = Object.FindFirstObjectByType<WorldSaveSystem>();
        Assert.IsNotNull(saveSystem);
        saveSystem.SaveNow();

        Assert.IsTrue(saveSystem.TryRenameWorld(renamedName, out string error), error);
        Assert.AreEqual(renamedName, saveSystem.WorldName);
        Assert.IsFalse(File.Exists(Path.Combine(worldsDirectory, originalName + ".json")));

        string renamedPath = Path.Combine(worldsDirectory, renamedName + ".json");
        Assert.IsTrue(File.Exists(renamedPath));
        StringAssert.Contains("\"worldName\": \"TC_RenameTarget\"", File.ReadAllText(renamedPath));
    }

    [UnityTest]
    public IEnumerator PauseMenuCanRenameWorldFromItsTitle()
    {
        const string originalName = "TC_PauseRename";
        const string renamedName = "TC_PauseRenamed";
        WorldSaveSystem.PendingWorldName = originalName;

        yield return LoadGameplay();

        PauseManager pauseManager = Object.FindFirstObjectByType<PauseManager>();
        Assert.IsNotNull(pauseManager);
        pauseManager.PauseGame();

        Transform pausePanel = GameObject.Find("PausePanel").transform;
        Button editButton = pausePanel.Find("EditWorldNameButton").GetComponent<Button>();
        Assert.AreEqual("Edit", editButton.GetComponentInChildren<TMPro.TMP_Text>().text);
        editButton.onClick.Invoke();

        Transform editRoot = pausePanel.Find("WorldNameEditField");
        TMPro.TMP_InputField input = editRoot.GetComponent<TMPro.TMP_InputField>();
        Assert.IsNotNull(input);
        input.text = renamedName;
        Button confirmButton = pausePanel.Find("ConfirmWorldNameButton").GetComponent<Button>();
        Assert.AreEqual("Save", confirmButton.GetComponentInChildren<TMPro.TMP_Text>().text);
        Assert.Greater(confirmButton.GetComponent<RectTransform>().rect.width, 90f);
        confirmButton.onClick.Invoke();

        WorldSaveSystem saveSystem = Object.FindFirstObjectByType<WorldSaveSystem>();
        Assert.AreEqual(renamedName, saveSystem.WorldName);
        Assert.IsTrue(File.Exists(Path.Combine(worldsDirectory, renamedName + ".json")));
        Assert.IsFalse(File.Exists(Path.Combine(worldsDirectory, originalName + ".json")));
        pauseManager.ResumeGame();
    }

    [Test]
    public void ImportingWorldUsesTheEnteredNameAndPreservesSavedBlocks()
    {
        const string importedWorldName = "TC_ImportedWorld";
        string sourcePath = Path.Combine(worldsDirectory, "TC_ImportSource.json");
        string destinationPath = Path.Combine(worldsDirectory, importedWorldName + ".json");
        File.WriteAllText(
            sourcePath,
            "{\"version\":4,\"worldName\":\"Original\",\"blocks\":[{" +
            "\"prefabName\":\"Cube\",\"position\":{\"x\":0,\"y\":0,\"z\":0}," +
            "\"rotation\":{\"x\":0,\"y\":0,\"z\":0,\"w\":1},\"scale\":{\"x\":1,\"y\":1,\"z\":1}," +
            "\"footprintSize\":{\"x\":1,\"y\":1,\"z\":1},\"isGround\":false," +
            "\"hasWireEndpointMask\":false,\"wireEndpointMask\":0,\"hasSourceState\":false,\"sourceState\":0}]}"
        );

        Assert.IsTrue(
            WorldSaveSystem.TryImportWorld(sourcePath, importedWorldName, out string error),
            error
        );

        string importedJson = File.ReadAllText(destinationPath);
        StringAssert.Contains("\"worldName\": \"TC_ImportedWorld\"", importedJson);
        StringAssert.Contains("\"prefabName\": \"Cube\"", importedJson);
    }

    [TestCase("")]
    [TestCase("not json")]
    [TestCase("[]")]
    [TestCase("{\"version\":4,\"worldName\":\"Missing blocks\"}")]
    [TestCase("{\"version\":5,\"worldName\":\"Unsupported\",\"blocks\":[]}")]
    [TestCase("{\"version\":4,\"worldName\":\"Bad transform\",\"blocks\":[{}]}")]
    public void WorldJsonValidationRejectsInvalidStructures(string json)
    {
        Assert.IsFalse(WorldFileValidator.TryValidate(json, out string error));
        Assert.IsNotEmpty(error);
    }

    [Test]
    public void WorldJsonValidationAcceptsACompleteSave()
    {
        const string json =
            "{\"version\":4,\"worldName\":\"Valid world\",\"blocks\":[{" +
            "\"prefabName\":\"Cube\",\"position\":{\"x\":0,\"y\":1,\"z\":2}," +
            "\"rotation\":{\"x\":0,\"y\":0,\"z\":0,\"w\":1},\"scale\":{\"x\":1,\"y\":1,\"z\":1}," +
            "\"footprintSize\":{\"x\":1,\"y\":1,\"z\":1},\"isGround\":false," +
            "\"hasWireEndpointMask\":false,\"wireEndpointMask\":0,\"hasSourceState\":false,\"sourceState\":0}]}";

        Assert.IsTrue(WorldFileValidator.TryValidate(json, out string error), error);
    }

    [Test]
    public void WorldJsonValidationRejectsExcessiveFileSizeAndBlockCount()
    {
        string oversizedPath = Path.Combine(worldsDirectory, "TC_OversizedImport.json");
        try
        {
            using (FileStream stream = new FileStream(oversizedPath, FileMode.Create, FileAccess.Write))
            {
                stream.SetLength((long)WorldFileValidator.MaxFileSizeBytes + 1);
            }
            Assert.IsFalse(WorldFileValidator.TryReadFile(oversizedPath, out _, out string sizeError));
            StringAssert.Contains("64 MiB", sizeError);
        }
        finally
        {
            if (File.Exists(oversizedPath)) File.Delete(oversizedPath);
        }

        string tooManyBlocks =
            "{\"version\":4,\"worldName\":\"Too many\",\"blocks\":[" +
            string.Join(",", Enumerable.Repeat("null", WorldFileValidator.MaxBlocks + 1)) + "]}";
        Assert.IsFalse(WorldFileValidator.TryValidate(tooManyBlocks, out string blockError));
        StringAssert.Contains("too many blocks", blockError);
    }

    [Test]
    public void WorldJsonValidationAcceptsMoreThanTheLegacyBlockLimit()
    {
        const string block =
            "{\"prefabName\":\"Cube\",\"position\":{\"x\":0,\"y\":1,\"z\":2}," +
            "\"rotation\":{\"x\":0,\"y\":0,\"z\":0,\"w\":1},\"scale\":{\"x\":1,\"y\":1,\"z\":1}," +
            "\"footprintSize\":{\"x\":1,\"y\":1,\"z\":1},\"isGround\":false," +
            "\"hasWireEndpointMask\":false,\"wireEndpointMask\":0,\"hasSourceState\":false,\"sourceState\":0}";
        string json =
            "{\"version\":4,\"worldName\":\"Larger import\",\"blocks\":[" +
            string.Join(",", Enumerable.Repeat(block, 257)) + "]}";

        Assert.IsTrue(WorldFileValidator.TryValidate(json, out string error), error);
    }

    [UnityTest]
    public IEnumerator ExistingSavedWorldDoesNotRunImportNameValidation()
    {
        const string worldName = "TC_ExistingWorldNameBeyondImportLimit";
        string path = Path.Combine(worldsDirectory, worldName + ".json");
        File.WriteAllText(path, "{\"version\":4,\"worldName\":\"" + worldName + "\",\"blocks\":[]}");
        WorldSaveSystem.ConsumePendingLoadError();
        WorldSaveSystem.PendingWorldName = worldName;

        yield return LoadGameplay();
        for (int frame = 0; frame < 5; frame++) yield return null;

        Assert.IsNotNull(WorldSaveSystem.Instance);
        Assert.AreEqual(worldName, WorldSaveSystem.Instance.WorldName);
        Assert.IsNull(WorldSaveSystem.ConsumePendingLoadError());
    }

    // ---------------------------------------------------------
    // TC-1.2.5
    // Duplicate names must be rejected
    // ---------------------------------------------------------

    [UnityTest]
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
    }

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
    // TC-1.4 Integration
    // Existing save can open
    // ---------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_1_4_OpenExistingSave()
    {
        const string name =
            "TC_OpenExisting";

        WorldSaveSystem.PendingWorldName = name;

        yield return LoadGameplay();

        WorldSaveSystem saveSystem =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        saveSystem.SaveNow();

        yield return LoadMainMenu();

        WorldSaveSystem.PendingWorldName = name;

        yield return LoadGameplay();

        WorldSaveSystem loaded =
            Object.FindFirstObjectByType<WorldSaveSystem>();

        Assert.IsNotNull(loaded);
        Assert.AreEqual(name, loaded.WorldName);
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