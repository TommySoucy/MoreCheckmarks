# MoreCheckmarks v4.2.2 for SPT 5.0

Checkmarks and tooltips on the items you need for quests, the hideout, your wishlist, crafts and barters.

The checkmark answers one question first: do you need this item now, or later? The details are one key away.

![Checkmarks in the stash, style "When you need it"](Client/hub/example0.png)

---

## Checkmarks

| Mark | Meaning | Default colour |
|---|---|---|
| Solid amber | Needed now | `#FFB52E` |
| Amber outline | Would do for a current quest that takes any of several items | `#FFB52E` |
| Solid blue | On your wishlist | `#4FC3FF` |
| Grey outline | Needed later | `#93A3B1` |
| Green outline | Needed, and you have enough | `#5FD35F` |
| White outline | Found in raid, not needed | `#E8E8E8` |
| Magenta outline | Used only in barters (switched off by default) | `#FF00FF` |
| Cyan outline | Used only in crafts (switched off by default) | `#00FFFF` |

An item with several uses shows one mark. The order is: needed now, would do, wishlist, needed later, enough, barter, craft, found in raid. The setting "Which wins" can put the wishlist first.

**Now and later**

- **Now:** quests you have accepted or can accept from a trader you have unlocked, and the next level of a hideout area once its other requirements (areas, traders, skills) are met.
- **Later:** quests that are still locked, and all other hideout levels.
- Finished quests, built hideout levels and levels under construction do not count.

**What you have** is your stash plus what you carry. In a Scav raid the needs are still your PMC's: the stash line includes the gear your PMC left at home, and "ON YOU" is what the Scav carries.

Roubles, dollars and euros never get a checkmark. You can still see their uses with the details key.

On the upgrade screen of a hideout area, a checkmark on a required item is the game's own: that item must be found in raid.

Special quest items, and weapons that fit a weapon assembly quest you have accepted, are marked as needed now.

### "Why, then when"

This second style colours by the use instead: quests yellow (`#FFD83D`), hideout red (`#FF6F61`). Solid is now, outline is later. The other marks stay as above. If both need an item at the same time, the quest colour wins unless you set "Which wins" to "Hideout first".

![Checkmarks in the stash, style "Why, then when"](Client/hub/example1.png)

### Loose loot

In a raid, the name of a loose item is drawn in the colour of its checkmark.

![The name of loose bolts in the colour of their checkmark](Client/hub/example4.png)

---

## Tooltips

Put the mouse on an item to see how many you are missing, or how many you have extra. No key needed.

![The number under the name of an item](Client/hub/example8.png)

| Line | Meaning |
|---|---|
| "3 missing" | Quests or hideout levels you can do now need 3 more |
| "3 missing for later" | You have enough for now, but not for later |
| "2 extra" | You have 2 more than all quests and hideout levels need, now and later |
| "You have enough" | You have exactly what they need |

When some of the missing ones must be found in raid, the line says so. Items that no quest or hideout level needs show only their name, and so do roubles, dollars and euros.

Put the mouse on a checkmark to see what the number is about: what is short now, what is missing later, what you have, and how many other uses there are.

![The short tooltip](Client/hub/example2.png)

Hold the **details key** (Left Alt by default) for the detailed tooltip: quests and hideout levels with their amounts, crafts and barters. Each section shows up to 8 entries, then "+N more".

![The detailed tooltip](Client/hub/example3.png)

A mark looks paler on a cell the game highlights, as on the bolts under the mouse in these two pictures.

The details key works on any item, with or without a checkmark: hold it while the mouse is on the item, and the list appears under the item's name. An item with no uses, or one that is not searched yet, shows nothing extra.

- The big number is what is missing. The amounts in the lists are what each quest or level needs, whatever you have. What you already handed in is taken off.
- "Any of several items" lists quests that accept this item or others. Their amounts are not added to Now or Later, and do not count for "missing" or "extra". While you have enough for the rest but such a quest is still open, the tooltip of the checkmark says that the item would do for it.
- Crafts and barters do not count for "missing" or "extra" either.
- "3 quests away" after a quest means that only other quests stand in the way, and how many.
- Story quests without a name are shown as "Main story", other nameless quests as "Hidden quest".

