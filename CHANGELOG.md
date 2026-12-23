# Changelog

What changed in Minecraft Mod Manager, newest first. The app shows this under Settings › Changelog,
and after an update it offers what's new since the last time it was opened.

## 2026-12-22
- A new layout for phones. Mods, Packs, Configs, Server and More are icons along the bottom of the screen, the header takes two short rows, and the list starts about twice as high up. A mod's row keeps its switch and an Update button; its other actions are behind ⋯, or hold the row. A phone on its side gets the same layout.
- On a phone, one Filters button beside each search box holds the sorting, the sides, the tags and the other filters, and shows how many are on. Menus and windows come up from the bottom, with buttons big enough for a finger. Configs shows either the files or the open one, and the keyboard on Key Binds comes up when a key is being changed.
- On a phone, hints say tap and hold instead of click and right-click, and what only helps at the PC is left out (keyboard shortcuts, Open in Notepad, Show in folder).
- Searching by author (type @name in Add mods, or pick an author's name) also finds organisations such as CaffeineMC and Team Resourceful, and names with spaces. Picking a name from one site looks for the same author on the other. An author with nothing of the kind on show gets buttons to what they do make.
- The search boxes on the Mods and Packs pages find authors too: type a name, or @name for authors only. What was found by its author shows the name, below what was found by its own. The names come from the mods themselves, Modrinth and CurseForge.
- Add mods opens wider, with two results side by side, and follows Page width (Settings › Layout).
- Fixed: on a phone, the menu beside Add mods opened near the top of the screen, and tapping outside a menu to close it could select the search box.
- Fixed: on a phone, a config file opened out of sight below the list of files, and Clear was off the screen when mods were selected.
- Fixed: with both sites on, Add mods could freeze when the results didn't fill the window: for an author who is on only one of the sites, or with a side picked.
- Fixed: when an author couldn't be found, the page kept the name of the author before. Pressing Enter right after typing a name could also drop the search.
- Fixed: Features can sort items by most recipes or most used, and biomes by most mobs or most ores. Those choices never showed.

## 2026-12-21
- Many more ways to change how it looks, under Settings › Looks. 16 colour looks (Old Forest, Taiga, Ocean, Cherry Grove, Ice and others beside the old five) and 7 styles (Calm, Blocky, Soft, Glass, Minimal, Lines, Dense) set several things at once. Below them, one at a time: more accent colours and a second accent, dark and light shades or one of your own, a light theme by day, contrast, ten backgrounds, how a background picture fits, shows and blurs, panels, corners, buttons, PLAY, switches, scroll bars, fonts, the app's title, page width, tabs along the top or down the left, side panels on either side or hidden, where messages appear, row spacing, rows, cards or tiles, icon size and shape, a stripe for a mod's side or first tag, and the shape and colours of tags. Each has a small preview and its own reset.
- Your own looks: save the look you have under a name, copy it as text to use on another computer, or put everything back with Reset all (which can be undone). The default look is the same as before.
- Shorter wording across the app: messages, page introductions, settings and tooltips.
- Tidier pages. The bar for selected mods only shows when something is selected, at the bottom of the window. Snapshots come first on their page, Cleanup only lists what has something to clean, Recent changes are grouped by day in plain words, the keyboard on Key Binds has bigger keys, and the Biomes list on Features folds like the other side panels.
- On a phone: the header takes two rows instead of four, and the folded side panels share one.
- Fixed: Back went to the wrong page, or left the app, after moving between tabs. Each page also keeps its place when you come back to it.
- Fixed: a setting or look that couldn't be saved still said it had been.
- Fixed: white text on bright accent colours was hard to read; it's dark there now.
- Fixed: with the Grotesk font, all text was bold.
- Fixed: opening the Server page with no server set up asked for a comparison that could only fail.
- Fixed: renaming a snapshot had no Save button, and restoring one that already matches offered "Restore 0 changes".

## 2026-12-20
- Fixed: an instance's memory setting could be ignored by the launcher, so the game ran with the launcher's 4 GB default and crashed (Testing Environment ran out of memory loading Terrain Diffusion after being set to 20 GB). The app added the memory lines at the end of instance.cfg, which since the launcher started saving column widths there is its [UI] section, where it never reads them. Memory now goes into [General] with the instance's other settings, the app reads settings only from there (so it shows the memory the game really gets), and Play moves any memory setting left in the wrong place back where the launcher reads it.
- Fixed: shared mods weren't being kept out of Syncthing. Syncthing marks each folder's .stignore hidden, and Windows refused to replace a hidden file, so every update of the ignore lists failed ("Access to the path ... is denied" in actions.log). The list is now rewritten in place.
- One tag file with the other launcher. Tags now live in .mod-tags.json, the file and layout the other launcher keeps (keyed by mod id, so tags follow a mod through updates), and the mod manager reads and writes it everywhere. Folders the other launcher had taken over, like Materials, are no longer read-only: Check out, Check back in and tag changes work there again. Entries for mods that aren't in a folder are kept, and tag names with spaces or capitals ("Integrated into Minecities") show as integrated-into-minecities and are written back as they were. A folder with only the older mod-tags.json moves over on its first tag change; the old file is kept as .mod-tags.json.original.
- A note on several mods at once. Pick the mods, then the note button in the selection bar, or right-click and "Add a note to N…". The note goes on a new line after any note a mod already has (a mod whose note already has that line is left as it is); when some of them have notes, "Replace their notes" swaps those for the new one instead. Undo puts every note back as it was. Works the same from a phone.

## 2026-12-17
- Check out asks about dependencies. When the mods being checked out require others (read from their jars, and what those require in turn) that the mod list they're going to doesn't have, on or off, Check out first asks whether to check those out too: one needed mod is a yes or no, several are listed with what needs each and can be unticked. Yes checks them all out together, the same way (copies to change there, originals here locked). A mod's own jar is preferred, in the version asked for; a needed mod that comes only inside another jar here brings that jar when just one mod carries it (Create Aeronautics' parts), and when several do (Flywheel) they're named for you to pick. Ones that can't come along are said instead: not in this list either, checked out somewhere else already (or checked out to that list with its copy gone), borrowed, shared (the Shared tab supplies those), or turned off in the other list.

