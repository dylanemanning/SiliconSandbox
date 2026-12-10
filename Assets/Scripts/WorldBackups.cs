// WorldBackups.cs — file-level backups of world saves (PR-2, SR-2.1 to SR-2.4;
// NFR-7 autosave backups).
//
// A backup is a byte-for-byte copy of a world's save file at one moment, kept in
//   <Worlds>/Backups/<sanitized world name>/<UTC yyyyMMdd-HHmmss-fff>_<kind>.json
// Because it is the same format as the save, restoring is a copy back. The one
// exception: if the world was renamed after the backup was taken, the restored
// copy gets the world's current name, so the save still matches its file.
//
// A world made by branching from a backup (SR-2.4) records where it came from in
//   <Worlds>/Backups/<sanitized world name>/branch-info.json
// That file is not a backup: List() and the other operations ignore it.
//
// Every operation returns a BackupResult with a readable Error instead of
// throwing, so menus can show the message directly (TC-2.2.3).
//
// This class only touches files. It never reads or changes the open scene, so it
// is safe to call from the main menu and from EditMode tests. Restore refuses to
// run while the same world is open, since the open world's next autosave would
// overwrite the restored file.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

public enum BackupKind
{
    Manual,   // Create Backup button
    Open,     // taken automatically when a world finishes loading
    Restore,  // the current save, taken automatically just before a restore
    Auto      // taken every few minutes while a world is open (NFR-7)
}

// Where a branched world came from (SR-2.4, TC-2.4.3).
public sealed class BranchInfo
{
    public string SourceWorld { get; internal set; }
    public string SourceBackupId { get; internal set; }
    public DateTime SourceBackupUtc { get; internal set; }
    public DateTime BranchedUtc { get; internal set; }
}

public sealed class BackupInfo
{
    public string WorldName { get; internal set; }
    public string Id { get; internal set; }
    public BackupKind Kind { get; internal set; }
    public DateTime CreatedUtc { get; internal set; }
    public DateTime CreatedLocal => CreatedUtc.ToLocalTime();
    public long SizeBytes { get; internal set; }
    public string FilePath { get; internal set; }

    // Filled in by List(): a backup that can't be read is still listed, with
    // IsValid false and Error saying why, so the player can see and delete it.
    public bool IsValid { get; internal set; }
    public int BlockCount { get; internal set; }
    public int SaveVersion { get; internal set; }
    public string Error { get; internal set; }
}

public sealed class BackupResult
{
    public bool Success { get; private set; }
    public string Error { get; private set; }

    // The backup that was created, restored or deleted. For Restore, the backup
    // of the save that was replaced is in SafetyBackup. Both can be null.
    public BackupInfo Backup { get; private set; }
    public BackupInfo SafetyBackup { get; private set; }

    // True when an automatic open backup was not needed (no save yet, or an
    // identical backup already exists). Still counts as Success.
    public bool Skipped { get; private set; }

    internal static BackupResult Ok(BackupInfo backup = null, BackupInfo safetyBackup = null) =>
        new BackupResult { Success = true, Backup = backup, SafetyBackup = safetyBackup };

    internal static BackupResult NotNeeded() => new BackupResult { Success = true, Skipped = true };

    internal static BackupResult Fail(string error) => new BackupResult { Success = false, Error = error };
}

public static class WorldBackups
{
    // Automatic open backups beyond this many are deleted, oldest first.
    // Manual and restore backups are never deleted automatically.
    public const int MaxOpenBackups = 10;

    // NFR-7: while a world is open it is backed up every AutoBackupIntervalSeconds
    // (WorldSaveSystem runs the timer). Autosave backups older than
    // AutoBackupMaxAgeMinutes are deleted, but the newest AutoBackupsAlwaysKept
    // are always kept, however old they are.
    public const float AutoBackupIntervalSeconds = 5f * 60f;
    public const int AutoBackupMaxAgeMinutes = 20;
    public const int AutoBackupsAlwaysKept = 4;

    // Same limit as MenuTraversal.MaxWorldNameCharacters (PR #151). Keep in step.
    // TODO when merging with #151: use its constant and IsValidWorldName instead.
    public const int MaxWorldNameLength = 20;

    // Names a new world can't use. "tutorial" is the tutorial world in PR #151
    // (WorldSaveSystem.TutorialWorldName) and is hidden from the Load list.
    public static readonly string[] ReservedWorldNames = { "tutorial" };