---

## Item page

Everything about one item on a page of its own. Put the mouse on an item and press **J**, or right-click it and choose **Details**. It works in the stash, in containers, on you, at traders and in a raid.

![The page of an item](Client/hub/example5.png)

The top says whether to keep the item, how many you have, and how far that gets you. Below are four tabs:

- **Needed for:** every quest and hideout level, now and later, with what stands in its way. "Show the quests before it" opens the chain of quests that leads there.
- **Crafts** and **Barters:** what goes in and what comes out, with how much of it you have. What you cannot use yet is dimmed and says why. Long lists have filters.
- **How to get it:** traders who sell it, crafts, barters and quest rewards. Flea market prices and places in raids are not listed.

![Crafts on the page of an item](Client/hub/example6.png)

![The quests before a quest](Client/hub/example7.png)

Click any item to open its page. The names at the top lead back, and so do Backspace and the back button of the mouse. Esc or J closes the page.

- The page always shows later needs, and all uses, whatever the settings for checkmarks and tooltips are.
- "Needs 3 more quests for Mechanic": many quests open after enough other quests of the same trader, no matter which.
- An item you have not examined yet has no page.
- Weapon assembly quests are not listed. When an accepted one asks for the weapon you look at, the top says so.
- Barters for dogtags show how many are needed, not how many of yours have the level for it.

---

## Settings (F12)

Changes apply at once, also to checkmarks already on screen.

| Setting | Values (default first) | What it does |
|---|---|---|
| **1. Look** | | |
| Checkmarks show | When you need it / Why, then when | Colour by now or later, or by quest or hideout |
| Tooltip | Clean / Detailed | "Detailed" shows the detailed tooltip on a checkmark without the key |
| Details key | Left Alt | Hold it to see the detailed tooltip of an item |
| Item page key | J | Opens the page of the item under the mouse, and closes it |
| **2. What counts** | | |
| Look ahead | Now and later / Now only | "Now only" leaves out later quests and hideout levels, crafts above the level of your hideout area and barters above your loyalty level |
| Found in raid | Follow each need / Ignore | "Follow each need" counts only found-in-raid items where a need asks for them. "Ignore" counts every copy |
| **3. Uses** | | |
| Quests | Checkmark + tooltip / Tooltip only / Off | |
| Hideout | Checkmark + tooltip / Tooltip only / Off | |
| Wishlist | Checkmark + tooltip / Tooltip only / Off | Only items you added yourself |
| Crafts | Tooltip only / Checkmark + tooltip / Off | |
| Barters | Tooltip only / Checkmark + tooltip / Off | |

**Tooltip only** means the use gives no checkmark. It is still listed in the tooltip of an item that has a checkmark for another reason. On any other item, hold the details key to see it. Quests and hideout levels also still count for the number under the item's name.

With **Quests** set to "Off" or "Tooltip only", the game's own checkmark on special quest items and on weapons that fit a quest is hidden too.

### Advanced

Tick "Advanced settings" in the F12 menu to see these.

| Setting | Values (default first) | What it does |
|---|---|---|
| Which wins | Quests first / Hideout first / Wishlist first | Which use decides the checkmark of an item with several |
| Now colour | `#FFB52E` | Needed now in "When you need it", and the "would do" outline in both styles |
| Later colour | `#93A3B1` | "When you need it" only |
| Enough colour | `#5FD35F` | |
| Wishlist colour | `#4FC3FF` | |
| Quest colour | `#FFD83D` | "Why, then when" only |
| Hideout colour | `#FF6F61` | "Why, then when" only |
| Craft colour | `#00FFFF` | |
| Barter colour | `#FF00FF` | |
| Found in raid colour | `#E8E8E8` | |
| Debug log | Off / On | Writes what the mod does to the BepInEx log, to help find a problem |

---

## Server settings (`config.json`)

The server half creates this file with its defaults when the server first starts:

`SPT_Runtime/user/mods/MoreCheckmarksBackend/config.json`

