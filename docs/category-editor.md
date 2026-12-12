# Category Editor

A Windows program that shows the game's build menu (G) the way the game puts it together
from its own block categories and the mods', and moves, renames, makes and deletes the
categories of your own mods. Source in `tools/CategoryEditor`, checks in
`tools/CategoryCheck`. It looks and works like the Variant Group Editor
(`docs/variant-group-editor.md`) and shares code with it.

## What it is for

The list at the left of the build menu ("Large Blocks", "Logistics", "Signal", ...) is
made of block categories. The game has its own, and every mod can add its blocks to one
of them or bring categories of its own. With many mods the list grows in an order nobody
chose, because the game sorts it by a name inside the files that players never see.

The program shows that list as the game makes it, for all your local mods together or
for one of your worlds with all its mods, and says for each line where it comes from.
A category of one of your own mods can be put elsewhere in the list, given another text,
merged into another category or deleted, and you can make new categories and say which
blocks are in them.

**Only mods in your own mod folders are changed.** The game's files are never written,
and neither are Workshop mods: Steam writes over those. They are shown, greyed out
where it matters, so the menu is complete. To change a Workshop mod's categories, copy
the mod into your Mods folder first and use that copy in your world.

## Getting it

```
dotnet build tools/CategoryEditor -c Release
```

The result is one file, `tools/CategoryEditor/bin/Release/net48/CategoryEditor.exe`.
It needs nothing installed (it runs on the .NET Framework 4.8 that Windows 10 and 11
have) and can be put anywhere. Building needs the .NET SDK, and works on Linux and macOS
too.

## Using it

On first start it takes the game folder and the mod folders from the Variant Group
Editor when that was used before. Otherwise it looks for the game through Steam and
takes the game's own Mods folder (`%AppData%\SpaceEngineers\Mods`). **Mod folders...**
adds others: a folder that holds mods, or the folder of one mod. **Game folder...** sets
the game's `Content` folder by hand.

**Menu of:** at the upper left picks what is shown:

- **A world**: the game's categories and those of the world's mods, in the order the
  world loads them. This is the menu as you see it in that world. The worlds come from
  `%AppData%\SpaceEngineers\Saves`, the one saved last first. A local mod is looked for
  by its name in your mod folders, a Workshop mod by its number in Steam's Workshop
  folder next to the game. On first start the world saved last is shown.
- **All local mods**: the game's categories and every mod of your mod folders, whatever
  world they are used in.

The left side is the menu, top to bottom as in the game:

- **Bold** lines are categories of your own mods. Those can be changed.
- Grey lines are categories the game does not list in this menu: the two that only a
  ship's toolbar menu has, voxel hands, and any category without blocks. The Note column
  says why.
- "From" names the game or the mod. "Game + 3 mods" is a category of the game that three
  mods add blocks to.