## 2026-12-12
- The lock mark on a checked-out mod now says "checked out" beside it, and the mark on a borrowed mod says "borrowed".
- Checked-out and borrowed no longer count as topic tags: a mod with only those (and client / server) is listed under untagged, and they no longer show among the row's tag chips. The lock or borrowed mark beside the file name still shows it, and the two stay pinned at the top of the Tags panel to filter by.
- A mod checked out to (or borrowed from) a folder inside an instance, such as a storage folder in a planning instance, is named by that folder rather than the instance it sits in.
- Resting the cursor on a checked-out mod's row says where it's checked out to (and since when); on a borrowed mod's row, where it's borrowed from. On a phone, tap the lock mark (or the borrowed mark) beside the file name to see the same.
- A checked-out mod's on/off switch, delete and update buttons are greyed out (the switch grey whether the mod is on or off), even when its row is hovered or picked. Its details page greys out Turn on/off, Delete and Update too, and adds Check back in.
- New borrowed tag, checked-out's partner: Check out tags the copy in the other mod list borrowed, and Check back in takes it off. Like checked-out it can't be ticked by hand, renamed or deleted, and it sits beside checked-out at the top of the Tags panel and the right-click tag list (where a borrowed copy offers Check back in).
- Check outâ€¦ and Check back in replace ticking the checked-out tag by hand. Check out (right-click a mod, or the new icon in the selection bar) puts a copy in the mod list you pick, where it's the one to change; the original stays locked with the checked-out tag, and its row and menu say where it went. Check back in, from either list, brings the copy home if it was changed (updated or switched), removes it from the other list and unlocks the original. Mods checked out by hand before have no record of where they went, so Check back in simply unlocks them. The pinned spot at the top of the right-click tag list now offers Check outâ€¦ or Check back in.
- A notification with many messages shows the first one and how many more there are. Click it (or Details) for a panel with every message, which can copy them all.
- Notifications at the bottom right never grow taller than the window: a long message scrolls inside its notice, a tall stack of them scrolls with the newest in view, and long messages stay up longer before fading (hovering still keeps any of them up).
- Shared mods are listed in the Shared tab only. The Mods and Libraries lists leave them out (the jars stay in the folder as before), with a Show shared box in the list's heading, and how many there are, to list them too. The box is remembered, it only shows where the folder has shared mods, and searching for is:shared still finds them.
- Shared resource packs, shader packs and data packs work the same way in the Packs tab: listed in the Shared tab, with the same Show shared box beside the sort menu.
- Shared files stay out of Syncthing. Every shared mod (on or off), pack and shader settings file is listed by name in the .stignore (Syncthing's ignore list) of every folder Syncthing syncs on this computer, so a copy never syncs, whichever folder it's in. Each computer keeps its own list for its own shared files; the list follows the Shared tab as files are added or removed, and other lines in .stignore are left alone. The Shared tab says which folders it covers.
- New checked-out tag, offered in every folder: the app leaves a mod with it as it is. No turning it on or off, deleting, updating, switching versions, cutting or moving it out, and presets, version fixes, the problem-mod finder, snapshot restores and shared-mod updates pass it by (and say so). It can still be copied, its details and configs still open, and its tags still change, so the tag can come off again. The tag can't be renamed or deleted.
- The checked-out tag sits in its own small section at the top of the Tags panel beside the list, with a line under it, so it never scrolls away.

## 2026-12-11
- Automatic config sharing (game to server, and between instances) skips Syncthing conflict copies (files with `.sync-conflict-` in the name). They are leftovers, not settings, and were being copied to the server as if they were.

## 2026-12-06
- Updates respect what other mods need: when a mod needs another in a specific version or range (say exactly 1.5.4, or 1.5.x), updating that one stays inside it. The update offered is the newest version every such mod accepts (hover the update arrow to see why it isn't the newest), or none, with a pin mark saying which mod keeps it there. Update all follows the same rule.
- Fixing "needs version X" problems in the pre-launch check now tries the versions whose names match the needed range first, so an older version far down the list is found instead of giving up after the newest few.
- Adding a missing mod that another mod needs in a specific version or range installs a version inside it, not just the newest.

## 2026-11-11
- Packs have a details page like mods: click a resource pack's, data pack's or shader pack's name (or Detailsâ€¦ in its right-click menu). Overview with its description, on/off (or use this shader), update, share, delete, the file, version, pack format, author, license and downloads, its links and its full Modrinth description; a Gallery; and Versions with changelogs, where any version can be switched to (the old file goes to the Recycle Bin, and the pack stays on, or the shader in use, with its settings). Packs Modrinth doesn't know show what the pack says about itself.
- Search by author: type @ and a name in the search bar (for example @CaptTatsu) and press Enter to see everything they've made, mods, resource packs, data packs and shader packs, on Modrinth and CurseForge. Capitals don't matter. Searching for words that are exactly an author's name offers a link to their page too.
- Authors: click an author's name (on a search result, in a result's preview, or in a mod's Details) to see everything of theirs that fits this instance, with switches for their mods, resource packs, data packs and shader packs, a link to their Modrinth profile, and "Show everyone's" to go back. Install straight from there.
- Shared â€º Memory: how much memory (RAM) the game gets, set once for every instance ticked there (the launcher's own setting). Unticking an instance keeps its current amount as its own.
- Descriptions: each mod's row says what it does in one line under its name (Modrinth's or CurseForge's summary, or the jar's own description for mods neither site knows), with the whole text on hover. Switch it off under Settings â€º Mod List â€º Show.
- A jar's own description now shows in Details too, line breaks and all. Most mods write theirs over several lines, and those used to be skipped.
- Move to another instance: right-click mods (or use Move toâ€¦ in the selection bar) and pick the instance they go to from a list, without opening it. Move or Copy; tags and on/off come along, mods already there are skipped, and it says which ones won't load in that instance's Minecraft version or loader, or which mods left behind still need them.

## 2026-11-10
- Remote access: a paired phone stays paired when the page is opened from a link in another app (it used to ask for a code again), and each visit renews the pairing for another year. A phone paired before this change is picked up again automatically (the pairing page reopens itself once so its old cookie comes along). The pairing page also says what to check when a device that was paired before is asked again.

## 2026-11-09
- Changelog under Settings, and a "What's new" note the first time the app opens after an update.
- Tag menu: ticking a tag no longer scrolls the list; ticked tags move to the top only the next time the menu opens.
- Remote access: use the app from a phone or another computer on your home network, or from anywhere through a private VPN such as Tailscale. Off until switched on in Settings; each device is paired once with a code shown on the PC.
- Phones: the section tabs in one row you swipe, side panels start folded, finger-sized menus, hold a row for its menu, and nothing wider than the screen.
- Dropping files on the window refreshes the list again afterwards.
- Phones, made for a tall touch screen: the section tabs sit in a bar along the bottom (Mods, Packs, Configs, Server, and More for the rest), menus, pickers and dialogs come up from the bottom with big rows and full-width buttons, the title gives way to the list, switches, buttons and checkboxes are larger, and the selection bar is two short lines. Keyboard hints and Quit are left off phones; a tap beside a menu just closes it.
- Shared â†’ Game settings: every game setting in one place, grouped like the game's own menus (video, sound, controls, chat, accessibility, skin, language, online and more), with sliders, switches and lists, a search box and a reset to the game's default on each. Mods' own settings in options.txt (their sound volumes and switches) are there too. Saving writes them to every instance that shares its game settings.
- Game settings also has the video pages mods add to the game's own menu: Sodium (quality, performance, advanced), Sodium Extra, More Culling and Iris's shader options, saved into those mods' own config files in each sharing instance.
- Configs: every setting is laid out like Game settings, in folding boxes per section, with sliders where a mod gives a range, a reset to the mod's default on each, and the same save bar. Opening the app straight onto Configs shows the file list again.
- Server â€º Settings in the same style: every line of server.properties named and grouped (joining & access, gameplay, world, performance, resource pack, remote control), with switches, sliders, lists, search and resets, plus memory, restarts and backups in their own sections.
- One look for every settings page: Settings, the Shared tab's lists (switches instead of ticks), New instance and instance settings, Create server, a mod's update and pin options, and Server â€º Mods & Configs use the same boxes and rows.
- Tabs with two words are in title case (Key Binds, Resource Packs, Game Settings, Mods & Configsâ€¦).
- More looks: Copper, Prismarine and Cherry accents; a shade for the dark theme (Charcoal, Deepslate, Midnight, Spruce, Black) and for the light one (Snow, Birch, Stone); glass panels; a choice of font; high contrast; and Ocean and Cherry Grove quick looks.
- Text sizes above 120% save again.
- Look settings show a preview of every choice: theme, shades, tags, text size, background, how strongly your picture shows, corners, panels, font, contrast, row spacing, animation, pixel font, rows, row buttons and tags per row are cards you can compare side by side, and Mod List â€º Show has a sample row that follows the columns you pick.
- Smoother: folding sections open and close instead of snapping, right-click menus ease in, menus and dialogs slide up on a phone, save bars rise in, buttons and cards answer a press, ticks pop in, highlights fade and the tab underline grows in. All quick, and all off with Animation â€º Reduce.
- On a phone, opening a menu, picker or dialog no longer pops up the keyboard; it comes up when you tap into a text box.
- On a phone, the app no longer zooms out: the Server tab's row of tabs, a long shared pack name, or a long "what the app is doing" label in the header (while Features loads, updates are checkedâ€¦) could make the page wider than the screen. Tapping a text box no longer zooms an iPhone in either.
- Phone and desktop layout pass: sub-tabs (Shared, Packs, Features, Server) are one row you swipe on a phone, a list's "N of M shown" sits top right, search boxes drop the "/" hint on touch screens, small buttons and sort headers are finger-sized, and Cleanup's bar matches the save bars.
- Settings on a phone: the sections in one row you swipe, quick looks filling the width, and rows of buttons (like the shades) under their name instead of squeezing it.
- Selecting no longer nudges anything: the list stays exactly where it is, and every selection bar keeps its height (its buttons wait greyed out until something is picked).

## 2026-11-08
- Shared tab: mods, resource packs, shader packs and data packs kept once and copied into every ticked instance; game settings, configs and Java arguments shared per instance from the same tab.
- Shared tab: Add mods / Add packs searches Modrinth and CurseForge and installs straight into Shared, dependencies included.
- Shader settings follow their shader pack across instances; the newest copy wins.
- The old linked pack folders are converted to real folders in each instance, and their packs move into Shared.
- Every instance gets its own tab, with its mods managed like the main list.
- Copy, cut and paste mods and packs between instances.
- Packs: on/off switches, Copy / Cut / Paste, Share, Show in Shared and Open on Modrinth in the right-click menu.
- Brighter, more saturated colours; each tag keeps the same colour from one start to the next.
- Clearer wording throughout: Dependencies and Dependants, "None selected", shorter hints.
- A calmer look: flat buttons, normal-case tabs and labels, softer corners. The pixel font stays on the title, PLAY and dialog titles.
- Settings: six sections listed down the left, one-line descriptions, and the list columns in one "Show" row.
- Layout and consistency pass across every tab.

## 2026-11-07
- Fabric toggle in Add mods, with Sinytra Connector installed automatically.
- Search boxes for tags, including in the right-click menu's tag list.
- The first page of every search is fetched in the background, so results show at once.
- The window scales per screen and with Text size.

## 2026-10-29
- New app icon: the chiseled bookshelf's front face.

## 2026-10-26
- Items, Recipes and Key binds pages.
- Features lists every mob, including ones that only spawn in structures or from code.

## 2026-10-25
- Features tab: structures, mobs, biomes and ores the mods add, with switches to turn them off and links to the mods' config settings.
- The mod list's tools on the other lists too.
- Tag menu: the selected mods' tags come first.
- Clicking off the mods clears the selection; a selected mod stays shown until it's deselected.

## 2026-10-21
- Pre-launch check reads what bundled mods require; guarded optional code no longer counts as a missing mod.

## 2026-10-18
- Server: mods kept on the server, a "Sync with game" button, and Add mods for the server.
- Crash reader offers to fix missing mods and only looks at the same launch.
- Edit a mod's configs right in its details window.
- A mod's note shows when the cursor rests on its row.
- Pre-launch check stops treating optional mods as required.

## 2026-10-17
- Deep pre-launch check, and a crash reader that finds the real report and weighs the evidence.
- The launcher stays out of sight; the app follows the game instead.

## 2026-10-16
- Config editor: every mod's settings as a page.
- Automatic config syncing between instances, and from the game to the server.
- New jars get their sides and library tags automatically.
- Search previews in the app, a Versions tab with changelogs, and installing a chosen version.
- Search and install packs from CurseForge too.
- Packs: selection boxes and bulk actions, like the mod list.

## 2026-10-15
- Server page makeover: header bar, Mods & configs, Players and Backups tabs.
- Turning a mod on also turns on what it depends on.
- Mods and Libraries keep their own search and filters.

## 2026-10-14
- The game's pixel font for the title, PLAY and headings.
- Modrinth and CurseForge as tabs in the title bar, with ads blocked.
- Two-row toolbar: filters and sort on top, the selection and its tools below.
- Look options: list columns, tag colours, start page, background picture and your own user.css.
- A much faster mod list, instant switches and faster combined search.
- Updates are only checked with the Check for updates button.

## 2026-10-13
- CurseForge: recognise, update, search and install mods (needs your own API key).
- Settings page and one search list for both sites.
- Pre-launch check with Install it / Add all missing and version fixes.
- Detect reads the jars' code and contents to work out client and server sides.
- Modpack export and import (.mrpack and CurseForge zip).
- On/off presets, compare with another folder, drag and drop, command palette and shortcut sheet.
- World backups, scheduled server restarts and backups.
- Crash reader names the mods a crash points at.
- "What changed" on opening, search filters and a dependency tree.

## 2026-10-12
- Libraries tab: library-tagged mods move out of the Mods list.
- Gallery tab in the mod preview.

## 2026-10-11
- Packs section: resource packs, shader packs and data packs, with Iris and Paxi installed when needed.
- Shared settings between instances, version and loader switching.
- Create a server and switch between servers.
- Detect client/server sides, sort and filter by side.
- Mod icons, clickable tags and sides on rows.
- Tags from another tool's .mod-tags.json are shown live and never written to.

## 2026-10-10
- First version: the mod list with on/off switches and tags, a launcher-style look, the instance picker and instance management.