| Setting | Default | What it does |
|---|---|---|
| `hideInactiveEventQuests` | `true` | Ignore event quests (Christmas, Halloween and so on) while their event is not running |
| `excludedQuestIds` | `[]` | Quest IDs to ignore completely, for quests you never do |

To find a quest ID, open `quest-id-reference.txt` in the same folder. The server rewrites it on every start, with a line `Quest Name [Trader] = questId` for each quest that has a name.

```json
{
  "hideInactiveEventQuests": true,
  "excludedQuestIds": ["5c0bd94186f7747a727f09b2"]
}
```

Restart the server after changing `config.json`.

Quests that are no longer in the game, quests of the other faction, Arena quests and quests above your prestige level are always left out.

---

## Installation

Needs **SPT 5.0.x**. The mod has two halves, a plugin and a server mod. Install both.

1. Download the zip and extract it over your SPT folder.
2. You should end up with:
   - `BepInEx/plugins/MoreCheckmarks/MoreCheckmarks.dll`
   - `SPT_Runtime/user/mods/MoreCheckmarksBackend/MoreCheckmarksBackend.dll`
   - `SPT_Runtime/user/mods/MoreCheckmarksBackend/MoreCheckmarksBackend.deps.json`
   - `SPT_Runtime/user/mods/MoreCheckmarksBackend/quest-id-reference.txt`

If the server half is missing, accepted quests and the hideout still work, but later quests, crafts and barters are missing, also on the item page, and the mod logs an error.

---

## Known limitations

- After switching the game language during a raid, some names stay in the old language until you are back in the main menu.
- The mod's own words are in English only. Quest, item and trader names follow the game language.

---

## Credits

Original mod by **TommySoucy**. SPT 4.0 port and new features by TommySoucy & Bewa.

---

## Changelog

### v4.2.2

- Quests that are no longer in the game, such as The Blood of War - Part 2, no longer count. SPT still has them in its data, but never offers them.

### v4.2.1

- Quests of traders you have not unlocked yet now count as later. Before, they were marked as needed now, also with "Now only".
- The upgrade screen of a hideout area shows the game's own checkmarks again, so you can see which items must be found in raid.

### v4.2.0

- The tooltip now starts with how many you are missing, or how many you have extra, in big coloured text.
- New: that number is also under the name of every item a quest or hideout level needs, without a key.
- The detailed tooltip has its amounts lined up on the right.

### v4.1.1

- The server half now has the same mod ID as the plugin and the mod site. Nothing changes in the game.

### v4.1.0

- New: the item page. Press J on an item, or choose "Details" in its menu, to see everything it is needed for, its crafts and barters, and how to get it.

### v4.0.0

