// Checking mods out to another mod list, and back in.
//  - Check out (right-click a mod): a copy goes into the mod list picked (a Prism instance or a mods folder from
//    the instance list), with its tags and on/off, and that copy is the one to change. The original stays where
//    it was with the "checked-out" tag, and the app changes nothing about it: no turning it on or off,
//    deleting, updating, switching versions, moving it out (Cut, Move to), version fixes, presets, the
//    problem-mod finder, snapshot restores or shared-mod swaps. Each of these leaves it and says so. Copying it,
//    its details and its configs still work.
//  - Check back in (on the original or on the copy): when the copy was changed (updated, switched), it replaces
//    the original, which goes to the Recycle Bin; the original keeps its on/off state and tags. Then the copy
//    leaves the other list (to the Recycle Bin) and the lock comes off.
//  - Where each mod went is kept in both folders' mod-tags.json: "checkouts" in the original's folder (by jar
//    name) and "checkedOutFrom" in the other (by mod id, so it still matches after the copy is updated). Folders
//    inside a Prism instance are kept by instance and path within it as well, so another computer that syncs
//    the folders finds them under its own user folder.
//  - The copy gets the "borrowed" tag, checked-out's partner. Neither is ticked or unticked by hand: they come
//    and go with these two, and neither can be renamed or deleted. Folders whose tags belong to another tool (LinkedTags.cs) can't check out or take check-outs, but
//    a "Checked out" tag there still locks a mod.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MinecraftModManager
{
    static partial class Program
    {
        const string CheckedOutTag = "checked-out";
        // Its partner, on the copy in the list it was checked out to.
        const string BorrowedTag = "borrowed";
        const string BorrowedDescription = "Borrowed: checked out from another mod list, which keeps the original locked. Change it here, then Check back in to send it home.";
        static bool IsCheckoutTag(string tag) { return tag == CheckedOutTag || tag == BorrowedTag; }
        const string CheckedOutDescription = "Checked out to another mod list: the app leaves the original as it is (no turning on or off, deleting, updating, switching versions or moving it). Change the copy there, then Check back in.";

        // The jars (names without .disabled) of a folder that are checked out.
        static HashSet<string> CheckedOutIn(string dir)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(dir)) return set;
            try
            {
                TagsDoc doc = TagsDocOf(dir);
                if (doc != null)
                    foreach (KeyValuePair<string, List<string>> kv in doc.Mods)
                        if (kv.Value.Contains(CheckedOutTag)) set.Add(BaseJarName(kv.Key));
            }
            catch { }
            return set;
        }

        static bool IsCheckedOut(string dir, string file)
        {
            return file != null && CheckedOutIn(dir).Contains(BaseJarName(file));
        }

        // what: "turn it on or off", "delete or replace it", "update it"...
        static void RefuseCheckedOut(string dir, string file, string what)
        {
            if (IsCheckedOut(dir, file))
                throw new UserError(BaseJarName(file) + " is checked out, so the app won't " + what + " here. Change the copy it was checked out to, or Check back in first (right-click it).");
        }

        // ---------- Where things went ----------

        // A record object kept in mod-tags.json beside the tags (created when asked).
        static Dictionary<string, object> ExtraObj(TagsDoc doc, string key, bool create)
        {
            int i = doc.Extra.FindIndex(e => e.Key == key);
            Dictionary<string, object> d = i >= 0 ? doc.Extra[i].Value as Dictionary<string, object> : null;
            if (d == null && create)
            {
                d = new Dictionary<string, object>();
                if (i >= 0) doc.Extra[i] = new KeyValuePair<string, object>(key, d);
                else doc.Extra.Add(new KeyValuePair<string, object>(key, d));
            }
            return d;
        }

        static void DropEmptyExtra(TagsDoc doc, string key)
        {
            int i = doc.Extra.FindIndex(e => e.Key == key);
            var d = i >= 0 ? doc.Extra[i].Value as Dictionary<string, object> : null;
            if (i >= 0 && (d == null || d.Count == 0)) doc.Extra.RemoveAt(i);
        }

        static string KeyIn(Dictionary<string, object> d, string key)
        {
            return d == null || key == null ? null : d.Keys.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase));
        }

        // The copy's record is found by mod id, which stays the same when it's updated.
        static string WorkKey(string modId, string jarKey)
        {
            return !string.IsNullOrEmpty(modId) ? modId.ToLowerInvariant() : "file:" + jarKey.ToLowerInvariant();
        }

        // A folder, written so another computer finds it too: by Prism instance and the path inside it when it's
        // in one, and the full path as it is here.
        static Dictionary<string, object> FolderRef(string dir)
        {
            string full = Path.GetFullPath(dir).TrimEnd('\\');
            var r = new Dictionary<string, object> { { "name", FolderOwnerName(full) }, { "path", full } };
            foreach (InstanceInfo i in PrismInstances())
            {
                string game = Path.GetFullPath(Path.GetDirectoryName(i.Mods.TrimEnd('\\'))).TrimEnd('\\');
                if (!full.Equals(game, StringComparison.OrdinalIgnoreCase) && !full.StartsWith(game + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                r["instance"] = i.Id;
                r["rel"] = full.Length > game.Length ? full.Substring(game.Length + 1) : "";
                break;
            }
            return r;
        }

        static string ResolveFolderRef(Dictionary<string, object> r)
        {
            if (r == null) return null;
            string id = S(r, "instance");
            if (id != null)
            {
                InstanceInfo i = PrismInstances().FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
                if (i != null)
                {
                    string p = Path.Combine(Path.GetDirectoryName(i.Mods.TrimEnd('\\')), S(r, "rel") ?? "");
                    if (Directory.Exists(p)) return p;
                }
            }
            string path = S(r, "path");
            return path != null && Directory.Exists(path) ? path : null;
        }

        // ---------- Check out ----------

        static Dictionary<string, object> CheckOutMods(List<string> files, string to)
        {
            if (files.Count == 0) throw new UserError("Nothing was selected.");
            if (string.IsNullOrWhiteSpace(to)) throw new UserError("No mod list was chosen.");
            string src = modsDir, dest = Path.GetFullPath(to);
            InstanceInfo target = PrismInstances().FirstOrDefault(i => SamePath(i.Mods, dest));
            bool known;
            lock (recentFolders) known = target != null || recentFolders.Any(f => SamePath(f, dest));
            if (!known) throw new UserError("That mod list isn't in the list any more. Close this and try again.");
            if (SamePath(dest, src)) throw new UserError("They're in this mod list already.");
            if (target != null && target.Loader == null) throw new UserError(target.Name + " has no mod loader, so it can't take mods.");
            if (target == null && !Directory.Exists(dest)) throw new UserError(dest + " isn't there any more.");
            string destName = target != null ? target.Name : FolderLabel(dest);
            if (HasLinkedTags(src)) throw new UserError("This folder's tags come from another launcher's tag file, so nothing here can be checked out (the lock couldn't be written).");
            if (HasLinkedTags(dest)) throw new UserError(destName + "'s tags come from another launcher's tag file, so nothing can be checked out to it.");

            var notes = new List<string>();
            HashSet<string> held = CheckedOutIn(src);
            TagsDoc srcTags = TagsDocOf(src);
            Dictionary<string, object> copiesHere = srcTags == null ? null : ExtraObj(srcTags, "checkedOutFrom", false);
            var names = new List<string>();
            foreach (string f in files.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string path = ResolveModFile(src, f);
                string key = BaseJarName(f);
                if (held.Contains(key)) { notes.Add(key + " is checked out already."); continue; }
                if (KeyIn(copiesHere, WorkKey(MainId(new FileInfo(path)), key)) != null
                    || (srcTags != null && srcTags.Mods.Any(kv => string.Equals(BaseJarName(kv.Key), key, StringComparison.OrdinalIgnoreCase) && kv.Value.Contains(BorrowedTag))))
                { notes.Add(key + " is borrowed from another mod list: check it back in first."); continue; }
                names.Add(Path.GetFileName(path));
            }
            var pasted = new List<string>();
            if (names.Count > 0)
            {
                var c = new ClipState { Kind = "mods", Cut = false, Dir = src, From = FolderOwnerName(src), SourceGame = GameDir(), SourceSide = "game", Names = names };
                Directory.CreateDirectory(dest); // a new instance may not have a mods folder until its first launch
                PasteMods(c, dest, destName, target != null ? target.Minecraft : null, target != null ? target.Loader : null, pasted, new List<string>(), notes);
            }
            if (pasted.Count > 0)
            {
                Dictionary<string, object> toRef = FolderRef(dest), fromRef = FolderRef(src);
                string at = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                lock (FileLock)
                {
                    string sp = Path.Combine(src, "mod-tags.json"), dp = Path.Combine(dest, "mod-tags.json");
                    TagsDoc sd = LoadTagsDoc(sp), dd = LoadTagsDoc(dp);
                    int def = sd.Tags.FindIndex(t => t.Key == CheckedOutTag);
                    if (def >= 0) sd.Tags[def] = new KeyValuePair<string, string>(CheckedOutTag, CheckedOutDescription);
                    else sd.Tags.Add(new KeyValuePair<string, string>(CheckedOutTag, CheckedOutDescription));
                    Dictionary<string, object> outs = ExtraObj(sd, "checkouts", true), froms = ExtraObj(dd, "checkedOutFrom", true);
                    foreach (string name in pasted)
                    {
                        string key = BaseJarName(name);
                        string modKey = sd.Mods.Keys.FirstOrDefault(k => string.Equals(BaseJarName(k), key, StringComparison.OrdinalIgnoreCase)) ?? key;
                        List<string> tags;
                        if (!sd.Mods.TryGetValue(modKey, out tags)) { tags = new List<string>(); sd.Mods[modKey] = tags; }
                        if (!tags.Contains(CheckedOutTag)) tags.Add(CheckedOutTag);
                        string id = MainId(new FileInfo(Path.Combine(src, name)));
                        var rec = new Dictionary<string, object>(toRef) { { "at", at } };
                        if (id != null) rec["id"] = id;
                        string old = KeyIn(outs, key);
                        if (old != null) outs.Remove(old);
                        outs[key] = rec;
                        var back = new Dictionary<string, object>(fromRef) { { "file", key }, { "at", at } };
                        string wk = WorkKey(id, key), oldBack = KeyIn(froms, wk);
                        if (oldBack != null) froms.Remove(oldBack);
                        froms[wk] = back;
                    }
                    // The copies are marked borrowed.
                    int bdef = dd.Tags.FindIndex(t => t.Key == BorrowedTag);
                    if (bdef >= 0) dd.Tags[bdef] = new KeyValuePair<string, string>(BorrowedTag, BorrowedDescription);
                    else dd.Tags.Add(new KeyValuePair<string, string>(BorrowedTag, BorrowedDescription));
                    foreach (string name in pasted)
                    {
                        string key = BaseJarName(name);
                        string modKey = dd.Mods.Keys.FirstOrDefault(k => string.Equals(BaseJarName(k), key, StringComparison.OrdinalIgnoreCase)) ?? key;
                        List<string> tags;
                        if (!dd.Mods.TryGetValue(modKey, out tags)) { tags = new List<string>(); dd.Mods[modKey] = tags; }
                        tags.Remove(CheckedOutTag);
                        if (!tags.Contains(BorrowedTag)) tags.Add(BorrowedTag);
                    }
                    SaveTagsDoc(sp, sd);
                    SaveTagsDoc(dp, dd);
                }
                Log("Checkout  " + string.Join(", ", pasted.Select(BaseJarName)) + " from " + FolderOwnerName(src) + " to " + destName + " (" + dest + ")");
            }
            return Obj("ok", true, "checkedOut", pasted, "to", destName, "notes", notes);
        }

        // ---------- Check back in ----------

        static Dictionary<string, object> CheckInMods(List<string> files)
        {
            if (files.Count == 0) throw new UserError("Nothing was selected.");
            var done = new List<string>();
            var notes = new List<string>();
            foreach (string f in files.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try { done.Add(CheckInOne(f, notes)); }
                catch (UserError ex) { notes.Add(ex.Message); }
            }
            return Obj("ok", true, "checkedIn", done, "notes", notes);
        }

        // From either side: the original (checked-out tag) or the copy (a checkedOutFrom record here).
        static string CheckInOne(string file, List<string> notes)
        {
            string here = modsDir;
            var jar = new FileInfo(ResolveModFile(here, file));
            string key = BaseJarName(jar.Name);
            if (HasLinkedTags(here)) throw new UserError(key + ": this folder's tags come from another launcher's tag file, so it can't be checked in from here.");
            TagsDoc hereDoc;
            lock (FileLock) hereDoc = LoadTagsDoc(Path.Combine(here, "mod-tags.json"));
            if (IsCheckedOut(here, jar.Name))
            {
                Dictionary<string, object> outs = ExtraObj(hereDoc, "checkouts", false);
                string rk = KeyIn(outs, key);
                Dictionary<string, object> rec = rk == null ? null : D(outs[rk]);
                if (rec == null) return FinishCheckIn(here, key, jar.Name, null, null, notes, key + " had no note of where it was checked out to, so it's just unlocked.");
                string dest = ResolveFolderRef(rec);
                if (dest == null) throw new UserError(key + " was checked out to " + (S(rec, "name") ?? "another mod list") + ", which isn't on this computer, so it can't be checked back in from here.");
                List<FileInfo> destJars = new DirectoryInfo(dest).GetFiles().Where(f => JarName.IsMatch(f.Name)).ToList();
                FileInfo work = SameModIn(destJars, jar).FirstOrDefault();
                return FinishCheckIn(here, key, jar.Name, dest, work, notes, null);
            }
            Dictionary<string, object> froms = ExtraObj(hereDoc, "checkedOutFrom", false);
            string fk = KeyIn(froms, WorkKey(MainId(jar), key));
            if (fk == null && hereDoc.Mods.Any(kv => string.Equals(BaseJarName(kv.Key), key, StringComparison.OrdinalIgnoreCase) && kv.Value.Contains(BorrowedTag)))
            {
                // Marked borrowed, but with no note of where from: it just stops being borrowed.
                lock (FileLock)
                {
                    string hp = Path.Combine(here, "mod-tags.json");
                    TagsDoc hd = LoadTagsDoc(hp);
                    foreach (KeyValuePair<string, List<string>> kv in hd.Mods)
                        if (string.Equals(BaseJarName(kv.Key), key, StringComparison.OrdinalIgnoreCase)) kv.Value.Remove(BorrowedTag);
                    SaveTagsDoc(hp, hd);
                }
                notes.Add(key + " had no note of where it was borrowed from, so it's just not borrowed any more.");
                return key;
            }
            if (fk == null) throw new UserError(key + " isn't checked out.");
            Dictionary<string, object> back = D(froms[fk]);
            string src = ResolveFolderRef(back);
            if (src == null) throw new UserError(key + " came from " + (S(back, "name") ?? "another mod list") + ", which isn't on this computer, so it can't be checked back in from here.");
            string orig = S(back, "file") ?? key;
            string srcName = File.Exists(Path.Combine(src, orig)) ? orig : File.Exists(Path.Combine(src, orig + ".disabled")) ? orig + ".disabled" : null;
            return FinishCheckIn(src, orig, srcName, here, jar, notes, null);
        }

        // key: the original's jar name as it was checked out; srcName: its file in src now (null when it's gone);
        // work: the copy in dest (null when it's gone).
        static string FinishCheckIn(string src, string key, string srcName, string dest, FileInfo work, List<string> notes, string note)
        {
            string srcLabel = FolderOwnerName(src), destLabel = dest == null ? null : FolderOwnerName(dest);
            string finalKey = key;
            if (note != null) notes.Add(note);
            if (work != null && work.Exists)
            {
                string workKey = BaseJarName(work.Name);
                string oldPath = srcName == null ? null : Path.Combine(src, srcName);
                bool same = oldPath != null && FileSha1(new FileInfo(oldPath)) == FileSha1(work);
                if (!same)
                {
                    // The changed copy replaces the original, which keeps its on/off state (and goes to the Recycle Bin).
                    bool off = srcName != null ? srcName.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) : work.Name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                    string newPath = Path.Combine(src, workKey + (off ? ".disabled" : ""));
                    string twin = Path.Combine(src, off ? workKey : workKey + ".disabled");
                    foreach (string p in new[] { newPath, twin })
                        if (File.Exists(p) && (oldPath == null || !SamePath(p, oldPath)))
                            throw new UserError(srcLabel + " already has a different file called " + workKey + ", so " + key + " can't be checked back in. Rename or remove one of them first.");
                    if (oldPath != null) AssertNotInUse(oldPath);
                    string temp = newPath + ".checkin";
                    File.Copy(work.FullName, temp, true);
                    if (oldPath != null && !RecyclePaths(new[] { oldPath }))
                    {
                        File.Delete(temp); // the app's own copy, made just now
                        throw new UserError("Windows couldn't move " + srcName + " to the Recycle Bin (it may be in use), so " + key + " wasn't checked back in.");
                    }
                    File.Move(temp, newPath);
                    if (srcName == null) TagAlwaysCopy(src, workKey, null, TagsDocOf(dest)); // the original was gone: the copy brings its tags
                    else if (!string.Equals(workKey, key, StringComparison.OrdinalIgnoreCase)) TagAlwaysCopy(src, workKey, key, null); // tags follow the new file name
                    finalKey = workKey;
                    notes.Add(srcName == null ? key + " wasn't in " + srcLabel + " any more, so the copy from " + destLabel + " went back in as " + workKey + "."
                        : srcLabel + " has " + workKey + " now (the changed copy from " + destLabel + "); the old " + srcName + " is in the Recycle Bin.");
                }
                if (!RecyclePaths(new[] { work.FullName })) notes.Add("Windows couldn't move the copy in " + destLabel + " to the Recycle Bin (it may be in use), so delete " + work.Name + " there.");
                else RemoveTagEntries(dest, new List<string> { workKey });
            }
            else if (dest != null) notes.Add(key + "'s copy in " + destLabel + " is gone, so the original stays as it was.");

            // The lock comes off, and both notes of where it went.
            lock (FileLock)
            {
                string sp = Path.Combine(src, "mod-tags.json");
                TagsDoc sd = LoadTagsDoc(sp);
                foreach (KeyValuePair<string, List<string>> kv in sd.Mods)
                    if (string.Equals(BaseJarName(kv.Key), key, StringComparison.OrdinalIgnoreCase) || string.Equals(BaseJarName(kv.Key), finalKey, StringComparison.OrdinalIgnoreCase))
                    {
                        kv.Value.Remove(CheckedOutTag);
                        kv.Value.Remove(BorrowedTag); // a copy that came home in place of a missing original brings its tags
                    }
                Dictionary<string, object> outs = ExtraObj(sd, "checkouts", false);
                foreach (string k in new[] { KeyIn(outs, key), KeyIn(outs, finalKey) }.Where(k => k != null).Distinct()) outs.Remove(k);
                DropEmptyExtra(sd, "checkouts");
                SaveTagsDoc(sp, sd);
                if (dest != null && !HasLinkedTags(dest))
                {
                    string dp = Path.Combine(dest, "mod-tags.json");
                    TagsDoc dd = LoadTagsDoc(dp);
                    Dictionary<string, object> froms = ExtraObj(dd, "checkedOutFrom", false);
                    if (froms != null)
                    {
                        foreach (string k in froms.Keys.ToList())
                        {
                            Dictionary<string, object> back = D(froms[k]);
                            if (back != null && string.Equals(S(back, "file"), key, StringComparison.OrdinalIgnoreCase) && SamePath(ResolveFolderRef(back) ?? "", src)) froms.Remove(k);
                        }
                        DropEmptyExtra(dd, "checkedOutFrom");
                    }
                    // A copy that couldn't go to the Recycle Bin stays, but isn't borrowed any more.
                    if (work != null)
                        foreach (KeyValuePair<string, List<string>> kv in dd.Mods)
                            if (string.Equals(BaseJarName(kv.Key), BaseJarName(work.Name), StringComparison.OrdinalIgnoreCase)) kv.Value.Remove(BorrowedTag);
                    SaveTagsDoc(dp, dd);
                }
            }
            Log("Checkin   " + finalKey + " back into " + srcLabel + (destLabel != null ? " from " + destLabel : ""));
            return finalKey;
        }
    }
}
