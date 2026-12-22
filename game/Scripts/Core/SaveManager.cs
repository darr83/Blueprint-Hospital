using System;
using System.Collections.Generic;
using System.Linq;
using BlueprintHospital.Simulation.Core;
using Godot;

namespace BlueprintHospital.Core;

/// <summary>
/// Reads and writes save files in user://saves. A save is written to a temporary file first and only then
/// swapped in, so a crash or power cut part-way through never leaves a half-written save; the save it
/// replaces is kept beside it as a backup (".bak") and is read instead if the save itself is damaged.
/// </summary>
public static class SaveManager
{
    public const string SaveDirectory = "user://saves";
    private const string Extension = ".bhsave";
    private const string BackupSuffix = ".bak";
    private const string TempSuffix = ".tmp";

    /// <summary>Slot names of the rolling autosaves, newest written in turn.</summary>
    public static readonly string[] AutosaveSlots = { "autosave_1", "autosave_2", "autosave_3" };

    /// <summary>The F5 quick save slot.</summary>
    public const string QuickSaveSlot = "quicksave";

    public static string PathFor(string slotName) => $"{SaveDirectory}/{slotName}{Extension}";

    public static bool IsAutosave(string slotName) => Array.IndexOf(AutosaveSlots, slotName) >= 0;

    public static bool Exists(string slotName) => FileAccess.FileExists(PathFor(slotName));

    public static void Write(string slotName, SaveGame save)
    {
        DirAccess.MakeDirRecursiveAbsolute(SaveDirectory);
        var path = PathFor(slotName);
        var temp = path + TempSuffix;
        var text = SaveSerializer.Serialize(save);
        using (var file = FileAccess.Open(temp, FileAccess.ModeFlags.Write)
            ?? throw new InvalidOperationException($"Could not write {temp}: {FileAccess.GetOpenError()}"))
        {
            file.StoreString(text);
            file.Flush();
        }

        // Check what reached the disk before it replaces anything (a full disk writes a short file).
        if (FileAccess.GetFileAsString(temp).Length != text.Length)
        {
            DirAccess.RemoveAbsolute(temp);
            throw new InvalidOperationException("The save could not be written completely. Is the disk full?");
        }

        if (FileAccess.FileExists(path))
        {
            var backup = path + BackupSuffix;
            if (FileAccess.FileExists(backup))
            {
                DirAccess.RemoveAbsolute(backup);
            }

            DirAccess.RenameAbsolute(path, backup);
        }

        var error = DirAccess.RenameAbsolute(temp, path);
        if (error != Error.Ok)
        {
            throw new InvalidOperationException($"Could not finish writing {path}: {error}");
        }
    }

    /// <summary>Reads a save; if it is missing or damaged, the backup of the save before it is read instead.</summary>
    public static SaveGame Read(string slotName)
    {
        var path = PathFor(slotName);
        try
        {
            return ReadFile(path);
        }
        catch (Exception ex) when (FileAccess.FileExists(path + BackupSuffix))
        {
            GD.PushWarning($"Save '{slotName}' could not be read ({ex.Message}); using its backup.");
            return ReadFile(path + BackupSuffix);
        }
    }

    private static SaveGame ReadFile(string path)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read)
            ?? throw new InvalidOperationException($"Could not open {path}: {FileAccess.GetOpenError()}");
        return SaveSerializer.Deserialize(file.GetAsText());
    }

    /// <summary>Deletes a save and its backup.</summary>
    public static bool Delete(string slotName)
    {
        var path = PathFor(slotName);
        if (FileAccess.FileExists(path + BackupSuffix))
        {
            DirAccess.RemoveAbsolute(path + BackupSuffix);
        }

        return DirAccess.RemoveAbsolute(path) == Error.Ok;
    }

    /// <summary>The autosave slot to write next: an empty one, or else the oldest.</summary>
    public static string NextAutosaveSlot()
    {
        var oldest = AutosaveSlots[0];
        var oldestTime = ulong.MaxValue;
        foreach (var slot in AutosaveSlots)
        {
            if (!Exists(slot))
            {
                return slot;
            }

            var time = FileAccess.GetModifiedTime(PathFor(slot));
            if (time < oldestTime)
            {
                oldestTime = time;
                oldest = slot;
            }
        }

        return oldest;
    }

    /// <summary>The most recently written save of any kind, or null when there are none.</summary>
    public static string? NewestSlot() => ListSlots().FirstOrDefault()?.SlotName;

    /// <summary>All readable saves, newest first. Damaged files are skipped.</summary>
    public static IReadOnlyList<SaveSlotInfo> ListSlots()
    {
        var slots = new List<SaveSlotInfo>();
        using var dir = DirAccess.Open(SaveDirectory);
        if (dir is null)
        {
            return slots;
        }

        foreach (var name in dir.GetFiles().Where(f => f.EndsWith(Extension, StringComparison.Ordinal)))
        {
            var slot = name[..^Extension.Length];
            try
            {
                var save = Read(slot);
                slots.Add(new SaveSlotInfo(slot, save.HospitalName, save.Clock.Now, save.SavedAtUtc));
            }
            catch (Exception ex)
            {
                GD.PushWarning($"Skipping unreadable save '{name}': {ex.Message}");
            }
        }

        return slots.OrderByDescending(s => s.SavedAtUtc).ToList();
    }
}
