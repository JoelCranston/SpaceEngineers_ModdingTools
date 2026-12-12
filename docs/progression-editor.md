# Progression Editor

A Windows program that gives the blocks of your mods a place in the game's progression.
Source in `tools/ProgressionEditor`, checks in `tools/ProgressionCheck`. It looks and
works like the [Variant Group Editor](variant-group-editor.md) and uses that program's
code for reading mods.

## What it is for

In a survival world with progression switched on, most blocks are locked at first. A
block is unlocked when the player builds, by hand, a block of a certain kind: a Basic
Assembler unlocks the batteries, a battery unlocks the beacons, and so on. The
Progression tab of the G screen shows that tree.

A mod's blocks are only part of this when the mod says so in its files, and many mods do
not. Their blocks are then available from the first minute, next to the game's blocks
of the same kind that still have to be earned.

The game keeps two lists for it:

- **Research blocks**: for a block, the groups that unlock it.
- **Research groups**: for a group, its blocks. Building any one of them unlocks every
  block that names the group. The game's groups have numbers for names (`0`, `22`, ...),
  so the program calls a group by its blocks: "Group 22: Battery, Small Battery and 3
  more".

The program shows a mod's blocks with what unlocks each, proposes what the game's own
blocks of the same kind have, and writes the entries into the mod.

## Getting it

```
dotnet build tools/ProgressionEditor -c Release
```

The result is one file, `tools/ProgressionEditor/bin/Release/net48/ProgressionEditor.exe`.
It needs nothing installed (it runs on the .NET Framework 4.8 that Windows 10 and 11
have) and can be put anywhere. Building needs the .NET SDK, and works on Linux and macOS
too.

## Using it

On first start it takes the game folder and the mod folders the Variant Group Editor
knows, or else looks for the game through Steam and takes the game's own Mods folder
(`%AppData%\SpaceEngineers\Mods`). **Mod folders...** adds others: a folder that holds
mods, or the folder of one mod. **Game folder...** sets the game's `Content` folder by
hand.

**Mods from the Workshop are shown and never changed.** Steam writes over them. They
are grey in the list, marked "(Workshop)". To change one, copy it into your Mods folder.

The left side lists the mods. A mod with blocks that have no progression, where the
game's blocks of their kind have it, is marked with their number ("61 without"). Below
a mod are its research groups, if it has any.

Pick a mod to see its blocks:

- A tick means the block has to be unlocked. "Unlocked by building" names the groups:
  one block of one of them is enough.
- A marked row has no progression, and the column shows what is suggested for it. Tick
  the row to take the suggestion, or press **Use suggestions** to take all of them.
- To choose yourself, select rows (Ctrl or Shift with a click picks several) and press
  **Unlocked by...**. It lists the groups in the order of the game's progression tree,
  with what comes before each and how many blocks it unlocks. Tick one or more. Select
  a line to see below it the blocks that are in the group and the blocks it unlocks,
  with a **Find** box to look for a block in them.
- The line below the list says what the game's blocks of the selected block's type
  have: "The game's 20 CargoContainer blocks: 12 are always available as starting
  blocks of Group 24 (...). 8 need Group 5 (...)." **Game's blocks of this type...**
  lists them.
- **Always available** takes the tick away. For a marked row that is a decision: the
  row then reads "Always available on purpose" and is not reported again.
- A tick on a row without a suggestion takes what those of the game's blocks of its kind
  have that need unlocking, or what you picked last, or asks.
- Grey rows at the end are entries the mod has for blocks that are neither its own nor
  the game's. They may be meant for another mod's blocks. The game skips an entry
  without a block.
- A red row names a group that does not work: one that does not exist or has no blocks
  (the game skips it), or one none of whose blocks exist (the block could then never be
  unlocked).

**Save** writes the mod's files. The game reads them the next time a world is loaded.

### What is suggested

A block is compared with the game's blocks of the same type (`CargoContainer`, `Thrust`,
...): what most of them have is suggested. If the block is in one of the mod's variant
groups together with blocks of the game, those go first.

Not counted are blocks players cannot build, and the blocks the game's progression
starts with. The basic cargo containers need no unlocking because building one is what
unlocks the conveyors, and a mod's container is not in that position. Where a type has
no other blocks (landing gear, solar panels), the suggestion is "always available".

Tried on real mods: for TSOEnclosedBlocks the suggestion is what the author wrote for
all 36 of its own blocks that have progression, and "always available" for the 8
survival kits the author left without.

### Looking things up in the game's progression

**The game's progression**, the last line on the left, changes nothing. It is there to
see where the game's own blocks stand:

