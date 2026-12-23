// Authors: clicking an author's name (a search result, or a mod's details) shows everything of theirs in Add mods,
// with switches for their mods, resource packs, data packs and shader packs. The searches take an author filter:
// Modrinth's by username (the "author" its search results carry) or by organisation, CurseForge's by author id.
// The search boxes over the Mods and Packs lists find what's installed by its authors (InstalledAuthors).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace MinecraftModManager
{
    static partial class Program
    {
        // What a Modrinth username or an organisation's address can be; a search filter with anything else is refused.
        static readonly Regex ModrinthName = new Regex(@"^[A-Za-z0-9_.\-]{1,64}$");

        // The Modrinth search facet for an author's projects (any of what's in it), or null when there's no author.
        // Modrinth's search can't be asked for every organisation by name, so an organisation's projects are listed
        // one by one.
        static string[] AuthorFacet(string author, string org)
        {
            var any = new List<string>();
            if (!string.IsNullOrWhiteSpace(author))
            {
                if (!ModrinthName.IsMatch(author.Trim())) throw new UserError("That isn't an author's name.");
                any.Add("author:" + author.Trim());
            }
            if (!string.IsNullOrWhiteSpace(org))
            {
                List<string> projects = OrgProjects(org.Trim());
                if (projects.Count == 0 && any.Count == 0) throw new UserError("That organisation has nothing on Modrinth any more.");
                any.AddRange(projects.Take(300).Select(id => "project_id:" + id));
            }
            return any.Count > 0 ? any.ToArray() : null;
        }

        static readonly Dictionary<string, KeyValuePair<DateTime, List<string>>> ProjectsByOrg = new Dictionary<string, KeyValuePair<DateTime, List<string>>>();

        // The ids of an organisation's projects on Modrinth, kept for ten minutes. slug: its address there.
        static List<string> OrgProjects(string slug)
        {
            if (!ModrinthName.IsMatch(slug)) throw new UserError("That isn't an organisation's name.");
            lock (ProjectsByOrg)
            {
                KeyValuePair<DateTime, List<string>> kept;
                if (ProjectsByOrg.TryGetValue(slug, out kept) && DateTime.UtcNow - kept.Key < TimeSpan.FromMinutes(10)) return kept.Value;
            }
            List<string> ids = A(HttpJson("GET", "https://api.modrinth.com/v3/organization/" + Uri.EscapeDataString(slug) + "/projects", null))
                .Select(p => S(D(p), "id")).Where(id => id != null).ToList();
            lock (ProjectsByOrg) ProjectsByOrg[slug] = new KeyValuePair<DateTime, List<string>>(DateTime.UtcNow, ids);
            return ids;
        }

        // An author typed into the search bar ("@name"), or one clicked on a result of one site, to find them on the
        // other (site: the one to ask). Modrinth: a search for their projects, which also gives the name as Modrinth
        // spells it, and the organisation of that name. CurseForge has no author lookup, but its search matches author
        // names, so an author of one of the results with exactly that name gives their id. project: a Modrinth
        // project of theirs, for a name that isn't quite the same on both sites (AlikeNames).
        static Dictionary<string, object> FindAuthor(string typed, string site, string project)
        {
            string name = Regex.Replace((typed ?? "").Trim().TrimStart('@').Trim(), @"\s+", " ");
            if (name.Length == 0) throw new UserError("Type an author's name after the @.");
            if (name.Length > 64) throw new UserError("That isn't an author's name.");
            string mrName = null, org = null, orgName = null, cfName = null;
            long cfId = 0;
            var problems = new List<string>();
            if (site != "curseforge")
            {
                try
                {
                    if (ModrinthName.IsMatch(name))
                    {
                        // As typed, else the spelling of the user with that name, which Modrinth finds whatever the capitals.
                        mrName = ModrinthAuthorProjects(name);
                        if (mrName == null)
                        {
                            string user = S(D(ModrinthGet("/user/" + Uri.EscapeDataString(name))), "username");
                            if (user != null && user != name) mrName = ModrinthAuthorProjects(user);
                        }
                    }
                    // An organisation goes by its address, which has no spaces: Team Resourceful is team-resourceful.
                    foreach (string slug in new[] { name, name.Replace(' ', '-'), name.Replace(" ", "") }.Distinct().Where(x => ModrinthName.IsMatch(x)))
                    {
                        Dictionary<string, object> found = D(HttpJson("GET", "https://api.modrinth.com/v3/organization/" + Uri.EscapeDataString(slug), null));
                        if (found == null || S(found, "slug") == null) continue;
                        if (OrgProjects(S(found, "slug")).Count > 0) { org = S(found, "slug"); orgName = S(found, "name"); }
                        break;
                    }
                    if (mrName == null && org == null && !string.IsNullOrEmpty(project))
                    {
                        string theirs = ModrinthAuthor(project);
                        if (AlikeNames(theirs, name)) mrName = theirs;
                    }
                }
                catch (UserError ex) { problems.Add("Modrinth: " + ex.Message); }
            }
            if (site != "modrinth" && CfReady)
            {
                try
                {
                    Dictionary<string, object> author = null;
                    for (int page = 0; page < 3 && author == null; page++)
                    {
                        object[] mods = A(Get(D(CfHttp("GET", "/mods/search?gameId=" + CfMinecraft + "&sortField=2&sortOrder=desc&pageSize=50&index=" + page * 50 +
                            "&searchFilter=" + Uri.EscapeDataString(name), null)), "data"));
                        author = CfAuthors(mods).FirstOrDefault(a => string.Equals((S(a, "name") ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase));
                        if (mods.Length < 50) break;
                    }
                    if (author == null && !string.IsNullOrEmpty(project))
                    {
                        string slug;
                        lock (ModrinthLock) slug = S(GetProject(project), "slug");
                        if (slug != null)
                            author = CfAuthors(A(Get(D(CfHttp("GET", "/mods/search?gameId=" + CfMinecraft + "&slug=" + Uri.EscapeDataString(slug), null)), "data")))
                                .FirstOrDefault(a => AlikeNames(S(a, "name"), name));
                    }
                    cfId = CfId(Get(author, "id"));
                    cfName = S(author, "name");
                }
                catch (UserError ex) { problems.Add("CurseForge: " + ex.Message); }
            }
            if (mrName == null && org == null && cfId == 0 && string.IsNullOrEmpty(site))
                throw new UserError(problems.Count > 0 ? "Couldn't look " + name + " up. " + string.Join(" ", problems)
                    : "No author called " + name + " has anything on Modrinth" + (CfReady ? " or CurseForge" : "") + ".");
            return Obj("ok", true, "name", mrName ?? orgName ?? cfName ?? name, "mr", mrName, "org", org, "cfId", cfId);
        }

        static IEnumerable<Dictionary<string, object>> CfAuthors(object[] mods)
        {
            return mods.SelectMany(m => A(Get(D(m), "authors"))).Select(D).Where(a => a != null);
        }

        // The same person under nearly the same name (Darkhax and DarkhaxDev, Shadows_of_Fire and ShadowsOfFire): one
        // name holds the other. People who only share a project, under names of their own, aren't mixed up.
        static bool AlikeNames(string a, string b)
        {
            a = Regex.Replace((a ?? "").ToLowerInvariant(), "[^a-z0-9]", "");
            b = Regex.Replace((b ?? "").ToLowerInvariant(), "[^a-z0-9]", "");
            string part = a.Length <= b.Length ? a : b, whole = a.Length <= b.Length ? b : a;
            return part.Length > 0 && (part == whole || (part.Length >= 5 && whole.Contains(part)));
        }

        // The author's name as Modrinth's search gives it, when it finds any project of theirs; else null.
        static string ModrinthAuthorProjects(string author)
        {
            string facets = new JavaScriptSerializer().Serialize(new object[] { AuthorFacet(author, null) });
            Dictionary<string, object> result = D(ModrinthGet("/search?limit=1&facets=" + Uri.EscapeDataString(facets)));
            return S(D(A(Get(result, "hits")).FirstOrDefault()), "author");
        }

        static readonly Dictionary<string, string> AuthorByProject = new Dictionary<string, string>();

        // A Modrinth project's author as its search results name them, so the author filter finds the same person.
        // Asked once per project, then kept.
        static string ModrinthAuthor(string projectId)
        {
            if (string.IsNullOrEmpty(projectId)) return null;
            lock (AuthorByProject)
            {
                string known;
                if (AuthorByProject.TryGetValue(projectId, out known)) return known;
            }
            string author = null;
            try
            {
                string facets = new JavaScriptSerializer().Serialize(new object[] { new[] { "project_id:" + projectId } });
                Dictionary<string, object> result = D(ModrinthGet("/search?limit=1&facets=" + Uri.EscapeDataString(facets)));
                author = S(D(A(Get(result, "hits")).FirstOrDefault()), "author");
            }
            catch (UserError) { return null; }   // not kept: asked again next time
            lock (AuthorByProject) AuthorByProject[projectId] = author;
            return author;
        }

        // ---- Who made what's installed, for the search boxes over the lists ----

        // Names tidied for the lists: one space between words, no "Made by", no placeholder a build never filled in.
        static string[] AuthorNames(IEnumerable<string> names)
        {
            return names.Where(n => n != null && !n.Contains("${"))
                .Select(n => Regex.Replace(Regex.Replace(n, @"\s+", " ").Trim(), @"^(made )?by ", "", RegexOptions.IgnoreCase))
                .Where(n => n.Length > 0).Select(n => n.Length > 60 ? n.Substring(0, 60).TrimEnd() + "…" : n)
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToArray();
        }

        // A mods.toml's authors: "Vazkii, quat" is two; some write a list, ["Vazkii", "quat"], which can run over
        // several lines (ParseToml reads line by line, so it's taken from the text).
        static string[] JarAuthors(string value, string toml)
        {
            if (value == null) return new string[0];
            if (!value.StartsWith("[")) return AuthorNames(value.Split(',', ';', '\n'));
            Match list = Regex.Match(toml, @"(?ms)^\s*authors\s*=\s*\[(.*?)\]");
            return AuthorNames(Regex.Matches(list.Success ? list.Groups[1].Value : value, "\"([^\"]*)\"|'([^']*)'").Cast<Match>()
                .Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value));
        }

        // Modrinth project id -> the names on its page: its organisation, then the people on its team.
        static readonly Dictionary<string, string[]> NamesByProject = new Dictionary<string, string[]>();

        // What Modrinth and CurseForge call the authors of the mods here, or of the packs in one folder: file name ->
        // names. The page asks once its list shows, so the list never waits for this; the names inside the jars come
        // with the list itself. A file whose site doesn't answer is left out and asked about again another time.
        static Dictionary<string, object> InstalledAuthors(string kind, string placeId)
        {
            var names = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            List<FileInfo> rest;
            lock (ModrinthLock)
            {
                List<FileInfo> files = kind == "mods"
                    ? (Directory.Exists(modsDir) ? new DirectoryInfo(modsDir).GetFiles().Where(f => JarName.IsMatch(f.Name)).ToList() : new List<FileInfo>())
                    : PackEntries(FindPlace(kind, placeId).Dir).OfType<FileInfo>().ToList();
                var projects = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, string> file in IdentifyFiles(files)) projects[file.Key] = S(VersionByHash[file.Value], "project_id");
                try { FetchNames(projects.Values); } catch (UserError) { }
                foreach (KeyValuePair<string, string> file in projects)
                {
                    string[] found;
                    if (file.Value != null && NamesByProject.TryGetValue(file.Value, out found)) names[file.Key] = found;
                }
                rest = files.Where(f => projects.ContainsKey(f.Name) && projects[f.Name] == null).ToList();
            }
            // The rest is CurseForge's, or neither's. Outside the lock, so a big pack being read here doesn't hold up
            // Add mods. (One too big to read for this keeps to its name.)
            List<FileInfo> readable = CfReady ? rest.Where(f => kind == "mods" || f.Length < 256L * 1024 * 1024).ToList() : new List<FileInfo>();
            try
            {
                Dictionary<string, Dictionary<string, object>> matches = readable.Count == 0 ? null : CfIdentify(readable);
                foreach (FileInfo f in rest)
                {
                    Dictionary<string, object> match = null;
                    if (matches != null && !matches.TryGetValue(f.Name, out match) && kind == "mods") match = CfLooseMatch(f);
                    names[f.Name] = match == null ? new string[0] : AuthorNames(CfAuthors(new object[] { CfMod(CfId(Get(match, "id"))) }).Select(a => S(a, "name")));
                }
            }
            catch (UserError) { }
            return Obj("ok", true, "names", names);
        }

        // Asks Modrinth who made these projects, a hundred at a time: their teams, and beside them their organisations.
        // Once per project.
        static void FetchNames(IEnumerable<string> ids)
        {
            List<Dictionary<string, object>> ask = ids.Where(id => id != null && ProjectById.ContainsKey(id) && !NamesByProject.ContainsKey(id)).Distinct()
                .Select(id => ProjectById[id]).ToList();
            if (ask.Count == 0) return;
            Func<string, string, List<Func<object[]>>> pages = (key, url) =>
            {
                string[] all = ask.Select(p => S(p, key)).Where(x => x != null).Distinct().ToArray();
                return Enumerable.Range(0, (all.Length + 99) / 100)
                    .Select(i => (Func<object[]>)(() => A(HttpJson("GET", url + JsonArrayParam(all.Skip(i * 100).Take(100).ToArray()), null)))).ToList();
            };
            List<Func<object[]>> teams = pages("team", ModrinthApi + "/teams?ids="), orgs = pages("organization", "https://api.modrinth.com/v3/organizations?ids=");
            List<object[]> answers = AllAtOnce(teams.Concat(orgs).ToList());
            var team = new Dictionary<string, List<string>>();
            foreach (Dictionary<string, object> member in answers.Take(teams.Count).SelectMany(x => x).SelectMany(A).Select(D).Where(m => m != null))
            {
                string id = S(member, "team_id");
                if (id == null) continue;
                if (!team.ContainsKey(id)) team[id] = new List<string>();
                string name = S(D(Get(member, "user")), "username");
                if (S(member, "role") == "Owner") team[id].Insert(0, name); else team[id].Add(name);
            }
            var org = new Dictionary<string, string>();
            foreach (Dictionary<string, object> o in answers.Skip(teams.Count).SelectMany(x => x).Select(D).Where(o => o != null && S(o, "id") != null)) org[S(o, "id")] = S(o, "name");
            foreach (Dictionary<string, object> p in ask)
            {
                string orgName;
                List<string> people;
                org.TryGetValue(S(p, "organization") ?? "", out orgName);
                team.TryGetValue(S(p, "team") ?? "", out people);
                NamesByProject[S(p, "id")] = AuthorNames(new[] { orgName }.Concat(people ?? new List<string>()));
            }
        }
    }
}
