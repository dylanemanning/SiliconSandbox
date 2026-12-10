// WorldBackupsMenuTests.cs — PlayMode tests for the Backups screen (PR-2).
//
// These drive the real MainMenu and SampleScene: the Load list's Backups button,
// the confirmation dialogs, the pause menu's Backups button, and a full
// save → back up → change → restore → reload round trip. The file-level rules
// are covered by the EditMode WorldBackupsTests.

using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class WorldBackupsMenuTests
{
    private const string MainMenuScene = "MainMenu";
    private const string GameplayScene = "SampleScene";
    private const string WorldPrefix = "TC_Backup";

    [SetUp]
    public void SetUp()
    {
        DeleteTestWorlds();
        WorldSaveSystem.PendingWorldName = null;
        WorldBackupsPanel.PendingWorldName = null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        WorldSaveSystem.PendingWorldName = null;
        WorldBackupsPanel.PendingWorldName = null;
        Time.timeScale = 1f;
        SceneManager.LoadScene("EmptyScene");
        yield return null;
        yield return null;
        DeleteTestWorlds();
    }

    private static void DeleteTestWorlds()
    {
        string worlds = Path.Combine(Application.persistentDataPath, "Worlds");
        if (!Directory.Exists(worlds)) return;
        foreach (string path in Directory.GetFiles(worlds, WorldPrefix + "*.json"))
        {
            WorldSaveSystem.DeleteSavedWorld(Path.GetFileNameWithoutExtension(path));
        }

        string backups = Path.Combine(worlds, "Backups");
        if (!Directory.Exists(backups)) return;
        foreach (string folder in Directory.GetDirectories(backups, WorldPrefix + "*"))
        {
            Directory.Delete(folder, true);
        }
    }

    private static void WriteEmptyWorld(string worldName, int version = WorldSaveSystem.CurrentSaveVersion)
    {
        string worlds = Path.Combine(Application.persistentDataPath, "Worlds");
        Directory.CreateDirectory(worlds);
        File.WriteAllText(
            Path.Combine(worlds, worldName + ".json"),
            "{\"version\":" + version + ",\"worldName\":\"" + worldName + "\",\"blocks\":[]}");
    }

    private static IEnumerator Load(string scene)
    {
        SceneManager.LoadScene(scene);
        yield return null;
        yield return null;
    }

    private static WorldBackupsPanel OpenPanelFromLoadList(string worldName)
    {
        MenuTraversal menu = Object.FindFirstObjectByType<MenuTraversal>();
        Assert.IsNotNull(menu, "MenuTraversal was not found in MainMenu.");
        menu.openLoad();

        Transform row = menu.savedWorldContainer.Find("SavedWorldRow_" + worldName);
        Assert.IsNotNull(row, "The saved world should have a row in the load list.");
        Transform backupsButton = row.Find("BackupsWorldButton");
        Assert.IsNotNull(backupsButton, "Each saved world row should have a Backups button.");
        backupsButton.GetComponent<Button>().onClick.Invoke();

        WorldBackupsPanel panel = WorldBackupsPanel.Current;
        Assert.IsNotNull(panel, "The Backups button should open the Backups panel.");
        Assert.AreEqual(worldName, panel.WorldName);
        return panel;
    }

    private static Button PanelButton(WorldBackupsPanel panel, string path)
    {
        Transform button = panel.transform.Find(path);
        Assert.IsNotNull(button, $"'{path}' was not found in the Backups panel.");
        return button.GetComponent<Button>();
    }

    private static Button RowButton(WorldBackupsPanel panel, string backupId, string buttonName) =>
        PanelButton(panel, $"BackupsBox/BackupsScroll/BackupsViewport/BackupsContent/BackupRow_{backupId}/{buttonName}");

    // ---- TC-2.1 / TC-2.3 through the menu ------------------------------------------

    [UnityTest]
    public IEnumerator TC_2_1_3_LoadListBackupsButton_ListsTheWorldsBackupsNewestFirst()
    {
        const string world = WorldPrefix + "List";
        WriteEmptyWorld(world);
        BackupInfo older = WorldBackups.Create(world).Backup;
        yield return null;
        BackupInfo newer = WorldBackups.Create(world).Backup;
        yield return Load(MainMenuScene);

        WorldBackupsPanel panel = OpenPanelFromLoadList(world);

        CollectionAssert.AreEqual(new[] { newer.Id, older.Id }, panel.Backups.Select(b => b.Id).ToArray());
        PanelButton(panel, "BackupsBox/BackupsActions/CreateBackupButton").onClick.Invoke();
        Assert.AreEqual(3, panel.Backups.Count);
        Assert.IsFalse(panel.StatusIsError, panel.StatusMessage);
        Assert.IsNotNull(RowButton(panel, panel.Backups[0].Id, "RestoreBackupButton"));
    }

    [UnityTest]
    public IEnumerator TC_2_3_2_DeletingABackup_AsksForConfirmationFirst()
    {
        const string world = WorldPrefix + "Delete";
        WriteEmptyWorld(world);
        BackupInfo keep = WorldBackups.Create(world).Backup;
        yield return null;
        BackupInfo remove = WorldBackups.Create(world).Backup;
        yield return Load(MainMenuScene);
        WorldBackupsPanel panel = OpenPanelFromLoadList(world);

        RowButton(panel, remove.Id, "DeleteBackupButton").onClick.Invoke();
        Assert.IsTrue(panel.IsDialogOpen, "Delete should ask for confirmation.");
        StringAssert.Contains("cannot be undone", panel.DialogMessage);
        Assert.IsTrue(File.Exists(remove.FilePath), "Asking must not delete anything.");

        PanelButton(panel, "ConfirmDeleteBackupDialog/DialogBox/DialogButtons/DialogCancelButton").onClick.Invoke();
        Assert.IsFalse(panel.IsDialogOpen);
        Assert.IsTrue(File.Exists(remove.FilePath), "Cancel must keep the backup.");

        RowButton(panel, remove.Id, "DeleteBackupButton").onClick.Invoke();
        PanelButton(panel, "ConfirmDeleteBackupDialog/DialogBox/DialogButtons/DialogConfirmButton").onClick.Invoke();

        Assert.IsFalse(File.Exists(remove.FilePath), "Confirm should remove the backup file.");
        CollectionAssert.AreEqual(new[] { keep.Id }, panel.Backups.Select(b => b.Id).ToArray());
        Assert.IsFalse(panel.StatusIsError, panel.StatusMessage);
    }

    [UnityTest]
    public IEnumerator TC_2_3_DeletingAWorld_DeletesItsBackupsAndSaysSo()
    {
        const string world = WorldPrefix + "WorldDelete";
        WriteEmptyWorld(world);
        Assert.IsTrue(WorldBackups.Create(world).Success);
        yield return Load(MainMenuScene);

        MenuTraversal menu = Object.FindFirstObjectByType<MenuTraversal>();
        menu.openLoad();
        menu.savedWorldContainer.Find("SavedWorldRow_" + world + "/DeleteWorldButton").GetComponent<Button>().onClick.Invoke();
        string message = menu.LoadPanel.transform
            .Find("DeleteWorldConfirmation/ConfirmationDialog/ConfirmationMessage")
            .GetComponent<TMPro.TMP_Text>().text;
        StringAssert.Contains("1 backup", message);

        menu.LoadPanel.transform
            .Find("DeleteWorldConfirmation/ConfirmationDialog/ConfirmationButtons/ConfirmDeleteButton")
            .GetComponent<Button>().onClick.Invoke();

        Assert.IsFalse(Directory.Exists(WorldBackups.GetBackupFolder(world)), "A deleted world's backups go with it.");
    }

    // ---- TC-2.2 restore ---------------------------------------------------------------

    [UnityTest]
    public IEnumerator TC_2_2_3_RestoringADamagedOrMissingBackup_ShowsAnErrorAndKeepsTheSave()
    {
        const string world = WorldPrefix + "Damaged";
        WriteEmptyWorld(world);
        BackupInfo damaged = WorldBackups.Create(world).Backup;
        File.WriteAllText(damaged.FilePath, "{\"version\":3,\"worldName\":");
        yield return null;
        BackupInfo missing = WorldBackups.Create(world).Backup;
        string saveBefore = File.ReadAllText(WorldBackups.GetSavePath(world));
        yield return Load(MainMenuScene);
        WorldBackupsPanel panel = OpenPanelFromLoadList(world);

        Assert.IsFalse(RowButton(panel, damaged.Id, "RestoreBackupButton").interactable,
            "A damaged backup can't be restored from its row.");
        panel.RequestRestore(damaged.Id);
        panel.ConfirmDialog();
        Assert.IsTrue(panel.StatusIsError);
        StringAssert.Contains("can't be restored", panel.StatusMessage);

        File.Delete(missing.FilePath);
        panel.RequestRestore(missing.Id);
        panel.ConfirmDialog();
        Assert.IsTrue(panel.StatusIsError);
        StringAssert.Contains("could not be found", panel.StatusMessage);

        Assert.AreEqual(saveBefore, File.ReadAllText(WorldBackups.GetSavePath(world)));
    }

    [UnityTest]
    public IEnumerator TC_2_2_2_RestoredBackup_ReloadsWithTheSameComponentsAndConnections()
    {
        const string world = WorldPrefix + "RoundTrip";
        WorldSaveSystem.PendingWorldName = world;
        yield return Load(GameplayScene);

        // Source -> wire -> LED along +Z (a source drives from its forward and
        // back faces only), away from the spawn point.
        Player player = Object.FindFirstObjectByType<Player>();
        Block sourcePrefab = player.blockPalette.FirstOrDefault(b =>
            b != null && b.GetComponent<LogicSignalSource>() != null && b.GetComponent<LogicClockSource>() == null);
        Block wirePrefab = player.blockPalette.FirstOrDefault(b => b != null && b.GetComponent<LogicWireBlock>() != null);
        Block ledPrefab = player.blockPalette.FirstOrDefault(b => b != null && b.GetComponent<StateViewerBlock>() != null);
        Assert.IsNotNull(sourcePrefab, "The block palette needs a signal source.");
        Assert.IsNotNull(wirePrefab, "The block palette needs a wire.");
        Assert.IsNotNull(ledPrefab, "The block palette needs an LED.");

        var origin = new Vector3Int(30, 3, 30);
        Object.Instantiate(sourcePrefab, origin, Quaternion.identity).GetComponent<LogicSignalSource>().SetState(1);
        LogicWireBlock wire = Object.Instantiate(wirePrefab, origin + Vector3Int.forward, Quaternion.identity)
            .GetComponent<LogicWireBlock>();
        wire.SetEndpointMask(LogicWireBlock.GetDirectionBit(Vector3Int.back) | LogicWireBlock.GetDirectionBit(Vector3Int.forward));
        Object.Instantiate(ledPrefab, origin + 2 * Vector3Int.forward, Quaternion.identity);
        yield return null;

        WorldSaveSystem.Instance.SaveNow();
        string[] blocksBefore = DescribeBlocks();
        string[] connectionsBefore = DescribeConnections();
        Assert.IsNotEmpty(connectionsBefore, "The test circuit should have a source-to-LED connection.");
        BackupResult backup = WorldBackups.Create(world);
        Assert.IsTrue(backup.Success, backup.Error);

        // Change the world after the backup: break the wire, add another LED.
        Object.Destroy(wire.gameObject);
        Object.Instantiate(ledPrefab, origin + 4 * Vector3Int.forward, Quaternion.identity);
        yield return null;
        WorldSaveSystem.Instance.SaveNow();
        CollectionAssert.AreNotEqual(blocksBefore, DescribeBlocks());

        // Restore from the main menu's Backups panel.
        yield return Load(MainMenuScene);
        WorldBackupsPanel panel = OpenPanelFromLoadList(world);
        RowButton(panel, backup.Backup.Id, "RestoreBackupButton").onClick.Invoke();
        Assert.IsTrue(panel.IsDialogOpen, "Restore should ask for confirmation.");
        PanelButton(panel, "ConfirmRestoreDialog/DialogBox/DialogButtons/DialogConfirmButton").onClick.Invoke();
        Assert.IsFalse(panel.StatusIsError, panel.StatusMessage);

        // Reopen the world: same blocks, same netlist.
        WorldSaveSystem.PendingWorldName = world;
        yield return Load(GameplayScene);
        yield return null;
        yield return null;

        CollectionAssert.AreEqual(blocksBefore, DescribeBlocks());
        CollectionAssert.AreEqual(connectionsBefore, DescribeConnections());
    }

    // Every placed block as "prefab@cell rotation wireMask", sorted.
    private static string[] DescribeBlocks() =>
        Object.FindObjectsByType<Block>(FindObjectsSortMode.None)
            .Where(b => !b.isGround)
            .Select(b =>
            {
                LogicWireBlock wire = b.GetComponent<LogicWireBlock>();
                string name = b.gameObject.name.Replace("(Clone)", string.Empty).Trim();
                return $"{name}@{Vector3Int.RoundToInt(b.transform.position)} " +
                       $"{Vector3Int.RoundToInt(b.transform.rotation.eulerAngles)} {(wire != null ? wire.EndpointMask : -1)}";
            })
            .OrderBy(s => s, System.StringComparer.Ordinal)
            .ToArray();

    // Every netlist connection as "fromCell -> toCell pin", sorted.
    private static string[] DescribeConnections()
    {
        Netlist netlist = NetlistBuilder.FromBlocks(Object.FindObjectsByType<LogicSignalBlock>(FindObjectsSortMode.None));
        return netlist.Connections
            .Select(c => $"{netlist.NodeBlock(c.FromId).GridPosition} -> {netlist.NodeBlock(c.ToId).GridPosition} {c.ToPin}")
            .OrderBy(s => s, System.StringComparer.Ordinal)
            .ToArray();
    }

    // ---- Pause menu ----------------------------------------------------------------

    [UnityTest]
    public IEnumerator PauseMenuBackupsButton_SavesAndOpensThisWorldsBackupsInTheMainMenu()
    {
        const string world = WorldPrefix + "Pause";
        WorldSaveSystem.PendingWorldName = world;
        yield return Load(GameplayScene);
        WorldSaveSystem.Instance.SaveNow();
        Assert.AreEqual(0, WorldBackups.Count(world), "A brand-new world has nothing to back up on opening.");

        WorldSaveSystem.PendingWorldName = world;
        yield return Load(GameplayScene);
        yield return null;
        yield return null;
        Assert.AreEqual(1, WorldBackups.List(world).Count(b => b.Kind == BackupKind.Open),
            "Opening a world with a save should back it up once.");

        PauseManager pause = Object.FindFirstObjectByType<PauseManager>();
        pause.PauseGame();
        Transform button = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Select(b => b.transform)
            .FirstOrDefault(t => t.name == "BackupsButton");
        Assert.IsNotNull(button, "The pause menu should have a Backups button.");
        button.GetComponent<Button>().onClick.Invoke();
        yield return null;
        yield return null;
        yield return null;

        Assert.AreEqual(MainMenuScene, SceneManager.GetActiveScene().name);
        Assert.IsNotNull(WorldBackupsPanel.Current, "The main menu should open the Backups panel.");
        Assert.AreEqual(world, WorldBackupsPanel.Current.WorldName);
        LogAssert.NoUnexpectedReceived();
    }

    // ---- TC-2.4 branch through the menu --------------------------------------------

    [UnityTest]
    public IEnumerator TC_2_4_1_BranchButton_MakesANewWorldThatAppearsInTheList()
    {
        const string world = WorldPrefix + "Branch";
        const string branch = WorldPrefix + "Branch2";
        WriteEmptyWorld(world);
        BackupInfo backup = WorldBackups.Create(world).Backup;
        yield return Load(MainMenuScene);
        WorldBackupsPanel panel = OpenPanelFromLoadList(world);

        RowButton(panel, backup.Id, "BranchBackupButton").onClick.Invoke();
        Assert.IsTrue(panel.IsDialogOpen);
        panel.SubmitBranch(world);
        Assert.IsTrue(panel.IsDialogOpen, "A name that is taken keeps the dialog open.");

        panel.SubmitBranch(branch);
        Assert.IsFalse(panel.IsDialogOpen);
        Assert.IsFalse(panel.StatusIsError, panel.StatusMessage);
        Assert.AreEqual(world, WorldBackups.GetBranchInfo(branch).SourceWorld);

        PanelButton(panel, "BackupsBox/BackupsActions/CloseBackupsButton").onClick.Invoke();
        yield return null;
        MenuTraversal menu = Object.FindFirstObjectByType<MenuTraversal>();
        Assert.IsNotNull(menu.savedWorldContainer.Find("SavedWorldRow_" + branch),
            "The branched world should be in the load list after closing Backups.");
    }
}