    private const string BackupFolderName = "Backups";
    private const string BranchInfoFileName = "branch-info.json";
    private const string TimestampFormat = "yyyyMMdd-HHmmss-fff";
    private static readonly Regex IdPattern =
        new Regex(@"^(\d{8}-\d{6}-\d{3})_(manual|open|restore|auto)$", RegexOptions.CultureInvariant);
    // The top-level "worldName": "..." pair JsonUtility writes (escapes allowed).
    private static readonly Regex WorldNameField =
        new Regex("(\"worldName\"\\s*:\\s*\")(?:[^\"\\\\]|\\\\.)*\"", RegexOptions.CultureInvariant);

    private static string worldsRootOverride;

    // Folder holding the world saves. Defaults to the folder WorldSaveSystem
    // uses; tests point it at a temporary folder. Set to null for the default.
    public static string WorldsRoot
    {
        get => worldsRootOverride ?? Path.Combine(Application.persistentDataPath, "Worlds");
        set => worldsRootOverride = value;
    }

    // Source of backup timestamps. Tests replace it to control ordering.
    public static Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

    // ---- Paths ---------------------------------------------------------------

    public static string GetSavePath(string worldName) =>
        Path.Combine(WorldsRoot, SanitizeFileName(worldName) + ".json");

    public static string GetBackupFolder(string worldName) =>
        Path.Combine(WorldsRoot, BackupFolderName, SanitizeFileName(worldName));

    // ---- Create --------------------------------------------------------------

    public static BackupResult Create(string worldName, BackupKind kind = BackupKind.Manual)
    {
        if (string.IsNullOrWhiteSpace(worldName)) return BackupResult.Fail("No world name was given.");

        string savePath = GetSavePath(worldName);
        if (!File.Exists(savePath))
            return BackupResult.Fail($"'{worldName}' has no save file yet, so there is nothing to back up.");

        try
        {
            string folder = GetBackupFolder(worldName);
            Directory.CreateDirectory(folder);

            // Ids are timestamps, so two backups in the same millisecond would
            // clash; move the later one forward until its name is free.
            DateTime created = TruncateToMilliseconds(UtcNow());
            string backupPath = Path.Combine(folder, MakeId(created, kind) + ".json");
            while (File.Exists(backupPath))
            {
                created = created.AddMilliseconds(1);
                backupPath = Path.Combine(folder, MakeId(created, kind) + ".json");
            }

            File.Copy(savePath, backupPath, false);
            return BackupResult.Ok(Describe(worldName, backupPath, readContents: false));
        }
        catch (Exception exception)
        {
            return BackupResult.Fail($"Could not back up '{worldName}': {exception.Message}");
        }
    }

    // Called once a world has finished loading successfully. Copies the save as
    // it is on disk, unless an identical backup already exists (opening a world
    // without changing it, or reopening right after a restore), then prunes old
    // open backups. A world with no save file yet gets none.
    public static BackupResult CreateOpenBackup(string worldName)
    {
        if (string.IsNullOrWhiteSpace(worldName)) return BackupResult.Fail("No world name was given.");

        string savePath = GetSavePath(worldName);
        if (!File.Exists(savePath)) return BackupResult.NotNeeded();

        try
        {
            if (MatchesExistingBackup(worldName, savePath)) return BackupResult.NotNeeded();
        }
        catch (Exception exception)
        {
            return BackupResult.Fail($"Could not check the backups of '{worldName}': {exception.Message}");
        }

        BackupResult result = Create(worldName, BackupKind.Open);
        if (result.Success) PruneOpenBackups(worldName);
        return result;
    }

    // NFR-7 autosave backup. WorldSaveSystem calls this on its timer, right after
    // saving. Skipped when nothing changed since the newest autosave backup.
    // Then deletes autosave backups older than AutoBackupMaxAgeMinutes, always
    // keeping the newest AutoBackupsAlwaysKept. Other kinds are never touched.
    public static BackupResult CreateAutoBackup(string worldName)
    {
        if (string.IsNullOrWhiteSpace(worldName)) return BackupResult.Fail("No world name was given.");

        string savePath = GetSavePath(worldName);
        if (!File.Exists(savePath)) return BackupResult.NotNeeded();

        BackupResult result;
        try
        {
            BackupInfo newestAuto = List(worldName, readContents: false).Find(b => b.Kind == BackupKind.Auto);
            result = newestAuto != null && FilesEqual(savePath, newestAuto.FilePath)
                ? BackupResult.NotNeeded()
                : Create(worldName, BackupKind.Auto);
        }
        catch (Exception exception)
        {
            return BackupResult.Fail($"Could not check the backups of '{worldName}': {exception.Message}");
        }

        if (result.Success) PruneAutoBackups(worldName);
        return result;
    }

