// The Settings page's preferences: kept under "prefs" in MinecraftModManager.settings.json and sent to the
// page with every state, so the look applies before anything draws. The page knows the defaults; only
// what the user changed is stored. Every key is checked against what it may hold.

using System;
using System.Collections.Generic;
using System.Linq;

namespace MinecraftModManager
{
    static partial class Program
    {
        static readonly Dictionary<string, object> prefs = new Dictionary<string, object>();

        static readonly Dictionary<string, string[]> PrefChoices = new Dictionary<string, string[]>
        {
            { "theme", new[] { "dark", "light", "system", "clock" } },
            { "darkShade", new[] { "charcoal", "deepslate", "midnight", "spruce", "moss", "warped", "crimson", "obsidian", "black", "custom" } },
            { "lightShade", new[] { "snow", "birch", "stone", "sand", "petal", "ice", "leaf", "custom" } },
            { "contrast", new[] { "normal", "high" } },
            { "accent", new[] { "emerald", "slime", "prismarine", "diamond", "sky", "lapis", "amethyst", "cherry", "redstone", "lava", "copper", "gold", "honey", "bone", "custom" } },
            { "tint", new[] { "none", "some", "strong" } },
            { "background", new[] { "glow", "plain", "aurora", "fade", "blocks", "bricks", "dots", "stripes", "contours", "stars" } },
            { "bgStrength", new[] { "faint", "normal", "strong" } },
            { "bgDim", new[] { "20", "40", "60", "75", "90" } },
            { "bgBlur", new[] { "0", "6", "14", "28" } },
            { "bgFit", new[] { "cover", "tile", "pixel" } },
            { "panels", new[] { "solid", "flat", "raised", "outline", "glass", "block" } },
            { "glass", new[] { "82", "64", "40", "20" } },
            { "corners", new[] { "square", "slight", "round", "extra" } },
            { "buttonStyle", new[] { "flat", "block", "outline", "pill" } },
            { "playStyle", new[] { "flat", "block", "fade", "glow", "outline" } },
            { "tabStyle", new[] { "underline", "pill", "box", "block" } },
            { "switchStyle", new[] { "round", "block" } },
            { "scrollbars", new[] { "normal", "thin", "accent" } },
            { "font", new[] { "noto", "grotesk", "system", "rounded", "readable", "verdana", "bahnschrift", "serif", "mono", "custom" } },
            { "textSize", new[] { "80", "90", "100", "110", "120", "135", "150", "175", "200" } },
            { "pageWidth", new[] { "narrow", "normal", "wide", "full" } },
            { "navPlace", new[] { "top", "left" } },
            { "sidePanels", new[] { "both", "left", "right", "hidden" } },
            { "toastPlace", new[] { "right", "center", "top" } },
            { "motion", new[] { "system", "on", "reduce" } },
            { "startPage", new[] { "last", "mods", "libraries", "features", "packs", "shared", "configs", "keys", "server", "snapshots" } },
            { "listLayout", new[] { "rows", "cards", "tiles" } },
            { "density", new[] { "compact", "comfortable", "roomy" } },
            { "iconSize", new[] { "small", "normal", "large", "huge" } },
            { "iconShape", new[] { "rounded", "square", "circle" } },
            { "rowStyle", new[] { "lines", "zebra", "plain", "boxes" } },
            { "rowStripe", new[] { "none", "tag", "side" } },
            { "rowActions", new[] { "hover", "always" } },
            { "tagStyle", new[] { "tint", "solid", "outline", "dot", "text" } },
            { "tagColors", new[] { "vivid", "soft", "pastel", "earth", "grey" } },
            { "tagShape", new[] { "square", "pill" } },
            { "tagsPerRow", new[] { "3", "5", "all" } },
            { "tagOrder", new[] { "alpha", "file" } },
            { "tagHide", new[] { "ctrl", "cycle" } },
            { "updateChannel", new[] { "auto", "release", "beta", "alpha" } },
            { "searchSources", new[] { "both", "modrinth", "curseforge" } },
            { "serverRestart", new[] { "off", "6", "12", "24" } },
        };
        static readonly string[] PrefFlags = { "fileNames", "autoLibraries", "hidePrism", "tagLibraries", "tagSides", "serverConfigsAuto", "blockyTitle", "checkBeforePlay", "serverExtras", "confirmDelete", "whatChanged", "serverBackups", "worldBackups", "showIcons", "colSide", "colTags", "colVersion", "descriptions", "showShared" };
        // Colours; the ones that can be "auto" are the app's own until you pick one.
        static readonly string[] PrefColours = { "accentColor", "shadeColor" }, PrefAutoColours = { "accent2", "colorClient", "colorServer" };
        // Not part of a saved look.
        static readonly string[] NotLooks = { "looks", "tagHues", "tagSlots", "changelogSeen" };

        static Dictionary<string, object> PrefsCopy()
        {
            lock (prefs) return new Dictionary<string, object>(prefs);
        }

