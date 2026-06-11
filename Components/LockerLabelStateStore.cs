using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml.Serialization;

namespace LockerLabel.Components;

[Serializable]
public sealed class LockerLabelStateEntry
{
    public string Id;
    public string Label;
    public int BorderMode;
    public int BorderPatternMode;
    public int TextStyleMode;
    public int BackgroundMode = -1;
    public int TextColorMode;
}

[Serializable]
public sealed class LockerLabelStateData
{
    public List<LockerLabelStateEntry> Entries = new();
}

internal static class LockerLabelStateStore
{
    private const string FileName = "lockerlabel_store.xml";

    private static readonly Dictionary<string, LockerLabelStateEntry> map = new(StringComparer.Ordinal);
    private static readonly XmlSerializer serializer = new(typeof(LockerLabelStateData));
    private static string loadedSlot = string.Empty;
    private static bool hasPendingChanges;

    internal static void EnsureLoaded()
    {
        string slot = GetCurrentSlot();
        if (string.Equals(slot, loadedSlot, StringComparison.Ordinal))
        {
            return;
        }

        loadedSlot = slot;
        map.Clear();
        hasPendingChanges = false;

        UserStorage userStorage = GetUserStorage();
        if (userStorage == null)
        {
            return;
        }

        UserStorageUtils.LoadOperation loadOperation = userStorage.LoadFilesAsync(slot, new List<string> { FileName });
        while (!loadOperation.done)
        {
        }

        if (!loadOperation.GetSuccessful() || loadOperation.files == null || !loadOperation.files.TryGetValue(FileName, out byte[] bytes) || bytes == null || bytes.Length == 0)
        {
            return;
        }

        try
        {
            string xml = Encoding.UTF8.GetString(bytes);
            using StringReader reader = new(xml);
            LockerLabelStateData data = serializer.Deserialize(reader) as LockerLabelStateData;
            if (data?.Entries == null)
            {
                return;
            }

            for (int i = 0; i < data.Entries.Count; i++)
            {
                LockerLabelStateEntry entry = data.Entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id))
                {
                    continue;
                }

                map[entry.Id] = entry;
            }
        }
        catch (Exception ex)
        {
            Plugin.Log?.LogWarning($"[LockerLabel] Read store failed: {ex.Message}");
        }
    }

    internal static bool TryGet(string id, out LockerLabelStateEntry entry)
    {
        EnsureLoaded();
        return map.TryGetValue(id, out entry);
    }

    internal static void Upsert(string id, LockerLabelStateEntry entry)
    {
        if (string.IsNullOrWhiteSpace(id) || entry == null)
        {
            return;
        }

        EnsureLoaded();
        map[id] = entry;
        hasPendingChanges = true;
    }

    internal static void Remove(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        EnsureLoaded();
        if (map.Remove(id))
        {
            hasPendingChanges = true;
        }
    }

    internal static void CommitPendingToSlot()
    {
        if (!hasPendingChanges)
        {
            EnsureLoaded();
            return;
        }

        UserStorage userStorage = GetUserStorage();
        if (userStorage == null)
        {
            return;
        }

        LockerLabelStateData data = new();
        foreach (KeyValuePair<string, LockerLabelStateEntry> pair in map)
        {
            data.Entries.Add(pair.Value);
        }

        string xml;
        using (StringWriter writer = new())
        {
            serializer.Serialize(writer, data);
            xml = writer.ToString();
        }

        byte[] bytes = Encoding.UTF8.GetBytes(xml);
        string slot = GetCurrentSlot();
        UserStorageUtils.SaveOperation saveOperation = userStorage.SaveFilesAsync(slot, new Dictionary<string, byte[]> { { FileName, bytes } });
        while (!saveOperation.done)
        {
        }

        if (!saveOperation.GetSuccessful())
        {
            Plugin.Log?.LogWarning($"[LockerLabel] Write store failed for slot '{slot}': {saveOperation.errorMessage}");
            return;
        }

        hasPendingChanges = false;
        loadedSlot = slot;
    }

    internal static void ResetForReload()
    {
        loadedSlot = string.Empty;
        map.Clear();
        hasPendingChanges = false;
    }

    private static string GetCurrentSlot()
    {
        string slot = SaveLoadManager.main != null ? SaveLoadManager.main.GetCurrentSlot() : null;
        return string.IsNullOrWhiteSpace(slot) ? "default" : slot;
    }

    private static UserStorage GetUserStorage()
    {
        return PlatformUtils.main != null ? PlatformUtils.main.GetUserStorage() : null;
    }
}