    // ---- List ----------------------------------------------------------------

    // Every backup of the world, newest first. Unreadable backups are included
    // with IsValid false. A world with no backups gives an empty list.
    public static List<BackupInfo> List(string worldName) => List(worldName, readContents: true);

    // Number of backups the world has, without opening any of them.
    public static int Count(string worldName) => List(worldName, readContents: false).Count;

    private static List<BackupInfo> List(string worldName, bool readContents)
    {
        var backups = new List<BackupInfo>();
        if (string.IsNullOrWhiteSpace(worldName)) return backups;

        string folder = GetBackupFolder(worldName);
        if (!Directory.Exists(folder)) return backups;

        foreach (string path in Directory.GetFiles(folder, "*.json"))
        {
            if (!TryParseId(Path.GetFileNameWithoutExtension(path), out _, out _)) continue;
            backups.Add(Describe(worldName, path, readContents));
        }

        backups.Sort((a, b) => string.CompareOrdinal(b.Id, a.Id));
        return backups;
    }

    // ---- Restore -------------------------------------------------------------

    // Replaces the world's save with the backup. Checks the backup can be loaded
    // before touching anything, and backs up the current save first (kind
    // Restore) so a restore can itself be undone.
    public static BackupResult Restore(string worldName, string backupId)
    {
        if (string.IsNullOrWhiteSpace(worldName)) return BackupResult.Fail("No world name was given.");
        if (!TryParseId(backupId, out _, out _)) return BackupResult.Fail($"'{backupId}' is not a valid backup id.");

        if (IsWorldOpen(worldName))
            return BackupResult.Fail($"Close '{worldName}' before restoring one of its backups.");

        string backupPath = Path.Combine(GetBackupFolder(worldName), backupId + ".json");
        if (!File.Exists(backupPath))
            return BackupResult.Fail($"The backup from {DescribeTime(backupId)} could not be found. It may have been deleted.");

        string problem = CheckSaveFile(backupPath, out _, out _, out string savedName);
        if (problem != null)
            return BackupResult.Fail($"The backup from {DescribeTime(backupId)} can't be restored: {problem}");

        // A world renamed since this backup was taken: give the copy the world's
        // current name, or the save would no longer match its own file name.
        string renamedContents = null;
        if (!string.Equals(savedName, worldName.Trim(), StringComparison.Ordinal))
        {
            renamedContents = WithWorldName(File.ReadAllText(backupPath), worldName.Trim());
            if (renamedContents == null)
                return BackupResult.Fail($"The backup from {DescribeTime(backupId)} can't be restored: its world name could not be updated.");
        }

        BackupInfo safetyBackup = null;
        string savePath = GetSavePath(worldName);
        if (File.Exists(savePath))
        {
            BackupResult safety = Create(worldName, BackupKind.Restore);
            if (!safety.Success)
                return BackupResult.Fail($"Restore cancelled, because the current world could not be backed up first. {safety.Error}");
            safetyBackup = safety.Backup;
        }

        try
        {
            Directory.CreateDirectory(WorldsRoot);
            if (renamedContents == null) CopySafely(backupPath, savePath);
            else WriteAllTextSafely(savePath, renamedContents, overwrite: true);
        }
        catch (Exception exception)
        {
            return BackupResult.Fail($"Could not restore '{worldName}': {exception.Message}");
        }

        return BackupResult.Ok(Describe(worldName, backupPath, readContents: true), safetyBackup);
    }

    // ---- Delete --------------------------------------------------------------

    public static BackupResult Delete(string worldName, string backupId)
    {
        if (string.IsNullOrWhiteSpace(worldName)) return BackupResult.Fail("No world name was given.");
        if (!TryParseId(backupId, out _, out _)) return BackupResult.Fail($"'{backupId}' is not a valid backup id.");

        string backupPath = Path.Combine(GetBackupFolder(worldName), backupId + ".json");
        if (!File.Exists(backupPath))
            return BackupResult.Fail($"The backup from {DescribeTime(backupId)} could not be found. It may already be deleted.");

        try
        {
            BackupInfo info = Describe(worldName, backupPath, readContents: false);
            File.Delete(backupPath);
            return BackupResult.Ok(info);
        }
        catch (Exception exception)
        {
            return BackupResult.Fail($"Could not delete the backup from {DescribeTime(backupId)}: {exception.Message}");
        }
    }

