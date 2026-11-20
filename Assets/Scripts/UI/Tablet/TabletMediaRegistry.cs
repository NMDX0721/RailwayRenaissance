using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RailwayRenaissance.UI.Tablet
{
    /// <summary>
    /// The tablet's list of media files that live somewhere on the player's disk (exported videos, for now).
    /// Only the PATH is kept, never a copy: the file stays where the player saved it, and the gallery lists it from here.
    /// An entry whose file is gone is dropped the next time the list is read.
    /// </summary>
    public static class TabletMediaRegistry
    {
        const string Key = "TabletMediaRegistry";

        [Serializable] public sealed class Entry { public string path, kind, title, source; public long createdTicks, bytes; }
        [Serializable] sealed class Store { public List<Entry> items = new List<Entry>(); }

        public static event Action Changed;

        /// <summary>Newest first; entries whose file no longer exists are removed.</summary>
        public static List<Entry> All(string kind = null)
        {
            var store = Load(); int before = store.items.Count;
            store.items.RemoveAll(e => e == null || string.IsNullOrEmpty(e.path) || !File.Exists(e.path));
            if (store.items.Count != before) Save(store);
            var list = new List<Entry>();
            foreach (var e in store.items) if (kind == null || e.kind == kind) list.Add(e);
            list.Sort((a, b) => b.createdTicks.CompareTo(a.createdTicks));
            return list;
        }

        /// <summary>Registers (or refreshes) a file by path. kind: "video".</summary>
        public static void Add(string path, string kind, string title, string source)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            var store = Load();
            store.items.RemoveAll(e => e != null && string.Equals(e.path, path, StringComparison.OrdinalIgnoreCase));
            store.items.Add(new Entry { path = path, kind = kind, title = title, source = source, createdTicks = DateTime.Now.Ticks, bytes = new FileInfo(path).Length });
            Save(store); Changed?.Invoke();
        }

        /// <summary>Takes the file out of the list. The file itself is never touched.</summary>
        public static void Remove(string path)
        {
            var store = Load();
            if (store.items.RemoveAll(e => e != null && string.Equals(e.path, path, StringComparison.OrdinalIgnoreCase)) > 0) { Save(store); Changed?.Invoke(); }
        }

        static Store Load()
        {
            try { var s = JsonUtility.FromJson<Store>(PlayerPrefs.GetString(Key, "")); if (s?.items != null) return s; } catch (Exception) { }
            return new Store();
        }

        static void Save(Store store) { PlayerPrefs.SetString(Key, JsonUtility.ToJson(store)); PlayerPrefs.Save(); }
    }
}
