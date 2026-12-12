# Blueprint Class Editor

A Windows program that finds the blocks of your mods that no assembler lists, and writes
the entries that put them there. Source in `tools/BlueprintClassEditor`, checks in
`tools/BlueprintClassCheck`. It looks and works like the
[Variant Group Editor](variant-group-editor.md) and uses that program's code for reading
mods.

## What it is for

An assembler lists what it can make on tabs: Large Blocks, Small Blocks, Components,
Tools and so on. Each tab is a **blueprint class**. Queueing a block there makes all the
components the block needs.

The game makes a blueprint for every block by itself. But a block is only on a tab when
a line in the game's or a mod's files puts that blueprint into a class:

```xml
<BlueprintClassEntries>
  <Entry Class="LargeBlocks" BlueprintSubtypeId="CargoContainer/MyContainer" />
</BlueprintClassEntries>
```

Many mods leave those lines out, or have them with a typing mistake in the block's name,
which the game skips without a word. Their blocks can be built by hand, but are missing
from the assembler.

The program shows a mod's blocks with the class each is in, proposes the class the
game's own blocks of the same type and size are in, and writes the entries into the mod.
It does the same for a mod's item blueprints (components, tools, ammunition).

## Getting it

```
dotnet build tools/BlueprintClassEditor -c Release
```

The result is one file,
`tools/BlueprintClassEditor/bin/Release/net48/BlueprintClassEditor.exe`. It needs nothing
installed (it runs on the .NET Framework 4.8 that Windows 10 and 11 have) and can be put
anywhere. Building needs the .NET SDK, and works on Linux and macOS too.

## Using it

On first start it takes the game folder and the mod folders the Variant Group Editor
knows, or else looks for the game through Steam and takes the game's own Mods folder
(`%AppData%\SpaceEngineers\Mods`). **Mod folders...** adds others: a folder that holds
mods, or the folder of one mod. **Game folder...** sets the game's `Content` folder by
hand.

**Mods from the Workshop are shown and never changed.** Steam writes over them. They
are grey in the list, marked "(Workshop)". To change one, copy it into your Mods folder.

The left side lists the mods. A mod with blocks or items that are in no class is marked
with their number ("175 without").

Pick a mod to see its blocks and item blueprints:

- A tick means it is in a blueprint class. "Blueprint class" names it. "(the game's
  entry)" behind it means the mod replaces a block of the game and the game's own entry
  counts for it: such a tick cannot be taken off.
- A marked row is in no class. Tick it to take the suggestion, or press **Use
  suggestions** to take all of them.
- The line below the list says what is proposed for the selected row and why, and what
  the classes of the selected rows are: "LargeBlocks: the Large Blocks tab of Industrial
  Assembler, Assembler."
- To choose yourself, select rows (Ctrl or Shift with a click picks several) and press
  **Classes...**. It lists every class with its tab, the blocks that offer it and how
  many blocks and items the game has in it. What is proposed is marked.
- **No class on purpose** takes the entry away. For a marked row that is a decision: the
  row then reads "Without an entry on purpose" and is not reported again.
- A red row "(nothing of this name)" is an entry for a block that neither the mod nor the
  game has. Mostly that is a typing mistake, and the block it was meant for is one of
  the marked rows. Take the tick off to remove the entry. It may also be meant for
  another mod's block, then leave it.
- A red row can also name a class that does not exist. The game drops such an entry.
- "Not the class the game uses" is a block on the tab for the other size, like a small
  block under Large Blocks. It works, it is only in an odd place.
- Grey rows need nothing: blocks that are not public (the game makes no blueprint for
  them), and items the program has nothing to go by for.
- The mod's folder below its name can be selected and copied. **Files...** lists the
  mod's files that have entries, each with its whole path, **Copy path** and **Show in
  folder**.

**Save** writes the mod's files. The game reads them the next time a world is loaded.

### What is suggested

