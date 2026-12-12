// The "checked-out" tag: a tag every folder offers, which can't be renamed or deleted. The app changes nothing
// about a mod that has it: no turning it on or off, deleting, updating, switching versions, moving it out
// (Cut, Move to), version fixes, presets, the problem-mod finder, snapshot restores or shared-mod swaps. It's
// left as it is and each of these says so. Copying it elsewhere, its details and its config files are
// unchanged, and its tags can still be changed, so the tag can be taken off again.
// The tag is read from the folder's own mod-tags.json or, read-only, from the tags another tool keeps
// (LinkedTags.cs), where a "Checked out" tag reads as checked-out too.

using System;
using System.Collections.Generic;
using System.Linq;

namespace MinecraftModManager
{
    static partial class Program
    {
        const string CheckedOutTag = "checked-out";
        const string CheckedOutDescription = "Checked out: the app leaves these mods as they are (no turning on or off, deleting, updating, switching versions or moving them). Take the tag off to change them again.";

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
                throw new UserError(BaseJarName(file) + " is checked out, so the app won't " + what + ". Take its checked-out tag off first.");
        }
    }
}