    // Removes every backup of the world. For deleting the world itself.
    public static BackupResult DeleteAll(string worldName)
    {
        if (string.IsNullOrWhiteSpace(worldName)) return BackupResult.Fail("No world name was given.");

        string folder = GetBackupFolder(worldName);
        if (!Directory.Exists(folder)) return BackupResult.Ok();

        try
        {
            Directory.Delete(folder, true);
            return BackupResult.Ok();
        }
        catch (Exception exception)
        {
            return BackupResult.Fail($"Could not delete the backups of '{worldName}': {exception.Message}");
        }
    }

    // ---- Branch (SR-2.4) -----------------------------------------------------

    // Makes a new world from a backup. The original world and all its backups
    // are left exactly as they were (TC-2.4.2). The new world remembers where it
    // came from (GetBranchInfo, TC-2.4.3). Result.Backup is the backup used.
    public static BackupResult Branch(string worldName, string backupId, string newWorldName)
    {
        if (string.IsNullOrWhiteSpace(worldName)) return BackupResult.Fail("No world name was given.");
        if (!TryParseId(backupId, out _, out _)) return BackupResult.Fail($"'{backupId}' is not a valid backup id.");

        string nameProblem = CheckNewWorldName(newWorldName);
        if (nameProblem != null) return BackupResult.Fail(nameProblem);
        newWorldName = newWorldName.Trim();

        string backupPath = Path.Combine(GetBackupFolder(worldName), backupId + ".json");
        if (!File.Exists(backupPath))
            return BackupResult.Fail($"The backup from {DescribeTime(backupId)} could not be found. It may have been deleted.");

        string problem = CheckSaveFile(backupPath, out _, out _, out _);
        if (problem != null)
            return BackupResult.Fail($"The backup from {DescribeTime(backupId)} can't be branched: {problem}");

        try
        {
            string contents = WithWorldName(File.ReadAllText(backupPath), newWorldName);
            if (contents == null)
                return BackupResult.Fail($"The backup from {DescribeTime(backupId)} can't be branched: its world name could not be updated.");

            Directory.CreateDirectory(WorldsRoot);
            WriteAllTextSafely(GetSavePath(newWorldName), contents, overwrite: false);

            // A leftover folder from a deleted world of the same name must not
            // show up as this world's history. Move it aside rather than delete
            // it, in case it still holds real backups.
            string newFolder = GetBackupFolder(newWorldName);
            if (Directory.Exists(newFolder)) MoveAside(newFolder);
            Directory.CreateDirectory(newFolder);

            var record = new BranchRecord
            {
                sourceWorld = worldName.Trim(),
                sourceBackupId = backupId,
                branchedUtc = TruncateToMilliseconds(UtcNow()).ToString(TimestampFormat, CultureInfo.InvariantCulture)
            };
            File.WriteAllText(Path.Combine(newFolder, BranchInfoFileName), JsonUtility.ToJson(record, true));
        }
        catch (Exception exception)
        {
            return BackupResult.Fail($"Could not create '{newWorldName}': {exception.Message}");
        }

        return BackupResult.Ok(Describe(worldName, backupPath, readContents: true));
    }

    // Where a branched world came from, or null for a world that wasn't branched.
    public static BranchInfo GetBranchInfo(string worldName)
    {
        if (string.IsNullOrWhiteSpace(worldName)) return null;
        string path = Path.Combine(GetBackupFolder(worldName), BranchInfoFileName);
        if (!File.Exists(path)) return null;

        try
        {
            BranchRecord record = JsonUtility.FromJson<BranchRecord>(File.ReadAllText(path));
            if (record == null || string.IsNullOrWhiteSpace(record.sourceWorld)) return null;
            TryParseId(record.sourceBackupId, out DateTime backupUtc, out _);
            DateTime.TryParseExact(record.branchedUtc, TimestampFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime branchedUtc);
            return new BranchInfo
            {
                SourceWorld = record.sourceWorld,
                SourceBackupId = record.sourceBackupId,
                SourceBackupUtc = backupUtc,
                BranchedUtc = branchedUtc
            };
        }
        catch (Exception)
        {
            return null;
        }
    }

