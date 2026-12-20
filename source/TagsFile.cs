// The tag file: ".mod-tags.json" in each mods folder, in the layout another launcher keeps too, so both read and
// write the same file. Its "mods" are keyed by mod id (by the jar's name for a jar without an id of its own, or
// one that shares its id with another jar here), and tag names are free ("Integrated into Minecities").
//
// The rest of the app works with jar names and plain tag names (lowercase, -, _), so the file is translated as it
// is read (LoadTagsDoc) and back as it is written (SaveTagsDoc):
//  - each jar here finds its entry by its name, or by any mod id it declares;
//  - an entry keeps the key it was read by; a new one goes under the jar's mod id;
//  - entries for mods that aren't in the folder are kept as they are;
//  - a tag name that isn't plain is shown by a plain spelling of it ("integrated-into-minecities") and written
//    back with its own.
// An older mod-tags.json (keyed by jar names) is read until the first change, which writes .mod-tags.json keyed
// by mod id and keeps the old file as .mod-tags.json.original, the way that launcher takes a folder over.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MinecraftModManager
{
    static partial class Program
    {
        const string TagsFileName = ".mod-tags.json";
        const string OldTagsFileName = "mod-tags.json";
        const string OldDefaultDescription = "Tags for the mods in this folder. Keys under \"mods\" are exact jar filenames. A mod with both tags must be installed on both sides.";

        static FileSystemWatcher tagsWatcher;
        static string tagsWatchDir;
        static string tagsTextStamp, tagsTextCache; // the page's copy, by the file's and the folder's times
        static string ownTagsStamp;                 // the file as this app last wrote it (its own saves don't refresh the page)

        // The folder's tag file: .mod-tags.json, or an older mod-tags.json until the first change.
        static string TagsFileOf(string dir)
        {
            string now = Path.Combine(dir, TagsFileName);
            if (File.Exists(now)) return now;
            string old = Path.Combine(dir, OldTagsFileName);
            return File.Exists(old) ? old : now;
        }

        static string TagsPath() { return TagsFileOf(modsDir); }

        static string FileStamp(string path)
        {
            var info = new FileInfo(path);
            return info.Exists ? path.ToLowerInvariant() + "|" + info.LastWriteTimeUtc.Ticks + "|" + info.Length : null;
        }

        // Lowercase letters, numbers, - and _, as tag names in the app are.
        static string ValidTagName(string name)
        {
            string n = Regex.Replace((name ?? "").Trim().ToLowerInvariant(), "[^a-z0-9_-]+", "-").Trim('-');
            if (n.Length > 32) n = n.Substring(0, 32).TrimEnd('-');
            return TagName.IsMatch(n) ? n : null;
        }

        static string TagHash(string name)
        {
            uint h = 2166136261;
            foreach (char c in name) { h ^= c; h *= 16777619; }
            return h.ToString("x8").Substring(0, 6);
        }

        // ---- reading ----

        // Called by LoadTagsDoc with the file as it is: jar keys and plain tag names from here on.
        static void TagsFromDisk(TagsDoc doc, string dir, bool oldFile)
        {
            doc.Legacy = oldFile;

            // Tag names: plain ones stay; others get a plain spelling no other tag here has.
            var names = new List<string>();
            foreach (KeyValuePair<string, string> t in doc.Tags) if (!names.Contains(t.Key)) names.Add(t.Key);
            foreach (List<string> list in doc.Mods.Values) foreach (string t in list) if (!names.Contains(t)) names.Add(t);
            var taken = new HashSet<string>(names.Where(n => TagName.IsMatch(n)));
            var shown = new Dictionary<string, string>();
            foreach (string n in names)
            {
                if (TagName.IsMatch(n)) { shown[n] = n; continue; }
                string b = ValidTagName(n) ?? "tag-" + TagHash(n), s = b;
                for (int i = 2; taken.Contains(s); i++)
                {
                    string suffix = "-" + i;
                    s = (b.Length + suffix.Length > 32 ? b.Substring(0, 32 - suffix.Length).TrimEnd('-') : b) + suffix;
                }
                taken.Add(s);
                shown[n] = s;
                doc.Alias[s] = n;
            }
            for (int i = 0; i < doc.Tags.Count; i++) doc.Tags[i] = new KeyValuePair<string, string>(shown[doc.Tags[i].Key], doc.Tags[i].Value);
            var raw = doc.Mods.ToList();
            doc.Mods.Clear();

            // Entries by key, also by the jar name without .disabled.
            var byKey = new Dictionary<string, KeyValuePair<string, List<string>>>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, List<string>> e in raw)
            {
                var entry = new KeyValuePair<string, List<string>>(e.Key, e.Value.Select(t => shown[t]).Distinct().ToList());
                if (!byKey.ContainsKey(e.Key)) byKey[e.Key] = entry;
                string jar = JarKeyOrNull(e.Key);
                if (jar != null && !byKey.ContainsKey(jar)) byKey[jar] = entry;
            }
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(dir))
                foreach (FileInfo file in new DirectoryInfo(dir).GetFiles().Where(f => JarName.IsMatch(f.Name)))
                {
                    string jar = JarKeyOrNull(file.Name);
                    if (jar == null || doc.Mods.ContainsKey(jar)) continue; // a jar and a .disabled copy of it share a key
                    KeyValuePair<string, List<string>> entry;
                    if (!byKey.TryGetValue(jar, out entry))
                    {
                        string id = ModIdsOf(file).FirstOrDefault(x => byKey.ContainsKey(x));
                        if (id == null) continue;
                        entry = byKey[id];
                    }
                    doc.Mods[jar] = new List<string>(entry.Value); // two jars may share one entry
                    doc.DiskKey[jar] = entry.Key;
                    used.Add(entry.Key);
                }
            // The rest: a jar name is a mod that isn't here (listed, so it can be forgotten); a mod id is kept as it is.
            foreach (KeyValuePair<string, List<string>> e in raw)
            {
                if (used.Contains(e.Key)) continue;
                string jar = JarKeyOrNull(e.Key);
                List<string> tags = byKey[e.Key].Value;
                if (jar != null && !doc.Mods.ContainsKey(jar)) { doc.Mods[jar] = tags; doc.DiskKey[jar] = e.Key; }
                else doc.Unmatched.Add(new KeyValuePair<string, List<string>>(e.Key, tags));
            }
        }

        static string JarKeyOrNull(string name)
        {
            if (name == null || !JarName.IsMatch(name)) return null;
            try { return NormalizeKey(name); } catch (UserError) { return null; }
        }

        // The jar's mod ids, its main one first.
        static List<string> ModIdsOf(FileInfo jar)
        {
            var ids = new List<string>();
            JarMeta meta;
            try { meta = GetJarMeta(jar); } catch { return ids; }
            ModInfo main = MainMod(meta);
            if (main != null && main.Id != null) ids.Add(main.Id);
            foreach (ModInfo m in meta.Mods) if (m.Id != null && !ids.Contains(m.Id)) ids.Add(m.Id);
            return ids;
        }

        // ---- writing ----

        // The file's own form of the doc: keys by mod id, tag names as they were.
        static TagsDoc TagsToDisk(TagsDoc doc, string dir)
        {
            Func<string, string> real = t => { string o; return doc.Alias.TryGetValue(t, out o) ? o : t; };
            var disk = new TagsDoc { Description = doc.Description == OldDefaultDescription ? DefaultDescription : doc.Description };
            foreach (KeyValuePair<string, string> t in doc.Tags) disk.Tags.Add(new KeyValuePair<string, string>(real(t.Key), t.Value));
            disk.Extra.AddRange(doc.Extra);

            // Each jar's mod id, and how many jars here have it.
            var idOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var idCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(dir))
                foreach (FileInfo file in new DirectoryInfo(dir).GetFiles().Where(f => JarName.IsMatch(f.Name)))
                {
                    string jar = JarKeyOrNull(file.Name);
                    if (jar == null || idOf.ContainsKey(jar)) continue;
                    string id = ModIdsOf(file).FirstOrDefault();
                    if (id == null) continue;
                    idOf[jar] = id;
                    int n;
                    idCount.TryGetValue(id, out n);
                    idCount[id] = n + 1;
                }
            var kept = new HashSet<string>(doc.Unmatched.Select(u => u.Key), StringComparer.OrdinalIgnoreCase);
            var written = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            // Entries that were read keep their keys (they go first); new ones go under the mod id.
            foreach (KeyValuePair<string, List<string>> e in doc.Mods.OrderBy(m => !doc.Legacy && doc.DiskKey.ContainsKey(m.Key) ? 0 : 1))
            {
                List<string> tags = e.Value.Select(real).ToList();
                string key = null, id;
                if (!doc.Legacy) doc.DiskKey.TryGetValue(e.Key, out key);
                if (key == null)
                    key = idOf.TryGetValue(e.Key, out id) && idCount[id] == 1 && !kept.Contains(id) && !written.ContainsKey(id) ? id : e.Key;
                List<string> before;
                if (written.TryGetValue(key, out before))
                {
                    if (before.SequenceEqual(tags)) continue; // two jars that share an entry, still alike
                    key = e.Key; // now they differ: this one goes under its own name
                    if (written.ContainsKey(key)) continue;
                }
                written[key] = tags;
            }
            foreach (KeyValuePair<string, List<string>> u in doc.Unmatched)
                if (!written.ContainsKey(u.Key)) written[u.Key] = u.Value.Select(real).ToList();
            foreach (KeyValuePair<string, List<string>> w in written) disk.Mods[w.Key] = w.Value;
            return disk;
        }

        // Writes the folder's .mod-tags.json (the previous one kept as .mod-tags.json.bak). The first write in a folder
        // that had only mod-tags.json keeps that as .mod-tags.json.original.
        static void SaveTagsDoc(string path, TagsDoc doc)
        {
            string dir = Path.GetDirectoryName(path);
            string target = Path.Combine(dir, TagsFileName), old = Path.Combine(dir, OldTagsFileName);
            bool hadOld = File.Exists(old) && !File.Exists(target);
            string text = TagsDocText(TagsToDisk(doc, dir));
            string temp = target + ".tmp";
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (!File.Exists(target)) File.Move(temp, target);
            else
            {
                try { File.Replace(temp, target, target + ".bak"); }
                catch (IOException)
                {
                    // Some setups (antivirus, synced folders) refuse File.Replace; fall back to copy-then-overwrite.
                    File.Copy(target, target + ".bak", true);
                    File.Copy(temp, target, true);
                    File.Delete(temp);
                }
            }
            lock (FileLock) ownTagsStamp = FileStamp(target);
            if (!hadOld) return;
            try
            {
                string keep = Path.Combine(dir, TagsFileName + ".original");
                if (File.Exists(keep) || File.Exists(keep + ".bak")) keep += "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Move(old, keep);
                if (File.Exists(old + ".bak")) File.Move(old + ".bak", keep + ".bak");
                Log("Tags      now kept in " + TagsFileName + " in " + dir + " (the old " + OldTagsFileName + " is " + Path.GetFileName(keep) + ")");
            }
            catch (Exception ex) { Log("Tags      couldn't set aside the old " + OldTagsFileName + " in " + dir + ": " + ex.Message); }
        }

        // ---- the page's copy ----

        // The folder's tags as the page reads them (jar keys, plain tag names), or the file's own text when it can't
        // be read (the page says what's wrong with it), or null when there's no file.
        static string TagsTextFor(string dir)
        {
            WatchTagsFile(dir);
            string path = TagsFileOf(dir);
            string stamp = FileStamp(path);
            if (stamp == null) return null;
            stamp += "|" + Directory.GetLastWriteTimeUtc(dir).Ticks; // jars added or removed change which entry is whose
            lock (FileLock) if (stamp == tagsTextStamp) return tagsTextCache;
            string text;
            try
            {
                TagsDoc doc;
                lock (FileLock) doc = LoadTagsDoc(path);
                text = TagsDocText(doc);
            }
            catch (UserError)
            {
                try { return File.ReadAllText(path, Encoding.UTF8); } catch { return null; }
            }
            catch (IOException) { lock (FileLock) return tagsTextCache; } // mid-write by the other launcher: the last good copy
            lock (FileLock) { tagsTextStamp = stamp; tagsTextCache = text; }
            return text;
        }

        // One watcher, on whichever folder is being managed: the other launcher's saves refresh the page.
        static void WatchTagsFile(string dir)
        {
            lock (FileLock)
            {
                if (string.Equals(tagsWatchDir, dir, StringComparison.OrdinalIgnoreCase)) return;
                tagsWatchDir = dir;
                if (tagsWatcher != null) { tagsWatcher.Dispose(); tagsWatcher = null; }
                try
                {
                    var w = new FileSystemWatcher(dir, TagsFileName) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size };
                    FileSystemEventHandler changed = delegate
                    {
                        string now = FileStamp(Path.Combine(dir, TagsFileName));
                        lock (FileLock) if (now != null && now == ownTagsStamp) return;
                        NotifyPage("refresh");
                    };
                    w.Changed += changed;
                    w.Created += changed;
                    w.Renamed += delegate { NotifyPage("refresh"); };
                    w.EnableRaisingEvents = true;
                    tagsWatcher = w;
                }
                catch { } // the 15-second refresh still picks changes up
            }
        }
    }
}