        // Every change is checked before any is kept, so one bad value can't leave half of a look behind. A null puts a
        // setting back to its default.
        static Dictionary<string, object> SetPrefs(Dictionary<string, object> body)
        {
            var clean = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> p in body) clean[p.Key] = p.Value == null ? null : CleanPref(p.Key, p.Value);
            lock (prefs)
            {
                foreach (KeyValuePair<string, object> p in clean)
                {
                    if (p.Value == null) prefs.Remove(p.Key);
                    else prefs[p.Key] = p.Value;
                }
            }
            SaveSettings();
            return Obj("ok", true, "prefs", PrefsCopy());
        }

        static bool IsHexColour(string v)
        {
            return v != null && System.Text.RegularExpressions.Regex.IsMatch(v, "^#[0-9a-fA-F]{6}$");
        }

        // The value as it's kept, or an error saying what it should look like.
        static object CleanPref(string key, object value)
        {
            string text = value as string;
            string[] choices;
            if (PrefChoices.TryGetValue(key, out choices))
            {
                string v = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
                if (!choices.Contains(v)) throw new UserError("\"" + v + "\" isn't a choice for " + key + ".");
                return v;
            }
            if (PrefFlags.Contains(key))
            {
                if (!(value is bool)) throw new UserError(key + " is on or off.");
                return value;
            }
            if (PrefColours.Contains(key) || PrefAutoColours.Contains(key))
            {
                if (text == "auto" && PrefAutoColours.Contains(key)) return text;
                if (!IsHexColour(text)) throw new UserError("A colour has to look like #2fb465.");
                return text.ToLowerInvariant();
            }
            switch (key)
            {
                case "fontName":
                    // It goes into a style as a quoted name, so only what font names are made of.
                    if (text == null || !System.Text.RegularExpressions.Regex.IsMatch(text, @"^[\p{L}\p{N} ._\-]{1,40}$")) throw new UserError("A font name has only letters, numbers, spaces and dashes (40 at most).");
                    return text;
                case "appTitle":
                    if (text == null || text.Length > 40) throw new UserError("The title can be 40 characters at most.");
                    return text;
                case "changelogSeen":
                    // The newest changelog entry shown so far ("yyyy-mm-dd#lines"), for What's new after an update.
                    if (text == null || !System.Text.RegularExpressions.Regex.IsMatch(text, @"^\d{4}-\d{2}-\d{2}#\d{1,4}$")) throw new UserError("changelogSeen has to look like 2026-01-31#4.");
                    return text;
                case "tagHues":
                case "tagSlots":
                case "looks":
                    break;
                default:
                    throw new UserError("There's no setting called " + key + ".");
            }
            var map = value as Dictionary<string, object>;
            if (map == null) throw new UserError(key + " has to be a list of names and values.");
            var kept = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> kv in map)
            {
                if (kv.Key.Length > 64 || kv.Value == null) continue;
                if (key == "tagHues")
                {
                    // Your own colour per tag: { tag: "#rrggbb" }; a tag left out goes back to its automatic colour.
                    if (IsHexColour(kv.Value as string)) kept[kv.Key] = ((string)kv.Value).ToLowerInvariant();
                }
                else if (key == "tagSlots")
                {
                    // Which automatic colour each tag got, the first time it was seen ({ tag: n }), so a tag
                    // keeps its colour from one start to the next, in every folder.
                    int n;
                    if (int.TryParse(Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture), out n) && n >= 0 && n <= 4096) kept[kv.Key] = n;
                }
                else
                {
                    // Looks you saved: { name: { setting: value } }.
                    var look = kv.Value as Dictionary<string, object>;
                    if (look == null || kv.Key.Trim().Length == 0) continue;
                    if (kept.Count >= 50) throw new UserError("50 saved looks is the most. Remove one first.");
                    var values = new Dictionary<string, object>();
                    foreach (KeyValuePair<string, object> s in look)
                        if (s.Value != null && !NotLooks.Contains(s.Key)) values[s.Key] = CleanPref(s.Key, s.Value);
                    kept[kv.Key] = values;
                }
            }
            return kept;
        }

        static bool PrefFlag(string key, bool fallback)
        {
            object v;
            lock (prefs) return prefs.TryGetValue(key, out v) && v is bool ? (bool)v : fallback;
        }

        static string PrefChoice(string key, string fallback)
        {
            object v;
            lock (prefs) return prefs.TryGetValue(key, out v) && v is string ? (string)v : fallback;
        }

        // A new key is tried against CurseForge before it's kept; an empty one switches CurseForge off.
        static Dictionary<string, object> SetCurseForgeKey(string key)
        {
            key = (key ?? "").Trim();
            if (key.Length == 0)
            {
                curseforgeKey = null;
                SaveSettings();
                return Obj("ok", true, "curseforge", false);
            }
            string old = curseforgeKey;
            curseforgeKey = key;
            try
            {
                if (CfHttp("GET", "/games/" + CfMinecraft, null) == null) throw new UserError("CurseForge didn't recognise that key.");
            }
            catch (UserError)
            {
                curseforgeKey = old;
                throw;
            }
            SaveSettings();
            return Obj("ok", true, "curseforge", true);
        }
    }
}
