# Variant Group Editor

A Windows program that shows the block variant groups of your mods next to the game's
and keeps them up to date. Source in `tools/VariantGroupEditor`, checks in
`tools/VariantGroupCheck`.

## What it is for

A block variant group is the set of blocks you scroll through with the mouse wheel in the
build menu, like all the landing gear. A mod that wants its own blocks in a group of the
game has to bring its own copy of that group, and the game then uses the mod's copy in
place of its own: one group per name, the last one read wins. So when a game update adds
a block to the group, the mod's copy does not have it, and the new block drops out of
the group until the mod's file is edited.

The program finds those cases and adds the missing blocks, and it lets you tick, untick
and reorder the blocks of any group of a mod.

## Getting it

```
dotnet build tools/VariantGroupEditor -c Release
```

The result is one file, `tools/VariantGroupEditor/bin/Release/net48/VariantGroupEditor.exe`.
It needs nothing installed (it runs on the .NET Framework 4.8 that Windows 10 and 11
have) and can be put anywhere. Building needs the .NET SDK, and works on Linux and macOS
too.

## Using it

On first start it looks for the game through Steam and takes the game's own Mods folder
(`%AppData%\SpaceEngineers\Mods`). If the program sits in the folder that holds your
mods, it takes that folder too. **Mod folders...** adds others: a folder that holds mods,
or the folder of one mod. **Game folder...** sets the game's `Content` folder by hand.

The left side lists the mods and their groups. A group that lacks blocks of the game's
group of the same name is marked, with the number of blocks.

**Check all mods** is the after-an-update button: it lists every such group, and one
click adds the missing blocks to all that are ticked, each block where the game has it
in its own group.

Pick a group to see its blocks:

- A tick means the block is in the mod's group. The list is in the group's order.
- Blocks of the game's group that the mod's group lacks are shown in their place,
  highlighted and without a tick ("New in the game's group"). Tick them, or use
  **Add all new**.
- To keep a block of the game out for good, untick it or pick it and press **Leave out**.
  It then reads "Left out on purpose" and is not reported as new again.
- Blocks of the mod that are in none of its groups are offered at the end of the list.
- **Add block...** finds any other block of the game or the mod by name.
- The order is changed by dragging rows to their new place, or with **Move to top**,
  **Move up**, **Move down** and **Move to bottom**. All of them take every selected
  row (Ctrl or Shift with a click picks several); rows picked apart from each other
  come to lie together. The keys are Alt with the arrow keys, Home and End.
- The build menu (G) shows one block for the whole group, marked "Shown in the block
  list (G)" in the Note column. That is not always the block at the top: the game moves
  the first block of the list that exists as a large and a small block (two blocks with
  the same pair name) to the front, the large one first, and shows that. Only a group
  without any such block shows its first block. So a block of one size, like the game's
  Cargo Terminal, cannot be the one shown while a block of both sizes is in the group;
  which of the blocks of both sizes comes first in the list is what decides. When the
  top of the list is not the block shown, a line below the list says so.
- A block the game and the mod do not define is shown in red: the game skips it.

Pick a mod itself to give it a new group: a copy of one of the game's groups, to put
the mod's blocks into, or a group of its own.

**Delete group...** at the upper right of a group's page takes the group out of the
mod's file, after asking and after saving a copy of the file. Deleting a group that
replaced one of the game's gives the game's own group back.

**Save** writes the file. The game reads it the next time a world is loaded.

Start it with `--check` (in a shortcut) to open "Check all mods" at once.

## What it writes

- Only the block list of the group you changed. The rest of the file stays as it is,
  byte for byte: comments, blank lines, indents, line ends, encoding. A deleted group
  goes with its own lines and nothing else, and the list of groups stays, also when
  it is empty then.
- A block left out on purpose is noted in the mod's file as a comment inside the group,
  `<!-- Left out on purpose: LandingGear/LargeBlockMagneticPlate -->`, so the note
  travels with the mod and the game does not see it.
- Before each save the file as it was is copied to
  `%AppData%\VariantGroupEditor\Backups\<mod>\<date and time> <file>`. **Backups** opens
  that folder. The copy is kept outside the mod on purpose: inside it, it would go to
  the Workshop with the mod.
- Nothing is written when the file changed on disk since it was read, or when the
  changed text would not read back as the blocks that were asked for.

## How it is built

`Core/` has no window in it:

- `SbcDocument` finds the groups in a file's text and changes them in the text.
- `GroupCompare` says what is missing and where it goes. `Checker` does that for all mods.
- `GroupSheet` is the block list of the window: its rows, and what a tick, a move or a
  button does.
- `BlockCatalog`, `GameData`, `ModData` read block definitions, texts and folders.
- `Saver` makes the backup, checks and writes.

`Ui/` only shows and asks. `dotnet run --project tools/VariantGroupCheck` runs the
checks of `Core/`, and with `-- real <Content folder> [<mods folder>]` it also tries
every group of the game's real file.

The window has been run under Mono on Linux, where the clicks were tried with a copy of
a real mod. It is plain Windows Forms, so it should look and work the same on Windows,
but that is where it has to prove itself.
