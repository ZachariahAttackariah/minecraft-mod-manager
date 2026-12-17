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
//  - Dependencies (CheckOutNeeds): before checking out, the page asks for what the mods require (from their jars'
//    own metadata, and what those require in turn) that the other list doesn't have. The jars here that provide
//    them are offered to check out along with them; the page asks, then checks them all out in one go.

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

        // The mod list a check-out goes to: its folder, the Prism instance it is (null for another mods folder) and its name.
        static string CheckOutTarget(string to, out InstanceInfo target, out string destName)
        {
            if (string.IsNullOrWhiteSpace(to)) throw new UserError("No mod list was chosen.");
            string dest = Path.GetFullPath(to);
            InstanceInfo found = PrismInstances().FirstOrDefault(i => SamePath(i.Mods, dest));
            bool known;
            lock (recentFolders) known = found != null || recentFolders.Any(f => SamePath(f, dest));
            if (!known) throw new UserError("That mod list isn't in the list any more. Close this and try again.");
            if (SamePath(dest, modsDir)) throw new UserError("They're in this mod list already.");
            if (found != null && found.Loader == null) throw new UserError(found.Name + " has no mod loader, so it can't take mods.");
            if (found == null && !Directory.Exists(dest)) throw new UserError(dest + " isn't there any more.");
            target = found;
            destName = found != null ? found.Name : FolderLabel(dest);
            return dest;
        }

        static Dictionary<string, object> CheckOutMods(List<string> files, string to)
        {
            if (files.Count == 0) throw new UserError("Nothing was selected.");
            InstanceInfo target;
            string destName;
            string src = modsDir, dest = CheckOutTarget(to, out target, out destName);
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

        // ---------- What a check-out needs ----------

        sealed class CheckOutNeed
        {
            public FileInfo Jar;
            public string Name, Version, Range;
            public readonly List<string> NeededBy = new List<string>(), NeededByFiles = new List<string>();
            public readonly List<string> Inside = new List<string>(); // needed for mods bundled inside it (not its own)
        }

        // Kind: off-there (the other list has it, turned off), not-here, inside (here only inside other mods, several:
        // Carriers), held (checked out somewhere already; Gone when that's the other list itself, which no longer has
        // the copy), borrowed, shared (the Shared tab supplies it).
        sealed class CheckOutGap
        {
            public string Id, Name, Kind, Where;
            public bool Gone;
            public readonly List<string> Carriers = new List<string>();
            public readonly List<string> NeededBy = new List<string>(), NeededByFiles = new List<string>();
        }

        // Before a check-out: what the mods going out require (the required dependencies in their jars' metadata,
        // their bundled parts' too, and what those require in turn) that the other list doesn't have, on or off.
        // Each is looked for in this folder: that mod's own jar, or failing one, the one mod here that carries it inside
        // (Create Aeronautics is a shell whose bundled parts addons need). Those are offered to check out with them.
        // The rest are only told: not here either, only inside several other mods, checked out somewhere already,
        // borrowed, shared, or in the other list but turned off there. Changes nothing.
        static Dictionary<string, object> CheckOutNeeds(List<string> files, string to)
        {
            if (files.Count == 0) throw new UserError("Nothing was selected.");
            InstanceInfo target;
            string destName;
            string src = modsDir, dest = CheckOutTarget(to, out target, out destName);
            Func<string, bool> isOff = n => n.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
            Func<JarMeta, IEnumerable<ModInfo>> idsOf = m => m.Mods.Concat(m.Nested);
            Func<string, string, bool> same = (a, b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            Func<FileInfo, string> nameOf = f => { ModInfo m = MainMod(GetJarMeta(f)); return (m != null ? m.Name ?? m.Id : null) ?? BaseJarName(f.Name); };
            List<FileInfo> srcJars = new DirectoryInfo(src).GetFiles().Where(f => JarName.IsMatch(f.Name)).ToList();
            List<FileInfo> destJars = Directory.Exists(dest) ? new DirectoryInfo(dest).GetFiles().Where(f => JarName.IsMatch(f.Name)).ToList() : new List<FileInfo>();
            // A jar is a mod's own when the mod is its own (or it's a wrapper whose only mod is inside, like Kotlin for Forge).
            Func<FileInfo, string, bool> ownOf = (f, id) => GetJarMeta(f).Mods.Any(m => same(m.Id, id)) || (GetJarMeta(f).Kind == "none" && GetJarMeta(f).Nested.Any(m => same(m.Id, id)));
            var ownHere = new HashSet<string>(srcJars.SelectMany(f => GetJarMeta(f).Kind == "none" ? GetJarMeta(f).Nested : GetJarMeta(f).Mods).Select(m => m.Id), StringComparer.OrdinalIgnoreCase);

            // What the other list has, turned on, and turned off (by mod id, bundled ones too: they load as well).
            var onThere = new HashSet<string>(destJars.Where(f => !isOff(f.Name)).SelectMany(f => idsOf(GetJarMeta(f))).Select(m => m.Id), StringComparer.OrdinalIgnoreCase);
            var offThere = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (FileInfo f in destJars.Where(f => isOff(f.Name)))
                foreach (ModInfo m in idsOf(GetJarMeta(f))) if (!offThere.ContainsKey(m.Id)) offThere[m.Id] = f;
            // A server's own mods folder doesn't need client-only dependencies (as TurnedOffNeeds).
            bool serverFolder = serverDir != null && SamePath(Path.Combine(serverDir, "mods"), dest);

            // Jars here that can't go: checked out already, borrowed from another list, or shared copies (which
            // Check out leaves to the Shared tab, like the page does).
            HashSet<string> held = CheckedOutIn(src);
            TagsDoc srcTags = TagsDocOf(src);
            Dictionary<string, object> outs = srcTags == null ? null : ExtraObj(srcTags, "checkouts", false);
            Dictionary<string, object> copiesHere = srcTags == null ? null : ExtraObj(srcTags, "checkedOutFrom", false);
            Func<FileInfo, bool> borrowed = f => KeyIn(copiesHere, WorkKey(MainId(f), BaseJarName(f.Name))) != null
                || (srcTags != null && srcTags.Mods.Any(kv => same(BaseJarName(kv.Key), BaseJarName(f.Name)) && kv.Value.Contains(BorrowedTag)));
            var sharedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var sharedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FileInfo f in AlwaysJars()) { string id = MainId(f); if (id != null) sharedIds.Add(id); else sharedFiles.Add(BaseJarName(f.Name)); }
            Func<FileInfo, bool> shared = f => { string id = MainId(f); return id != null ? sharedIds.Contains(id) : sharedFiles.Contains(BaseJarName(f.Name)); };
            Func<FileInfo, bool> blocked = f => held.Contains(BaseJarName(f.Name)) || borrowed(f) || shared(f);

            var going = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // jars going out: those picked, and those offered
            var provided = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<FileInfo>();
            foreach (string f in files.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var jar = new FileInfo(ResolveModFile(src, f));
                if (!going.Add(jar.Name)) continue;
                foreach (ModInfo m in idsOf(GetJarMeta(jar))) provided.Add(m.Id);
                queue.Enqueue(jar);
            }
            var needs = new List<CheckOutNeed>();
            var gaps = new List<CheckOutGap>();
            Action<List<string>, List<string>, string, string> addBy = (names, jars, name, file) => { if (!jars.Contains(file)) { jars.Add(file); names.Add(name); } };
            while (queue.Count > 0)
            {
                FileInfo jar = queue.Dequeue();
                JarMeta meta = GetJarMeta(jar);
                string owner = nameOf(jar);
                bool loaderMod = meta.Kind == "neoforge" || meta.Kind == "forge";
                // Those with a jar of their own here first, so a mod that carries another inside (Create, with Flywheel
                // and Ponder) is offered for itself before anything is looked for that only comes inside a jar.
                List<DepInfo> reqs = meta.AllDeps()
                    .Where(d => d.Type == "required" && !string.IsNullOrEmpty(d.Id) && !BuiltInIds.Contains(d.Id) && !(serverFolder && d.Side == "CLIENT"))
                    .GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase).Select(g => g.First())
                    .OrderBy(d => ownHere.Contains(d.Id) ? 0 : 1).ToList();
                foreach (DepInfo dep in reqs)
                {
                    string id = dep.Id;
                    if (idsOf(meta).Any(m => same(m.Id, id)) || onThere.Contains(id)) continue;
                    if (provided.Contains(id))
                    {
                        // Going already: one of those picked, or offered for another of them.
                        CheckOutNeed n = needs.FirstOrDefault(x => idsOf(GetJarMeta(x.Jar)).Any(m => same(m.Id, id)));
                        if (n == null || n.Jar.Name == jar.Name) continue;
                        addBy(n.NeededBy, n.NeededByFiles, owner, jar.Name);
                        if (!ownOf(n.Jar, id))
                        {
                            string part = idsOf(GetJarMeta(n.Jar)).First(m => same(m.Id, id)).Name ?? id;
                            if (part != n.Name && !n.Inside.Contains(part)) n.Inside.Add(part);
                        }
                        continue;
                    }
                    CheckOutGap gap = gaps.FirstOrDefault(g => same(g.Id, id));
                    if (gap != null) { addBy(gap.NeededBy, gap.NeededByFiles, owner, jar.Name); continue; }
                    gap = new CheckOutGap { Id = id, Name = id };
                    FileInfo off;
                    if (offThere.TryGetValue(id, out off)) { gap.Kind = "off-there"; gap.Name = nameOf(off); }
                    else
                    {
                        List<FileInfo> cands = srcJars.Where(f => !going.Contains(f.Name) && idsOf(GetJarMeta(f)).Any(m => same(m.Id, id))).ToList();
                        Func<FileInfo, string> ver = f => idsOf(GetJarMeta(f)).First(m => same(m.Id, id)).Version ?? "";
                        // Its own jar, even one that can't go (that's said, rather than offering another mod that carries
                        // it). With none, a jar that carries it inside, but only when one mod here does (Create
                        // Aeronautics' shell for its parts): when several do (Flywheel inside Create and in mods that
                        // happen to bundle it), which one is the user's call, so they're named instead.
                        List<FileInfo> pool = cands.Where(f => ownOf(f, id)).ToList();
                        List<string> homes = null;
                        if (pool.Count == 0)
                        {
                            homes = cands.GroupBy(f => MainId(f) ?? BaseJarName(f.Name), StringComparer.OrdinalIgnoreCase).Select(g => nameOf(g.First()))
                                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList();
                            if (homes.Count == 1) pool = cands;
                        }
                        // One that can go, in the version wanted, turned on, newest.
                        FileInfo pick = pool.OrderBy(f => blocked(f) ? 1 : 0).ThenBy(f => InRange(ver(f), dep.Range) ? 0 : 1)
                            .ThenBy(f => isOff(f.Name) ? 1 : 0).ThenByDescending(ver, Comparer<string>.Create(CompareVersions)).FirstOrDefault();
                        if (pick == null && homes != null && homes.Count > 1)
                        {
                            // It also needs one of those (Create, for Flywheel): it comes with that one, offered or told.
                            if (cands.Select(MainId).Any(cid => cid != null && reqs.Any(d => same(d.Id, cid)))) continue;
                            gap.Kind = "inside";
                            gap.Name = idsOf(GetJarMeta(cands[0])).First(m => same(m.Id, id)).Name ?? id;
                            gap.Carriers.AddRange(homes);
                        }
                        else if (pick == null)
                        {
                            if (!loaderMod) continue; // a Fabric mod's own needs: the pre-launch check leaves those to Connector too
                            gap.Kind = "not-here";
                        }
                        else if (held.Contains(BaseJarName(pick.Name)))
                        {
                            string rk = KeyIn(outs, BaseJarName(pick.Name));
                            Dictionary<string, object> rec = rk != null ? D(outs[rk]) : null;
                            string there = ResolveFolderRef(rec);
                            gap.Kind = "held";
                            gap.Name = nameOf(pick);
                            gap.Where = rec != null ? S(rec, "name") : null;
                            gap.Gone = there != null && SamePath(there, dest);
                        }
                        else if (borrowed(pick)) { gap.Kind = "borrowed"; gap.Name = nameOf(pick); }
                        else if (shared(pick)) { gap.Kind = "shared"; gap.Name = nameOf(pick); }
                        else
                        {
                            ModInfo main = MainMod(GetJarMeta(pick));
                            var need = new CheckOutNeed { Jar = pick, Name = nameOf(pick), Version = main != null ? main.Version : ver(pick) };
                            string inside = ownOf(pick, id) ? null : idsOf(GetJarMeta(pick)).First(m => same(m.Id, id)).Name ?? id;
                            if (inside == need.Name) inside = null; // a shell named after the part it carries
                            if (inside != null) need.Inside.Add(inside);
                            if (!InRange(ver(pick), dep.Range))
                                need.Range = owner + " needs " + (inside != null ? inside + " " : "") + DescribeRange(dep.Range) + ", and this has " + (ver(pick).Length > 0 ? ver(pick) : "another version");
                            addBy(need.NeededBy, need.NeededByFiles, owner, jar.Name);
                            needs.Add(need);
                            going.Add(pick.Name);
                            foreach (ModInfo m in idsOf(GetJarMeta(pick))) provided.Add(m.Id);
                            queue.Enqueue(pick); // and what it needs in turn
                            continue;
                        }
                    }
                    addBy(gap.NeededBy, gap.NeededByFiles, owner, jar.Name);
                    gaps.Add(gap);
                }
            }
            Func<List<string>, List<string>, List<object>> by = (names, jars) => names.Select((n, i) => (object)Obj("name", n, "file", jars[i])).ToList();
            return Obj("ok", true, "to", destName, "from", FolderOwnerName(src),
                "needs", needs.Select(n => (object)Obj("file", n.Jar.Name, "name", n.Name, "version", n.Version, "off", isOff(n.Jar.Name), "range", n.Range, "inside", n.Inside,
                    "neededBy", by(n.NeededBy, n.NeededByFiles))).ToList(),
                "gaps", gaps.Select(g => (object)Obj("id", g.Id, "name", g.Name, "kind", g.Kind, "where", g.Where, "gone", g.Gone, "carriers", g.Carriers, "neededBy", by(g.NeededBy, g.NeededByFiles))).ToList());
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
