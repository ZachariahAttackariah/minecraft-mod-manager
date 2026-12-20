// Shared files and Syncthing.
// Each computer has its own shared mods and packs (the Shared tab, kept in this computer's data folder) and
// copies them into its own instances, so copies of them are kept out of Syncthing: every shared file's name is
// listed in the .stignore (Syncthing's own ignore list) of every folder Syncthing syncs on this computer,
// between two comment lines of the app's. A name without a folder matches that file wherever it is in the synced
// folder, so a shared file never syncs, whichever instance or other folder it's in.
//  - Syncthing never syncs .stignore itself, so each computer keeps its own list, for its own shared files.
//  - Mods are listed on and off (.jar.disabled), shader packs with their settings file (<pack>.zip.txt).
//  - The list is rewritten whenever the shared files go out (app start, Play, adding, removing, ticking), before
//    anything is copied, so Syncthing never picks a copy up. Names no longer shared come off the list then.
//  - Lines anyone else wrote in .stignore are left as they are.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace MinecraftModManager
{
    static partial class Program
    {
        const string SyncIgnoreStart = "// Minecraft Mod Manager: this computer's shared mods and packs, by name. Each computer copies in its own, so they never sync.";
        const string SyncIgnoreEnd = "// Minecraft Mod Manager: end of shared files";

        static string syncthingConfigOverride; // --syncthing <config.xml>, for testing

        // The folders Syncthing syncs on this computer, from its own settings (none when it isn't installed).
        // A test run (--mods) never touches the real ones.
        static List<string> SyncthingFolders()
        {
            var roots = new List<string>();
            if (syncthingConfigOverride == null && !rememberFolder) return roots;
            string[] configs = syncthingConfigOverride != null ? new[] { syncthingConfigOverride } : new[] {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Syncthing", "config.xml"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Syncthing", "config.xml") };
            foreach (string cfg in configs)
            {
                if (!File.Exists(cfg)) continue;
                try
                {
                    var doc = new XmlDocument();
                    doc.Load(cfg);
                    foreach (XmlNode node in doc.SelectNodes("/configuration/folder"))
                    {
                        var el = node as XmlElement;
                        string p = el == null ? "" : el.GetAttribute("path");
                        if (p.StartsWith("~")) p = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + p.Substring(1);
                        if (p.Length > 0 && Directory.Exists(p)) roots.Add(Path.GetFullPath(p).TrimEnd('\\'));
                    }
                }
                catch { }
            }
            return roots.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // Every shared file's name, as it can appear anywhere: mods on or off, packs, shader settings.
        static List<string> SharedFileNames()
        {
            var names = new List<string>();
            foreach (FileInfo j in AlwaysJars()) { names.Add(j.Name); names.Add(j.Name + ".disabled"); }
            foreach (string kind in PackKinds)
                foreach (FileInfo p in SharedPacks(kind))
                {
                    names.Add(p.Name);
                    if (kind == "shaderpacks") names.Add(p.Name + ".txt");
                }
            return names.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        }

        // A file name as a Syncthing pattern that matches just that name, in any folder.
        static string SyncIgnorePattern(string name)
        {
            // * ? [ ] { } are wildcards and | is the escape (on Windows); ? stands in for any one of them.
            string p = Regex.Replace(name, @"[*?\[\]{}|\\]", "?");
            // A line starting with ! or # means something else; ? matches that first letter all the same.
            if (p.StartsWith("!") || p.StartsWith("#")) p = "?" + p.Substring(1);
            return p;
        }

        // Rewrites the app's lines in every synced folder's .stignore. Called under AlwaysLock, before copying.
        static void UpdateSharedSyncIgnore()
        {
            List<string> roots = SyncthingFolders();
            if (roots.Count == 0) return;
            List<string> lines = SharedFileNames().Select(SyncIgnorePattern).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (string root in roots)
            {
                try
                {
                    if (WriteSyncIgnore(root, lines))
                        Log("Shared    Syncthing's ignore list in " + root + (lines.Count > 0 ? " keeps out " + Plural(lines.Count, "shared file name", "shared file names") : " no longer lists shared files"));
                }
                catch (Exception ex) { Log("Shared    couldn't update Syncthing's ignore list in " + root + ": " + ex.Message); }
            }
        }

        static void TryUpdateSharedSyncIgnore()
        {
            try { UpdateSharedSyncIgnore(); }
            catch (Exception ex) { Log("Shared    couldn't update Syncthing's ignore lists: " + ex.Message); }
        }

        // Puts the lines between the app's two comment lines (replacing what was there), or takes the block out
        // when there are none. Returns whether the file changed.
        static bool WriteSyncIgnore(string root, List<string> patterns)
        {
            string file = Path.Combine(root, ".stignore");
            bool exists = File.Exists(file);
            List<string> lines = exists ? File.ReadAllText(file, Encoding.UTF8).Replace("\r\n", "\n").Split('\n').ToList() : new List<string>();
            if (lines.Count > 0 && lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1);
            int a = lines.IndexOf(SyncIgnoreStart), b = a < 0 ? -1 : lines.IndexOf(SyncIgnoreEnd, a);
            var block = new List<string>();
            if (patterns.Count > 0)
            {
                block.Add(SyncIgnoreStart);
                block.AddRange(patterns);
                block.Add(SyncIgnoreEnd);
            }
            var result = lines.ToList();
            int at = result.Count;
            if (a >= 0) { result.RemoveRange(a, (b > a ? b : a) - a + 1); at = a; }
            result.InsertRange(Math.Min(at, result.Count), block);
            if (result.SequenceEqual(lines) || (!exists && block.Count == 0)) return false;
            // Syncthing marks .stignore hidden, and Windows refuses to replace a hidden file (File.WriteAllText), so
            // the file is opened as it is and rewritten in place, keeping its attributes.
            byte[] bytes = new UTF8Encoding(false).GetBytes(result.Count > 0 ? string.Join("\n", result) + "\n" : "");
            using (var fs = new FileStream(file, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.SetLength(bytes.Length);
            }
            return true;
        }

        // For the Shared tab: the synced folders whose .stignore lists the shared files.
        static List<string> SyncIgnoredFolders()
        {
            try
            {
                return SyncthingFolders().Where(r =>
                {
                    string f = Path.Combine(r, ".stignore");
                    return File.Exists(f) && File.ReadAllText(f, Encoding.UTF8).Contains(SyncIgnoreStart);
                }).ToList();
            }
            catch { return new List<string>(); }
        }
    }
}
