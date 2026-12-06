// Version requirements between installed mods. When one mod needs another in a range with an upper end
// ("[1.5.4]", "[1.5,1.6)"), updates of the needed mod stay inside that range: the update offered is the newest
// version every such mod accepts, or none (held, with the reason) when no newer one fits. Without this an
// update, or Update all, could move a library past what its dependents accept, and the game wouldn't start.
//
// A site's version name isn't the mod's own version, but it nearly always contains it ("1.21.1-1.5.6",
// "mc1.21.1-0.8.13-neoforge", "vinery-1.5.4+1.21.1.jar"). The version-like pieces of the name, other than
// Minecraft's own version, are checked against the range. When no piece can be read the update isn't held.
//
// The same reading puts the likely versions first when the pre-launch check fixes a version problem
// (FixVersions.cs), and picks a missing mod's version when the mod that needs it asks for a range (MissingDeps.cs).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MinecraftModManager
{
    static partial class Program
    {
        sealed class VersionNeed { public string Range, By; }

        static readonly HashSet<string> PlatformIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "minecraft", "neoforge", "forge", "fabricloader", "fabric-loader", "quilt_loader", "java" };

        // A range that can rule out a newer version: every part is one exact version or has an upper end.
        static bool HasUpperBound(string range)
        {
            if (string.IsNullOrWhiteSpace(range)) return false;
            range = range.Replace(" ", "");
            if (!range.StartsWith("[") && !range.StartsWith("(")) return false;
            bool any = false;
            foreach (Match m in Regex.Matches(range, @"([\[\(])([^\[\]\(\)]*)([\]\)])"))
            {
                string body = m.Groups[2].Value;
                int comma = body.IndexOf(',');
                if (comma >= 0 && body.Substring(comma + 1).Length == 0) return false;
                any = true;
            }
            return any;
        }

        // What the enabled mods in a folder need of each mod id, for ranges that can rule out a newer version.
        static Dictionary<string, List<VersionNeed>> BoundedNeeds(string dir)
        {
            var needs = new Dictionary<string, List<VersionNeed>>(StringComparer.OrdinalIgnoreCase);
            if (dir == null || !Directory.Exists(dir)) return needs;
            foreach (FileInfo f in new DirectoryInfo(dir).GetFiles("*.jar"))
            {
                JarMeta meta;
                try { meta = GetJarMeta(f); } catch (Exception) { continue; }
                if (meta == null || meta.Broken) continue;
                ModInfo main = MainMod(meta);
                string by = main != null ? main.Name ?? main.Id : f.Name;
                foreach (DepInfo d in meta.AllDeps())
                {
                    if (d.Id == null || PlatformIds.Contains(d.Id) || d.Type == "incompatible" || d.Type == "discouraged" || !HasUpperBound(d.Range)) continue;
                    if (meta.Mods.Concat(meta.Nested).Any(m => m.Id.Equals(d.Id, StringComparison.OrdinalIgnoreCase))) continue;
                    List<VersionNeed> l;
                    if (!needs.TryGetValue(d.Id, out l)) needs[d.Id] = l = new List<VersionNeed>();
                    l.Add(new VersionNeed { Range = d.Range, By = by });
                }
            }
            return needs;
        }

        // The needs on the mods inside one jar that its installed version meets. A need it already misses is the
        // pre-launch check's to fix, not a reason to hold an update.
        static List<VersionNeed> NeedsOn(Dictionary<string, List<VersionNeed>> needs, string dir, string file)
        {
            var list = new List<VersionNeed>();
            if (needs == null || needs.Count == 0 || file == null) return list;
            JarMeta meta;
            try { meta = GetJarMeta(new FileInfo(Path.Combine(dir, file))); } catch (Exception) { return list; }
            if (meta == null) return list;
            foreach (ModInfo m in meta.Mods)
            {
                List<VersionNeed> l;
                if (needs.TryGetValue(m.Id, out l)) list.AddRange(l.Where(n => InRange(m.Version, n.Range)));
            }
            return list;
        }

        static readonly Regex VersionPiece = new Regex(@"(?<![\d.])\d+(?:\.\d+)+(?:[-.]?(?:alpha|beta|pre|rc|snapshot)[.-]?\d*)?", RegexOptions.IgnoreCase);

        // Whether a site's version name or file name falls in the range; null when it has no version-like piece
        // other than Minecraft's own version.
        static bool? NumberFits(string number, string range)
        {
            if (string.IsNullOrEmpty(number)) return null;
            string mcBase = Regex.Match(gameVersion ?? "", @"^\d+\.\d+").Value;
            List<string> pieces = VersionPiece.Matches(Regex.Replace(number, @"\.jar$", "", RegexOptions.IgnoreCase)).Cast<Match>()
                .Select(m => m.Value).Where(p => p != gameVersion && p != mcBase).ToList();
            if (pieces.Count == 0) return null;
            return pieces.Any(p => InRange(p, range));
        }

        // Either name, when one of them can be read.
        static bool? NamesFit(string a, string b, string range)
        {
            return NumberFits(a, range) ?? NumberFits(b, range);
        }

        static string NeedText(VersionNeed n) { return n.By + " needs " + DescribeRange(n.Range); }

        // The update to offer a Modrinth jar: the newest one, or when that would break a mod that needs this one in
        // a range, the newest newer version inside every such range (within: why it isn't the newest). heldBy: set
        // when that's the only reason there's none.
        static Dictionary<string, object> FittingUpdate(Dictionary<string, List<VersionNeed>> needs, string dir, string file, string hash,
            out string heldBy, out string within)
        {
            heldBy = within = null;
            Dictionary<string, object> latest = UpdateFor(hash);
            if (latest == null) return null;
            List<VersionNeed> on = NeedsOn(needs, dir, file);
            VersionNeed blocking = on.FirstOrDefault(n => NumberFits(S(latest, "version_number"), n.Range) == false);
            if (blocking == null) return latest;
            Dictionary<string, object> current = VersionByHash[hash];
            string currentDate = S(current, "date_published") ?? "";
            string[] types = AllowedTypes(dir, S(current, "project_id"), S(current, "version_type"));
            try
            {
                lock (ModrinthLock)
                    foreach (Dictionary<string, object> v in ProjectVersions(S(current, "project_id")))
                    {
                        if (string.CompareOrdinal(S(v, "date_published") ?? "", currentDate) <= 0) break;
                        if (!types.Contains(S(v, "version_type")) || S(v, "id") == S(current, "id")) continue;
                        string fileName = A(Get(v, "files")).Select(D).Where(x => x != null).OrderByDescending(x => Bool(x, "primary")).Select(x => S(x, "filename")).FirstOrDefault();
                        if (on.All(n => NamesFit(S(v, "version_number"), fileName, n.Range) == true)) { within = NeedText(blocking); return v; }
                    }
            }
            catch (UserError) { }
            heldBy = NeedText(blocking);
            return null;
        }

        // The same for a CurseForge jar, in the shape CfUpdateFor gives: { fileId, filename, releaseType }.
        static Dictionary<string, object> FittingCfUpdate(Dictionary<string, List<VersionNeed>> needs, string dir, string file, Dictionary<string, object> match,
            out string heldBy, out string within)
        {
            heldBy = within = null;
            Dictionary<string, object> latest = CfUpdateFor(match);
            if (latest == null) return null;
            List<VersionNeed> on = NeedsOn(needs, dir, file);
            VersionNeed blocking = on.FirstOrDefault(n => NumberFits(S(latest, "filename"), n.Range) == false);
            if (blocking == null) return latest;
            long modId = CfId(Get(match, "id")), currentId = CfId(Get(D(Get(match, "file")), "id"));
            string[] types = AllowedTypes(dir, "cf:" + modId, CfReleaseName(Get(D(Get(match, "file")), "releaseType")));
            try
            {
                foreach (Dictionary<string, object> f in CfFiles(modId))
                {
                    long id = CfId(Get(f, "id"));
                    if (id <= currentId || !types.Contains(CfReleaseName(Get(f, "releaseType")))) continue;
                    if (on.All(n => NamesFit(S(f, "fileName"), S(f, "displayName"), n.Range) == true))
                    {
                        within = NeedText(blocking);
                        return Obj("fileId", id, "filename", S(f, "fileName"), "releaseType", Get(f, "releaseType"));
                    }
                }
            }
            catch (UserError) { }
            heldBy = NeedText(blocking);
            return null;
        }
    }
}