    // Null when newWorldName can be used for a new world, otherwise why not.
    // Same rules as WorldSaveSystem's world names in PR #151.
    public static string CheckNewWorldName(string newWorldName)
    {
        if (string.IsNullOrWhiteSpace(newWorldName)) return "Enter a name for the new world.";
        string name = newWorldName.Trim();
        if (name.Length > MaxWorldNameLength) return $"World names can be at most {MaxWorldNameLength} characters.";
        foreach (char character in name)
        {
            if (char.IsControl(character) || Array.IndexOf(Path.GetInvalidFileNameChars(), character) >= 0)
                return "World names cannot contain control characters or file-name symbols.";
        }

        foreach (string reserved in ReservedWorldNames)
        {
            if (string.Equals(name, reserved, StringComparison.OrdinalIgnoreCase)) return $"'{name}' is reserved. Choose another name.";
        }

        if (File.Exists(GetSavePath(name)) || SavedWorldNameExists(name)) return "World Name Already Exists";
        return null;
    }

    // ---- Rename --------------------------------------------------------------

    // Moves a world's backups (and branch history) to follow it after a rename.
    // Call once the save itself has been renamed (WorldSaveSystem.TryRenameWorld
    // in PR #151). Backups keep their bytes; Restore fixes the name when used.
    public static BackupResult MoveAll(string oldWorldName, string newWorldName)
    {
        if (string.IsNullOrWhiteSpace(oldWorldName) || string.IsNullOrWhiteSpace(newWorldName))
            return BackupResult.Fail("No world name was given.");

        string from = GetBackupFolder(oldWorldName);
        string to = GetBackupFolder(newWorldName);
        if (string.Equals(from, to, StringComparison.Ordinal) || !Directory.Exists(from)) return BackupResult.Ok();

        try
        {
            if (!Directory.Exists(to))
            {
                Directory.Move(from, to);
                return BackupResult.Ok();
            }

            var leftBehind = new List<string>();
            foreach (string path in Directory.GetFiles(from))
            {
                string target = Path.Combine(to, Path.GetFileName(path));
                if (!File.Exists(target)) File.Move(path, target);
                else if (FilesEqual(path, target)) File.Delete(path); // the same file is already there
                else leftBehind.Add(Path.GetFileName(path));
            }

            if (leftBehind.Count > 0)
            {
                string message = $"{leftBehind.Count} backup file(s) of '{oldWorldName}' were not moved, because " +
                    $"'{newWorldName}' already has different files with the same names ({string.Join(", ", leftBehind)}). " +
                    $"They are still in '{from}'.";
                Debug.LogWarning(message);
                return BackupResult.Fail(message);
            }

            if (Directory.GetFileSystemEntries(from).Length == 0) Directory.Delete(from);
            return BackupResult.Ok();
        }
        catch (Exception exception)
        {
            return BackupResult.Fail($"Could not move the backups of '{oldWorldName}': {exception.Message}");
        }
    }

    // ---- Helpers -------------------------------------------------------------

    // How a kind is shown in menus.
    public static string DescribeKind(BackupKind kind)
    {
        switch (kind)
        {
            case BackupKind.Open: return "Opened";
            case BackupKind.Restore: return "Before restore";
            case BackupKind.Auto: return "Autosave";
            default: return "Manual";
        }
    }

    // The save text with its top-level worldName replaced and everything else
    // kept exactly, including fields this version doesn't know about. Null if
    // the field can't be found.
    public static string WithWorldName(string saveJson, string newWorldName)
    {
        if (saveJson == null || newWorldName == null) return null;
        Match match = WorldNameField.Match(saveJson);
        if (!match.Success) return null;

        // Keep the file's own spacing; only the value changes.
        string replacement = match.Groups[1].Value + EscapeJson(newWorldName) + "\"";
        string result = saveJson.Substring(0, match.Index) + replacement + saveJson.Substring(match.Index + match.Length);

        SaveHeader header;
        try
        {
            header = JsonUtility.FromJson<SaveHeader>(result);
        }
        catch (Exception)
        {
            return null;
        }

        return header != null && header.worldName == newWorldName ? result : null;
    }

    private static string EscapeJson(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length + 8);
        foreach (char character in value)
        {
            if (character == '"') builder.Append("\\\"");
            else if (character == '\\') builder.Append("\\\\");
            else if (character < ' ') builder.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
            else builder.Append(character);
        }