- A line that was changed and not saved yet is highlighted.
- The first line ("Home" in today's game) is the menu's own and no category. Picking it
  shows what the view is made of, mods that are not on this computer and files the game
  cannot read.

Pick a line to see the category at the right: where it comes from, its name in the
files, the files, and its blocks with the mod that lists each.

For a category of your own mods:

- The **File** list on a category's page names every file the category comes from, the
  game's first, then the mods' in the order the game reads them. Double-click a row (or
  Enter) to show the file in its folder, Ctrl+C to copy its path, right-click for both
  and for opening the file. A packed Workshop mod is shown as its one file.
- **Move** it by dragging its line to a new place, or with **Move to top**, **Move up**,
  **Move down** and **Move to bottom** (Alt with the arrow keys, Home and End). See
  "How a move works" below.
- **Rename...** (F2) changes the text the menu shows.
- **Indent** / **Remove indent** makes the category a sub-category or a plain one. The
  game has no real sub-categories: a line is indented because its text starts with three
  blanks, and it sits under its "heading" only because its name sorts behind it. So an
  indent is three blanks in front of the text, nothing more, and what a category lists
  does not depend on it (the game's "Character Items" lists no emotes, though "Emotes"
  stands indented below it). To put a category under a heading, move it there and indent
  it. A new category starts out indented when it is made among indented lines.
- **Merge into...** puts its blocks into another category, of the game or of any mod,
  and the category is gone from the menu.
- **Delete category...** (Del) takes it out of the mod. Its blocks stay in the game and
  in the other categories that list them.
- **Add blocks...** finds blocks of the game and of the shown mods by name, subtype or
  mod. **Remove blocks** (Del in the block list) takes the selected ones out.

## Blocks

The block list on the right works for every category, the game's and Workshop mods' too.

- **Sorting.** Click a column's head to sort by it, click again for the other way round.
  `#` is the place the game gives the block when you click the category in the game. The
  game does not go by the order a category lists its blocks in: it shows them in the order
  they were loaded (the game's block files, then the mods in the world's mod list order,
  each file top to bottom), names that have a large block first, then the ones with only
  a small block. A large and a small block of one name share a place and a number.
- **Add blocks...** and **Remove blocks** also work on a category of the game or of a
  Workshop mod. Nothing of theirs is changed: your mod gets a category of the same name,
  which is how the game lets a mod add to a category. Only lines of your own mods can be
  removed again, and a mod's share goes when its last block is taken out.
- **Copy blocks to...** adds the selected blocks to another category and leaves them
  where they are, for example blocks of "Power" that should be in "Non-Armor Blocks" too.
- **New category from blocks...** makes a category from the selected blocks.
- **Where a block's line is written.** A block of one of your own mods is always listed in
  that mod, so the line travels with the block. A block of the game or of a Workshop mod
  goes into the category's share in a mod of yours, and when there is none yet the
  program asks which mod of yours to use. So a category can be shared by several of
  your mods, and a change to it (rename, move, delete) is made in all of them.
- The three block actions are in the list's right-click menu too.

A grey row with the note "No block of this name here" is a line that fits no block. The
game's own file has some: its "Large Blocks" and "Small Blocks" list
`ProgrammableBlock/LargeProgrammableBlock`, but the block's type is `MyProgrammableBlock`,
so that line shows nothing in the game either.

**New category...** makes a category in one of your own mods, behind the selected line.
It can also make a new, empty mod just for categories, which is the way to sort blocks
of Workshop mods your own way without touching those mods: make the category there, add
the Workshop mod's blocks to it, and add the new mod to your world. The game hides a
category until it has a block.

Nothing is written until **Save** (Ctrl+S). **Undo** drops everything since the last
save. The game reads the files the next time a world is loaded.

Arguments for a shortcut: `--world <a world's folder>`, `--local`, `--game <Content>`,
`--mods <folder>`, `--select <category>`.

## How a move works

The game keeps the categories in a list sorted by their `<Name>`, the name in the files,
not by the text the menu shows. The game's own are called `Section0_Position1_...`,
`Section1_Position3_Logistics`, `Section2_DLC_Signal` and so on to get their order.
A handful of names are always put at the top.

So moving a category means giving it a name that sorts at the wanted place. The program
makes one from the neighbour's name and the category's text: "My Stuff" put behind
Logistics becomes `Section1_Position3_Logistics_MyStuff`. The text in the menu stays.
When several of your mods share the category, all of them get the new name, or it would
come apart.

Two things follow:

- Another mod that adds blocks to your category by its old name no longer finds it.
- A blueprint or a toolbar does not care: they name blocks, not categories.

## What it writes

- Only the lines of the category you changed. The rest of the file stays as it is, byte
  for byte: comments, blank lines, indents, line ends, encoding. A new category is
  written like the game's own, with the file's indent.
- A new category goes into the mod's first file that has categories, or into a new
  `Data\BlockCategories.sbc`.
- Before each save the file as it was is copied to
  `%AppData%\CategoryEditor\Backups\<mod>\<date and time> <file>`. **Backups** opens
  that folder. The copy is kept outside the mod on purpose: inside it, it would go to
  the Workshop with the mod.
- Nothing is written when a file changed on disk since it was read, when the changed
  text would not read back as what was asked for, or for any file below Steam's Workshop
  folder.

## How it is built

`Core/` has no window in it:

- `CategoryDocument` finds the categories in a file's text and changes them in the text.
- `NameOrder` is the game's order of names, `NameMaker` makes a name for a place.
- `Sources` reads the game, a mod's folder or an old Workshop mod's packed file, and
  finds a world's mods. `Worlds` reads the mod list of a world.
- `MenuBuilder` puts the menu together as the game does.
- `Workspace` holds one view and every change to it, in memory, and saves.

Reading blocks, texts and folders, and the backup's path, come from
`tools/VariantGroupEditor/Core`, whose files are compiled in from where they are.

`Ui/` only shows and asks. `dotnet run --project tools/CategoryCheck` runs the checks of
`Core/`, and with `-- real <Content folder> [<mods folder> [<world folder> [<Workshop
folder>]]]` it also puts the menu of real files together and prints it.

The window has been run under Mono on Linux, with copies of the real game files, mods
and a world, where the clicks were tried. It is plain Windows Forms, so it should look
and work the same on Windows, but that is where it has to prove itself. What the game
then shows in its menu has not been looked at either.