For a block: the class that more than half of the game's blocks of the same type and
size are in. In the game's own files that is `LargeBlocks` for every large block and
`SmallBlocks` for every small one, apart from the Prototech blocks, which have classes
of their own that no block offers. Where the game has no block of that type and size,
the size alone decides.

For an item blueprint: the classes most of the game's blueprints with the same kind of
result are in, like `Components` and `SimpleComponents` for a component. That is a
weaker guess. A tool and a weapon have the same kind of result, and which assembler
should make an item is the mod author's decision. Look at these before saving.

Tried on copies of ten real mods: 198 blocks without an entry, among them all 175 of a
catwalk mod, and five mods whose entries name blocks that do not exist.

### Looking things up

**The game's blueprint classes**, the last line on the left, changes nothing. The line
itself lists the game's classes: the name in the files, the words on the tab, the blocks
that offer it, and how many blocks and items are in it. Below it is a line per class
with what the game has in it and a **Find** box, which takes part of a name, a type or
a subtype. Several words all have to fit.

### Check all mods

Lists, for all mods but those from the Workshop, the blocks and items without an entry
that have a suggestion, with the class they would get. One click writes the entries for
the ticked mods.

Start the program with `--check` (in a shortcut) to open it at once.

## What it writes

- A new entry goes behind the mod's other entries for the same block. Without one it
  goes to the end of the list whose entries are most like the new one (a mod may keep a
  file of entries per block family), written like the entries that are there (indent,
  line ends). A mod without any list gets the file `Data\BlueprintClassEntries.sbc`.
- A changed entry only has its class changed, and a removed one only its own line. The
  rest of the file stays as it is, byte for byte: comments, blank lines, indents, line
  ends, encoding.
- A block left without a class on purpose is noted as a comment in the list of entries,
  `<!-- No blueprint class on purpose: CubeBlock/MyDecoration -->`. So the note travels
  with the mod, and the game does not see it.
- Before each save every file that changes is copied to
  `%AppData%\BlueprintClassEditor\Backups\<mod>\<date and time> <file>`. **Backups**
  opens that folder. The copy is kept outside the mod on purpose: inside it, it would go
  to the Workshop with the mod.
- Nothing is written when a file changed on disk since it was read, when it is not well
  formed XML, or when the changed text would not read back as what was asked for.
- An entry that names its blueprint by type as well (`BlueprintTypeId`) is left alone.
- A mod below Steam's Workshop folder (`steamapps\workshop`) is never written.

## How it is built

`Core/` has no window in it:

- `Markup` reads a file's text into elements and comments with their places in the text.
- `ClassDocument` finds the entries, classes, item blueprints and the blocks that make
  things in a file, and adds, removes and changes entries in the text.
- `Classes.cs`: `Keys` (the name the game gives a block's blueprint), `GameClasses`
  (the game's files), `ModClasses` (a mod's files) and `World` (both together: names,
  tabs, which blocks offer a class).
- `ClassSheet.cs`: `Suggester`, `ClassSheet` (a mod's page: its rows, and what a tick or
  a button does) and `ClassChecker` ("Check all mods").
- `Browse` is for looking things up: the list of classes, what is in one, the Find box.
- `ClassSaver` makes the backups, checks and writes.
- `EditorSettings` is what the program remembers.

Block ids, block definitions, texts, folders and the helpers for text files are the
Variant Group Editor's (`tools/VariantGroupEditor/Core`), compiled into this program from
where they are.

`Ui/` only shows and asks. `dotnet run --project tools/BlueprintClassCheck` runs the
checks of `Core/`, and with `-- real <Content folder> [<mods folder>]` it also compares
the proposal with the game's own class for every block of the game, and saves every
suggestion into a copy of each mod, reads it back and takes it out again.

The window has been run under Mono on Linux, where the clicks were tried with copies of
ten real mods. It has not been run on Windows yet. Nothing here runs the game: that a
block shows up on the assembler's tab after a save has to be seen in the game.

Possible later: a Find box for a mod's own list, sorting the list by its columns, and
finding the block a misspelt entry was meant for.