- The line itself lists every block of the game with what unlocks it ("Unlocked by
  building") and, for a block that is in a group, what building it unlocks.
- Below it are the game's groups, each under the group that comes before it. A group's
  page has the blocks that are in it, and the blocks it unlocks.
- **Find** takes part of a name, a type or a subtype. Several words all have to fit.
  `group 5` finds the blocks group 5 unlocks and the blocks that are in it, `always`
  the blocks that need no unlocking, and `starting` the ones the progression starts
  with (in a group, no entry of their own).

So "are the game's other cargo containers in group 5?" is `cargo` in the Find box: the
lockers, weapon racks and lab cabinets are unlocked by group 5, and the plain containers
are the starting blocks of group 24.

### Research groups

A mod needs groups of its own only for two things. **Add group...** on a mod's page
makes either:

- **A group of the mod's own**, for progression inside the mod: tick the mod's blocks
  into it, then name it under "Unlocked by..." for other blocks. "Build the small
  reactor of this mod to unlock the large one."
- **A copy of a group of the game**, to tick the mod's blocks into: building one of them
  then counts like building one of the game's. The mod's copy replaces the game's
  group (one group per name, the mod's wins), so it has to follow the game's updates.

Pick a group to see its blocks. It works like a group in the Variant Group Editor: a
tick means the block is in the group, blocks of the game's group that the mod's lacks
are highlighted ("New in the game's group") with **Add all new**, a block of the game
without a tick reads "Left out on purpose", the mod's blocks that are in no group are
offered at the end, and **Add block...** finds any other block. **Delete group...**
takes the group out of the mod.

### Check all mods

Lists, for all mods but those from the Workshop, the blocks without progression that
have a suggestion, and the groups that lack blocks of the game's group. One click gives
the ticked ones their suggestion and adds the missing blocks.

Start the program with `--check` (in a shortcut) to open it at once.

## What it writes

- A new entry goes to the end of the mod's list of research blocks, written like the
  entries that are there (indent, line ends). A mod without such a list gets the file
  `Data\ResearchBlocks.sbc`, and its first group goes into `Data\ResearchGroups.sbc`.
- A changed entry or group only has its list changed. The rest of the file stays as it
  is, byte for byte: comments, blank lines, indents, line ends, encoding.
- A block left without progression on purpose is noted as a comment in the list of
  research blocks, `<!-- Always available on purpose: CargoContainer/MyContainer -->`.
  A block of the game left out of a group is a comment in the group,
  `<!-- Left out on purpose: BatteryBlock/SmallBlockBatteryBlock -->`. So the notes
  travel with the mod, and the game does not see them.
- Before each save every file that changes is copied to
  `%AppData%\ProgressionEditor\Backups\<mod>\<date and time> <file>`. **Backups** opens
  that folder. The copy is kept outside the mod on purpose: inside it, it would go to
  the Workshop with the mod.
- Nothing is written when a file changed on disk since it was read, or when the changed
  text would not read back as what was asked for.
- A mod below Steam's Workshop folder (`steamapps\workshop`) is never written.

## How it is built

`Core/` has no window in it:

- `ResearchDocument` finds the research blocks and groups in a file's text and changes
  them in the text.
- `Research.cs`: `GameResearch` (the game's progression), `ModResearch` (a mod's files),
  `World` (both together, as the game would see them with that one mod: names of
  groups, the tree, what a group unlocks) and `Suggest`.
- `Browse` is for looking things up: a block's row (`LookRow`), a group's blocks and
  what it unlocks, the Find box (`Fits`), and what the game's blocks of a type have
  (`Kind`, `KindText`).
- `ProgressionSheet` is a mod's page: its rows, and what a tick or a button does.
  `MemberSheet` is a group's page. `ResearchChecker` is "Check all mods".
- `ProgressionSaver` makes the backups, checks and writes.
- `EditorSettings` is what the program remembers.

Block ids, block definitions, texts, folders and the helpers for text files are the
Variant Group Editor's (`tools/VariantGroupEditor/Core`), compiled into this program from
where they are.

`Ui/` only shows and asks. `dotnet run --project tools/ProgressionCheck` runs the
checks of `Core/`, and with `-- real <Content folder> [<mods folder>]` it also changes
and restores every entry and group of the game's real files and of the mods', and
saves every suggestion into a copy of each mod.

The window has been run under Mono on Linux, where the clicks were tried with copies of
three real mods. Both versions, the first one and the one with the lists for looking
things up, have also been run on Windows. Nothing here runs the
game: that a block is locked and unlocked as written has to be seen in a survival world
with progression on.

Possible later: a Find box for a mod's own block list, and the name of a Workshop mod in
place of its number.