        return builder.ToString();
    }

    // Writes through a temporary file so a failure never leaves a half-written save.
    private static void WriteAllTextSafely(string path, string contents, bool overwrite)
    {
        if (!overwrite && File.Exists(path)) throw new IOException($"'{Path.GetFileName(path)}' already exists.");
        string temporaryPath = TemporaryPathFor(path);
        try
        {
            File.WriteAllText(temporaryPath, contents);
            MoveIntoPlace(temporaryPath, path);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    // Copies a file over another the same safe way: copy next to the target first,
    // then swap it in.
    private static void CopySafely(string sourcePath, string path)
    {
        string temporaryPath = TemporaryPathFor(path);
        try
        {
            File.Copy(sourcePath, temporaryPath, false);
            MoveIntoPlace(temporaryPath, path);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    private static string TemporaryPathFor(string path) => path + "." + Guid.NewGuid().ToString("N") + ".tmp";

    // File.Replace swaps the finished file in as one step (atomic on NTFS and
    // APFS), so a crash leaves either the old save or the new one, never half of one.
    private static void MoveIntoPlace(string temporaryPath, string path)
    {
        if (File.Exists(path)) File.Replace(temporaryPath, path, null);
        else File.Move(temporaryPath, path);
    }

    // Renames a folder out of the way instead of deleting it, and logs where it went.
    // The new name is longer than any world name can be, so it never clashes with one.
    private static string MoveAside(string folder)
    {
        string aside = folder + ".leftover-" + UtcNow().ToString(TimestampFormat, CultureInfo.InvariantCulture);
        string candidate = aside;
        for (int number = 2; Directory.Exists(candidate); number++) candidate = aside + "-" + number;
        Directory.Move(folder, candidate);
        Debug.LogWarning($"Moved the leftover backups folder '{folder}' to '{candidate}' so it isn't shown as a new world's history.");
        return candidate;
    }

    private static bool SavedWorldNameExists(string name)
    {
        if (!Directory.Exists(WorldsRoot)) return false;
        foreach (string path in Directory.GetFiles(WorldsRoot, "*.json"))
        {
            try
            {
                SaveHeader header = JsonUtility.FromJson<SaveHeader>(File.ReadAllText(path));
                if (header != null && string.Equals(header.worldName?.Trim(), name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch (Exception)
            {
                // An unreadable file isn't a world; it can't clash with a name.
            }
        }

        return false;
    }

    // Same rule as WorldSaveSystem, so a world's save and its backup folder
    // always get the same name.
    public static string SanitizeFileName(string value)
    {
        string result = string.IsNullOrWhiteSpace(value) ? "World" : value.Trim();
        foreach (char invalidCharacter in Path.GetInvalidFileNameChars())
        {
            result = result.Replace(invalidCharacter.ToString(), "_");
        }

        return result;
    }

    public static bool TryParseId(string id, out DateTime createdUtc, out BackupKind kind)
    {
        createdUtc = default;
        kind = BackupKind.Manual;
        if (string.IsNullOrEmpty(id)) return false;

        Match match = IdPattern.Match(id);
        if (!match.Success) return false;
        if (!DateTime.TryParseExact(match.Groups[1].Value, TimestampFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out createdUtc))
            return false;

        switch (match.Groups[2].Value)
        {
            case "open": kind = BackupKind.Open; break;
            case "restore": kind = BackupKind.Restore; break;
            case "auto": kind = BackupKind.Auto; break;
            default: kind = BackupKind.Manual; break;
        }
        return true;
    }

    private static string MakeId(DateTime createdUtc, BackupKind kind) =>
        createdUtc.ToString(TimestampFormat, CultureInfo.InvariantCulture) + "_" + kind.ToString().ToLowerInvariant();

    private static DateTime TruncateToMilliseconds(DateTime time) =>
        new DateTime(time.Ticks - time.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc);

    private static string DescribeTime(string backupId) =>
        TryParseId(backupId, out DateTime createdUtc, out _)
            ? createdUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
            : backupId;

    private static BackupInfo Describe(string worldName, string backupPath, bool readContents)
    {
        string id = Path.GetFileNameWithoutExtension(backupPath);
        TryParseId(id, out DateTime createdUtc, out BackupKind kind);

        var info = new BackupInfo
        {
            WorldName = worldName,
            Id = id,
            Kind = kind,
            CreatedUtc = createdUtc,
            FilePath = backupPath,
            SizeBytes = new FileInfo(backupPath).Length,
            IsValid = true
        };

        if (readContents)
        {
            info.Error = CheckSaveFile(backupPath, out int blockCount, out int version, out _);
            info.IsValid = info.Error == null;
            info.BlockCount = blockCount;
            info.SaveVersion = version;
        }

        return info;
    }

    // Header of a world save: just enough to check it will load. Mirrors the
    // fields WorldSaveSystem writes.
    // Fields are filled in by JsonUtility, which the compiler can't see.
#pragma warning disable 0649
    [Serializable]
    private class SaveHeader
    {
        public int version;
        public string worldName;
        public List<WorldSaveSystem.SavedBlock> blocks;
    }

    [Serializable]
    private class BranchRecord
    {
        public string sourceWorld;
        public string sourceBackupId;
        public string branchedUtc;
    }
#pragma warning restore 0649

    // Null when the file is a save this version of the game can load, otherwise
    // a short reason. Uses the same checks WorldSaveSystem applies on load.
    private static string CheckSaveFile(string path, out int blockCount, out int version, out string worldName)
    {
        blockCount = 0;
        version = 0;
        worldName = null;

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception exception)
        {
            return $"the file could not be read ({exception.Message}).";
        }

        if (string.IsNullOrWhiteSpace(json)) return "the file is empty.";

        SaveHeader header;
        try
        {
            header = JsonUtility.FromJson<SaveHeader>(json);
        }
        catch (Exception)
        {
            return "the file is damaged and is not a readable world save.";
        }

        if (header == null || string.IsNullOrWhiteSpace(header.worldName) || header.blocks == null)
            return "the file is not a world save.";

        version = header.version;
        blockCount = header.blocks.Count;
        worldName = header.worldName;

        if (header.version > WorldSaveSystem.CurrentSaveVersion)
            return $"it was made by a newer version of the game (save format {header.version}).";
        if (header.version < 0) return "the file is damaged and is not a readable world save.";

        return null;
    }

    private static bool MatchesExistingBackup(string worldName, string savePath)
    {
        string folder = GetBackupFolder(worldName);
        if (!Directory.Exists(folder)) return false;

        long saveLength = new FileInfo(savePath).Length;
        byte[] saveBytes = null;
        foreach (string path in Directory.GetFiles(folder, "*.json"))
        {
            if (!TryParseId(Path.GetFileNameWithoutExtension(path), out _, out _)) continue;
            if (new FileInfo(path).Length != saveLength) continue;

            if (saveBytes == null) saveBytes = File.ReadAllBytes(savePath);
            if (BytesEqual(saveBytes, File.ReadAllBytes(path))) return true;
        }

        return false;
    }

    private static bool FilesEqual(string pathA, string pathB)
    {
        if (new FileInfo(pathA).Length != new FileInfo(pathB).Length) return false;
        return BytesEqual(File.ReadAllBytes(pathA), File.ReadAllBytes(pathB));
    }

    private static bool BytesEqual(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int index = 0; index < a.Length; index++)
        {
            if (a[index] != b[index]) return false;
        }

        return true;
    }

    private static void PruneOpenBackups(string worldName)
    {
        int openSeen = 0;
        foreach (BackupInfo backup in List(worldName, readContents: false))
        {
            if (backup.Kind != BackupKind.Open) continue;
            if (++openSeen <= MaxOpenBackups) continue;

            try
            {
                File.Delete(backup.FilePath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not remove old backup '{backup.Id}' of '{worldName}': {exception.Message}");
            }
        }
    }

    private static void PruneAutoBackups(string worldName)
    {
        DateTime cutoff = UtcNow().AddMinutes(-AutoBackupMaxAgeMinutes);
        int autoSeen = 0;
        foreach (BackupInfo backup in List(worldName, readContents: false))
        {
            if (backup.Kind != BackupKind.Auto) continue;
            if (++autoSeen <= AutoBackupsAlwaysKept) continue;
            if (backup.CreatedUtc >= cutoff) continue;

            try
            {
                File.Delete(backup.FilePath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not remove old autosave backup '{backup.Id}' of '{worldName}': {exception.Message}");
            }
        }
    }

    private static bool IsWorldOpen(string worldName)
    {
        WorldSaveSystem open = WorldSaveSystem.Instance;
        return open != null
            && string.Equals(SanitizeFileName(open.WorldName), SanitizeFileName(worldName), StringComparison.Ordinal);
    }
}