**Requires SPT 5.0.x.** It does not run on SPT 4.1, and there is no download for SPT 4.1. To build v3.0.0 for it yourself, use the [`4.1` branch](https://github.com/TommySoucy/MoreCheckmarks/tree/4.1).

- New checkmarks: solid for needed now, outline for needed later or enough. A second style colours by quest or hideout.
- New tooltips: a short summary by default, a detailed one while you hold the details key, on any item.
- Amber outline for items that would do for a quest that takes any of several. Their amounts are no longer added to each item.
- In a raid the name of loose loot is coloured, no longer "Take".
- Checkmarks on screen update when your items, quests or hideout change.
- New, shorter F12 settings. **Your old F12 settings do not carry over.**
- Crafts and barters now give no checkmark by default. Their uses are "Tooltip only": you see them with the details key.
- The server settings in `config.json` work as before.

### v3.0.0

**Requires SPT 4.1.x.** This is a major version bump because the compatibility break is hard in both
directions: v3.0.0 will not run on SPT 4.0, and v2.3.0 will not run on SPT 4.1. Stay on v2.3.0 if you
are still on SPT 4.0.

Player-facing:

- Updated for **SPT 4.1.x**, preserving existing settings and checkmark rules.
- Refresh checkmark counts when hovering an inventory item, including stacks changed by splitting or moving items. The checkmark color on an item you haven't hovered may still lag until you hover it or reopen the inventory.
- The mod now checks the running SPT version at startup and refuses to patch, with a clear log line,
  outside 4.1.x. Previously a version mismatch produced wrong checkmarks instead of an error.
- Fixed the loose-loot "Take" colour coding, which would not have worked at all on 4.1.

Under the hood:

- Rebuilt against the 4.1 de-obfuscated `Assembly-CSharp`. Types the mod reads were renamed - the
  hideout singleton, the loose-loot interaction types, the quest and production types, and two
  `QuestItemViewPanel` tooltip fields - so v2.3.0 cannot work on 4.1 at all.
- The "Take" patch now names its argument types: the 4.1 method it hooks has 21 overloads, so without
  them the patch silently never attached.
- The server mod declared `SptVersion` as `~4.0.0`, which SPT 4.1's mod loader rejects outright. It now
  declares `~4.1.0`.
- SPT 4.1 renamed the server mod directory from `SPT/user/mods/` to `SPT_Runtime/user/mods/`; the
  packaged layout follows.

Build and packaging (contributors):

- Build release and debug archives from a clean staging directory containing only required distribution files, excluding old SPT 4.0 output and local configuration. Packaging fails if a required file is missing.
- Reference paths resolve relative to the SPT install instead of a hardcoded `C:\SPT`, overridable with
  `-p:SPTPath=<path>` or the `SPTPATH` environment variable.
- The client project is now SDK-style and globs its sources, so adding a file no longer means editing
  the `.csproj`.
- Each half takes its version from one place (`$(ModVersion)` client-side, `$(Version)` server-side).
- `dotnet build -c Release` now writes an installable `MoreCheckmarks-<version>.zip` to the repo root,
  laid out to extract straight over the SPT install root. `-c Debug` additionally deploys both halves
  into the local SPT install for testing.

### v2.3.0

- Stash tooltip counts are now live - moving an item updates the count on the next hover instead of needing a menu switch. Previously the count read a cached snapshot.
- Added an "ON YOU" tooltip line showing how many of an item you're carrying (equipment/pockets/secure container). Shown only when you have one or more on you; otherwise the tooltip is unchanged.
- Known limitation: in-raid, already-displayed checkmarks/counts don't refresh until you reopen the inventory (the newly looted item shows the right count, existing ones update on reopen). Out of raid is unaffected.

### v2.2.0

- The "Needed for area" tooltip count is now FIR-aware: when "Only Show Hideout Checkmark On FIR Items" is enabled, the possessed number reflects only your Found In Raid items instead of your total count.
- Clearer STASH tooltip wording - now reads "X found in raid / Y total" instead of "X/Y".
- Added "Show Quest Checkmarks" option (Quests section) - toggle quest checkmarks and the quest tooltip section on or off. Default on.
- Added "Show Hideout Checkmarks" option (Hideout section) - toggle hideout checkmarks and the "Needed for area" tooltip section on or off. Default on.
- Added "Only Show Hideout Checkmark On FIR Items" option (Hideout section) - hideout needs only drive the checkmark for Found In Raid items; non-FIR items get no hideout checkmark (other reasons still apply). Default on.
- Added "Only Show FiR-Required Quests" option (Quests section) - hides quest checkmarks for items whose quest doesn't require Found In Raid (e.g. Ragman's Hot Delivery). Default off, so existing behavior is unchanged unless enabled.
- Added server-side `config.json` with `hideInactiveEventQuests` (default on) to hide inactive seasonal/event quests, and `excludedQuestIds` to hide specific quests you never do. A `quest-id-reference.txt` lookup file is generated on server start to help find quest IDs for the exclusion list.

### V2.1.1
- Refactor codebase to improve maintainability.

### v2.1.0

- Fixed barter checkmarks not displaying (server was returning empty data)
- Added "Show Quest Checkmarks for Non-FIR Items" option in F12 menu (Quests section) - enables quest checkmarks on items that aren't found in raid, useful for SPT configurations that accept non-FIR items for quest turn-ins

### v2.0.0

- Full port to SPT 4.0
- Added F12 in-game configuration menu (replaces Config.json)
- Added quest prerequisite count display with color coding
- Added smart sorting of quests by prerequisite count
- Fixed quest filtering to properly include future quests
- Various bug fixes and improvements
