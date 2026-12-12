# SpaceEngineers_ModdingTools - guide for AI assistants

Tools that make creating and editing Space Engineers (SE1) mods easier, for any mod.
MIT licensed. They came from github.com/JoelCranston/SpaceEngineersMods, where the
mods themselves stay. User docs are in `docs/`, a short list in `README.md`.

## Layout

- `tools/VariantGroupEditor`, `tools/CategoryEditor`, `tools/ProgressionEditor`,
  `tools/BlueprintClassEditor`: Windows programs (net48, Windows Forms written by hand),
  each with a check project (`tools/*Check`) that tests its `Core/` without a window.
  The other three compile `tools/VariantGroupEditor/Core/*.cs` from where they are.
- `tools/ModCheck`: compiles a mod's scripts against the real game DLLs with C# 6 and
  the using lines the game adds to every script. `tools/WhitelistCheck` then looks
  through what it compiled for `System` types the game does not allow in mods.

## Always verify before handing over

```
dotnet run --project tools/VariantGroupCheck
dotnet run --project tools/CategoryCheck
dotnet run --project tools/ProgressionCheck
dotnet run --project tools/BlueprintClassCheck
dotnet build tools/VariantGroupEditor -c Release
dotnet build tools/CategoryEditor -c Release
dotnet build tools/ProgressionEditor -c Release
dotnet build tools/BlueprintClassEditor -c Release
```

All must pass. After a change to `tools/ModCheck` or `tools/WhitelistCheck`, build
ModCheck against a mod with scripts:
`dotnet build tools/ModCheck -p:SeBin64=<Bin64> -p:ModDir=<mod folder>`.
Nothing here runs the game: say plainly that a change still needs a look in the game.

Never commit the game's files (definitions, models, textures, DLLs) or other authors'
mods: this repository is public. Checks use made-up data; real files are only read
from the user's own install with the `-- real` arguments.

## Rules for mod scripts

- The game compiles mods with C# 6 (`LanguageVersion 6` in `VRage.Scripting.MyScriptCompiler`).
- Whitelisted namespaces are set in `SpaceEngineers.Game.MySpaceGameDefaultIlChecker`.
  Known good: `Sandbox.ModAPI`, `Sandbox.ModAPI.Ingame`, `VRage.Game.ModAPI`,
  `VRage.ModAPI`, `VRageMath`, `VRage.Game.GUI.TextPanel`, `VRage.Utils`, `VRage.Game`,
  `Sandbox.Definitions`, `Sandbox.Game.Entities`, `Sandbox.Game.EntityComponents`,
  `Sandbox.Game.GameSystems.TextSurfaceScripts`, `SpaceEngineers.Game.ModAPI`,
  `System.Globalization`. No `System.IO`, reflection or threads.
- `System` types are allowed one by one, not as a namespace. Allowed: the basic types,
  `Math`, `Action<>` and `Func<>` of any size, `IComparable`, `IEquatable<>`, `Nullable<>`,
  `StringComparer`, `Random`, `Convert`, `DateTime`, `TimeSpan`, the common exceptions.
  Whole namespaces: `System.Collections(.Generic)`, `System.Text`, `System.Linq`,
  `System.Globalization`. NOT on the list: `System.Comparison<T>`, `Predicate<T>`, `Tuple`,
  `Lazy<T>`, `Console`. So sort with an `IComparer<T>` class, not a
  `Comparison<T>`, and use `Func<T, bool>` in place of `Predicate<T>`. One prohibited type
  ("The type or member ... is prohibited" in the game log) stops the whole mod, every
  script in it. The full list is in `tools/WhitelistCheck/Program.cs`.
- The game puts a fixed block of `using` lines in front of every mod script before compiling
  (`MyScriptManager.UpdateCompatibility`): `VRage`, `VRage.Game.Components`,
  `VRage.ObjectBuilders`, `VRage.ModAPI`, `VRage.Game.ModAPI`, `Sandbox.Common.ObjectBuilders`,
  `VRage.Game`, `Sandbox.ModAPI`, `VRage.Game.ModAPI.Interfaces`, `SpaceEngineers.Game.ModAPI`.
  So never write `using Sandbox.ModAPI.Ingame;` (or `VRage.Game.ModAPI.Ingame`): names like
  `IMyTextSurface` become ambiguous and the whole mod fails to compile, which shows up in game
  only as "the script is missing from the list". Write Ingame types out in full.
  `tools/ModCheck` adds the same lines, so it catches this.
- `MyTextSurfaceScriptBase.Surface` is the Ingame `IMyTextSurface`; the constructor takes the
  `Sandbox.ModAPI` one.
- `base.Dispose()` sets `Surface` to null. `Run()` must cope with that.
- Text surface scripts run on clients only. Bail out on dedicated servers.
- Written Custom Data must stay valid MyIni text (`;` comments, `Key=value`), because
  other mods parse the same Custom Data.

## Variant Group Editor (`tools/VariantGroupEditor`, `tools/VariantGroupCheck`)

A Windows program, not a mod: it shows the block variant groups of mods next to the
game's, adds blocks a game update added to a group that a mod replaces, and lets the
blocks of a group be ticked and reordered. Joel asked for it after his MoreGear mod
(not in this repo) lost the game's new landing gear, and chose a Windows application
over a script. User docs: `docs/variant-group-editor.md`. Joel ran the first version
on Windows on 2026-12-03: "i looks good", and asked for dragging rows, "Move to top" and
"Move to bottom", moving several rows at once, and a block list that keeps its height.
He ran those too: "ok, i like those changes", and then saw that the block marked as
shown in the block list was not the one the game shows (his CargoContainers mod: Cargo
Terminal on top, the game still shows Small Cargo Container) and asked for deleting
groups. Both are in, tried under Mono, not yet run on Windows.

- `Core/` has no window types. `SbcDocument` (groups found and changed in the file's
  text), `GroupCompare` / `Checker` (what is missing, where it goes), `GroupSheet` (the
  rows of the block list and what a tick or button does), `GameOrder` (the game's own
  reordering of a group, which decides the block it shows), `BlockCatalog`, `GameData`,
  `ModData`, `Saver`, `Settings`. `Ui/` only shows and asks.
- `dotnet run --project tools/VariantGroupCheck` must pass. With
  `-- real <Content folder> [<mods folder>]` it also tries every group of the game's
  real file. `dotnet build tools/VariantGroupEditor -c Release` must build.
- Built for .NET Framework 4.8 (`net48`, C# 7.3, Windows Forms written by hand, no
  designer files), so one small .exe runs on any Windows without installing anything.
  It builds on Linux through the reference assemblies package.
- To see the window in a cloud session: `apt-get install mono-complete xvfb imagemagick
  xdotool`, run the .exe with `mono` under `Xvfb`, take pictures with `import -window
  root` and click with `xdotool`. Arguments for that: `--no-settings --game <Content>
  --mods <folder> --select <Mod>/<Group>` and `--check`.
- A file is never written as a whole from its parsed form: only the block list of one
  group is replaced in the text, lines of blocks that stay are kept as they are, and
  new lines take the indent of the old ones. Keep it that way: the files belong to mod
  authors, comments and odd indents included.
- Deleting a group (`SbcDocument.WithoutGroup`, `Saver.RemoveGroup`) cuts the group's
  own lines out of the text and checks before writing that every other group reads back
  as it was (`CheckRemoved`). The list of groups stays, also when it is empty.
- Which block the game shows for a group is `GameOrder.Of`, never "the first row": see
  the game facts. `GroupSheet.KeyRow` is its row, and the window says so in a line
  below the list when that is not the top row (`ShowKeyBlock`).
- A block of the game's group that is left out on purpose is a comment in the group,
  `<!-- Left out on purpose: Type/Subtype -->`. That is the only state the program
  keeps about a mod, and it is in the mod.
- Backups go outside the mod (`%AppData%\VariantGroupEditor\Backups`): a copy inside
  the mod would be uploaded with it, and one named `.sbc` below `Data` would be read
  by the game.
- Sizes in the window are in units of the font's height (`Em`), and list columns share
  the list's width in percent, so the layout follows the screen's scaling.
- Every control of a page goes into a row of its own with `MainForm.AddRow`. Controls
  added to a `TableLayoutPanel` without a cell take the next free one, and on Windows a
  hidden control gives its cell up: when the "new blocks" line was hidden after "Add all
  new", the list moved up into a row that is only as high as it must be and showed
  four rows. Worked out from Joel's report and how Windows Forms lays out a table:
  Mono keeps the cell, so it cannot be seen in a cloud session.
- All moves of rows are in `GroupSheet` (`MoveBy`, `MoveTo`, `MoveToTop`,
  `MoveToBottom`), take a set of rows and return where they are now, with checks. The
  window only says which rows are selected and selects what comes back. Dragging is
  the list's own drag and drop with a format of its own, so nothing from outside can be
  dropped. The line that shows where a drop lands is drawn onto the list, which Mono
  does not show.
- The move keys (Alt with arrows, Home, End) are read in `ProcessCmdKey`: the list
  keeps arrow keys from its `KeyDown` (seen under Mono).

Game facts checked against the decompiled game (the game version of 2026-12-03):

- Variant groups are kept by subtype name alone (`MyDefinitionManager.DefinitionSet.
  m_blockVariantGroups`, a dictionary). A mod's group of the same name replaces the
  game's whole group (`DefinitionSet.OverrideBy`), and a mod's group with `Enabled`
  false removes it.
- `MyBlockVariantGroup.ResolveBlocks` drops a block id without a definition without a
  word, and a group left with no blocks is removed (`InitBlockGroups`).
- The block a group shows is its `PrimaryGUIBlock`: `Postprocess` sets `GuiVisible`
  to false for all the others, so only that one shows in the block list. A group without
  icon or display name takes them from that block. **It is the first block after the
  game's own reordering, not the first in the file.** `CreateBlockStages` takes the first
  block of the list whose pair (`BlockPairName`, the large and the small block of one
  name) has a block of both sizes, counts how many blocks of that pair the list already
  starts with, and moves the pair's large block and then its small block up behind
  those, wherever they were. The other half need not be in the group for that, it only
  has to exist. Only a group without such a pair keeps its order. Joel saw it in the
  game: Cargo Terminal (large only) on top, Small Cargo Container still shown. In the
  game's own file one group starts with another block than the one shown
  (`OpenCockpitGroup`).
- `BlockPairName` is the definition's own or else its `DisplayName` as written
  (`MyDefinitionManager`, where the definitions are read). The pairs are filled from all
  blocks, large ones first (`InitBlockGroups`), a later block of the same name and size
  in place of an earlier one. No pair name of the game has two blocks of one size.
- A block in no group gets none unless it has `BlockStages` (`InitBlockGroups`). So a
  block dropped from a replaced group keeps its own `GuiVisible` and is not on the
  group's mouse wheel (worked out from the code, not looked at in the game).
- A block id (`SerializableDefinitionId`) is read from the attributes `Type` and
  `Subtype` or the elements `TypeId` and `SubtypeId`. The type goes through
  `MyObjectBuilderType.ParseBackwardsCompatible`, which takes the full name
  (`MyObjectBuilder_LandingGear`) or the short one. Subtypes are plain strings, so
  case matters.
- The game's `BlockVariantGroups.sbc` has 144 groups, each with exactly `Id`, `Icon`,
  `DisplayName`, `Description` and `Blocks`, and no block is in two groups. Three block
  ids in it have no definition.
- Block names: the definition's `DisplayName` is a key into
  `Content\Data\Localization\MyTexts.resx` (`<data name=...><value>`), or plain text.
  `DLC` in a block definition names its pack.

## Category Editor (`tools/CategoryEditor`, `tools/CategoryCheck`)

A second Windows program, the Variant Group Editor's sibling: it shows the build menu (G)
as the game puts it together from its own block categories and the mods', for one world
or for all local mods, and moves, renames, merges, makes and deletes the categories of
local mods. Joel's words: "It should show the the fully modded g-menu and allow me to
move and rename the modded categories. I would like to be able to create and remove
g-menu categories (outside of the base game/dlc entries)", and then: "the editor would
not modify workshop mods only those in the local mods folder. I liked the look and feel
of our block variant editor, so try to keep it consistent with that app." User docs:
`docs/category-editor.md`. Tried under Mono with copies of Joel's real files, not yet
run on Windows, and what the game shows afterwards has not been looked at.

- Joel's rule: only mods in the local mod folders are changed. The game and Workshop
  mods (a folder below `workshop\content`, or an old mod's packed file) are read and
  shown, never written. `ModSource.Editable` says which, `Workspace.Save` refuses the
  rest once more, and a category that a Workshop mod shares in is not moved, renamed,
  merged or deleted, the local part neither. Keep all three. What a local mod lists in
  such a category, or in one of the game, can be added and removed (next point but two):
  that touches local files only and cannot split the category.
- Keep the look of the Variant Group Editor: the same bar, colours, `Em` sizes,
  `AddRow`, `FitColumns`, page buttons and `DialogBase`. The window classes are copies
  (the two programs have their own namespaces), so a change of the look goes into both.
- `Core/` has no window types. `CategoryDocument` (categories found and changed in the
  file's text), `NameOrder` / `NameMaker` (the game's order of names, a name for a
  place), `Sources` (`ModSource`: game, mod folder or packed Workshop mod; `ModFinder`),
  `Worlds` (a world's mod list), `Menu` (`MenuBuilder`: the menu as the game makes it),
  `Workspace` (one view, every change to it in memory, saving), `EditorSettings`.
  `Indent` (the blanks in front of a text; the game's texts that have them, read
  untrimmed into `ModSource.Indented` because the shared `BlockCatalog` trims).
  `Ui/` only shows and asks.
- `BlockId`, `BlockCatalog` (with `Folders`), `SbcDocument`, `ModData`, `Saver` and
  `Settings` of `tools/VariantGroupEditor/Core` are compiled into both projects from
  where they are. A change to one of them needs both programs' checks.
- `dotnet run --project tools/CategoryCheck` must pass. With `-- real <Content folder>
  [<mods folder> [<world folder> [<Workshop folder>]]]` it also prints the menu of real
  files. `dotnet build tools/CategoryEditor -c Release` must build. The check project
  must keep the real globalization data (no `InvariantGlobalization`): the menu's order
  is a culture's order.
- A change is made in the files' texts in memory and the menu is built again from the
  texts, so the window shows what the files say. Nothing is written before Save. As in
  the Variant Group Editor a file is never written from its parsed form: only the lines
  of the changed category are replaced, and every change is checked to read back
  (`CategoryDocument.Check`) before it is kept.
- A move is a new `Name` (see the game facts): `NameMaker.Between` makes one from the
  neighbour's name and the category's text, with letters, digits and `_` only. Those
  sort the same under .NET Framework and under .NET 10 (Pulsar's Interim, which Joel
  uses), which order hyphens and apostrophes differently.
- Joel asked for the indented "subgroups" of the game's menu. `Workspace.Line` is a
  category's text with its indent (the menu list shows it), `Shown` the text alone.
  `SetIndented` puts three blanks in front of the text or takes them off (a key of the
  game's texts becomes the text itself), `Rename` keeps the indent, `Create` takes one.
  Tried under Mono, not looked at in the game.
- Joel could not get from the page to a category's files (a label, three paths, then
  "... and 1 more file"). They are a list now (`Workspace.FilesOf`, all of them): rows
  can be selected and copied, a double click shows the file in Explorer. Keep paths the
  user may want to follow selectable. Explorer cannot be tried under Mono.
- Joel asked for blocks of his mods in the game's categories, for copying blocks into
  another category ("i have some blocks in "Power" but would also like them in
  "Non-Armor Blocks" too") and to "select a group of blocks from a mod and create a new
  category from them editing the mods that they are from". All three are
  `Workspace.AddBlocks` (with `RemoveBlocks`, `CreateFrom`): a local mod gets a category
  of the same name, or its share in it gets the lines. `HomeOf` says which mod: a block
  of a local mod goes into that mod, any other into the mod the user picked, else into
  the category's first local share. Several files change at once, so `Keep` / `Restore`
  make it all or nothing. A local share in a foreign category goes when it is empty.
- Joel asked to sort the block list "by name, Type, Display order". `Workspace.DisplayRank`
  is the game's order of blocks (see the game facts), shown as the `#` column, and a
  click on a column's head sorts (`MainForm.RowOrder`). The catalog reads a source's
  block files in the game's order of paths for that. Not compared with the game yet.
- A category of several local mods is changed in all of them at once
  (`Workspace.ChangeParts`), or the game would split it.
- New categories are written with `StrictSearch` true, like most of the game's own.
- Backups go to `%AppData%\CategoryEditor\Backups`, outside the mod, for the reasons
  given for the Variant Group Editor.
- To see the window in a cloud session: as for the Variant Group Editor, with
  `--no-settings --game <Content> --mods <folder> --saves <folder> --workshop <folder>
  --world <world folder>` (or `--local`) and `--select <category name>`. Stage the
  game's `Data\BlockCategories.sbc`, `Data\CubeBlocks\*.sbc` and
  `Data\Localization\MyTexts.resx`, the mods and a world's `Sandbox_config.sbc`, and
  work on a copy of the mods.
- Not built, possible later: reordering the block definitions inside a local mod's file
  (the only way to move a block, offered to Joel), and giving a Workshop mod's category
  another text through a local mod that loads before it (the first category of a name
  decides the text).

Game facts checked against the decompiled game (the game version of 2026-12-04):

- A category is `<Category xsi:type="MyObjectBuilder_GuiBlockCategoryDefinition">` in a
  `<CategoryClasses>` list, with `Id`, `DisplayName`, `Name` and `ItemIds`. Unset flags
  default to: `IsBlockCategory`, `SearchBlocks`, `ShowInCreative`, `Public` and
  `AvailableInSurvival` true, the others false.
- Categories are kept by `Name` (`MyDefinitionManager.DefinitionSet.OverrideBy`). The
  first category of a name is kept, with its `DisplayName` and flags, and every later
  one of that name only adds its `ItemIds` to it. The game's set comes first, then the
  mods in the order of the world's mod list (`Sandbox_config.sbc`, `<Mods>`). That is
  how a mod puts its blocks into "Large Blocks": a category named
  `Section1_Position1_LargeBlocks` of its own.
- A mod's `.sbc` files, all below `Data`, are read in the order of their full paths
  (`GetDefinitionBuilders`). A file that cannot be deserialized is skipped as a whole,
  with every definition in it. Seen in a Workshop mod of Joel's world: a category typed
  `MyObjectBuilder_GuiBlockGategoryDefinition`.
- A category with `Public` false is not loaded (`InitCategoryClasses`).
- The menu (`MyGuiScreenToolbarConfigBase`): its own first line (text
  `DisplayName_Category_AllBlocks`, "Home" in this version), then the categories in a
  `SortedDictionary` by `Name` with the default comparer. `MyInitializer` sets the main
  thread to the invariant culture, so that is the invariant culture's order of names.
  The names in `m_forcedCategoryOrder` come first, in its order: `ShipWeapons`,
  `ShipTools`, `Weapons`, `Tools`, `CharacterWeapons`, `CharacterTools`,
  `CharacterAnimations`, `Groups`.
- Left out of the menu of a player on foot (`RecreateBlockCategories`): a category that
  is no `IsBlockCategory`, one without items unless it is a tool or animation category
  (`GroupModes.HideEmpty`, the default), `VoxelHands` unless voxel hands are allowed,
  in creative one with `ShowInCreative` false, in survival one with
  `AvailableInSurvival` false unless the player is an admin.
- A `DisplayName` that starts with `DisplayName_` is a key of the game's texts, anything
  else is shown as written (`MyDefinitionBase.Init`).
- **The menu has no sub-categories.** `AddCategoryToDisplayList` puts each category's
  text into the list as it is, and an indented line is one whose text starts with three
  blanks: in `MyTexts.resx` the values of `DisplayName_Category_CharacterTools`,
  `..._Power`, `..._Windows`, `..._WindowBlocks`, every `..._DLC_*` and the like do,
  those of `..._LargeBlocks`, `..._Nonarmor`, `..._CharacterItems`, `..._DLCBlocks` do
  not. A line stands under its "heading" only because its `Name` sorts behind it, and
  what a category lists has nothing to do with it. A mod's line is indented when it uses
  such a key (Joel's Workshop window mods do) or, worked out and not seen in the game,
  when its plain text starts with blanks. The small triangles at the right of some lines
  mark new content, not a heading.
- **The order of blocks inside a category is not the category's.**
  `AddCubeDefinitionsToBlocks` walks `GetDefinitionPairNames()` (the pairs dictionary, in
  the order `InitBlockGroups` filled it: every large block in load order, then the small
  ones whose name has no large block) and shows the pairs the category matches. Load
  order is the game's files, then the mods as the world lists them, each one's files by
  whole path (`GetDefinitionBuilders` sorts with `string.CompareTo`), blocks top to
  bottom. A mod's own version of a block sets the dictionary entry again and so keeps
  the first one's place (worked out). That a dictionary lists in the order it was filled
  is how .NET behaves, not a promise.
- The game's own file has lines that fit nothing: `ProgrammableBlock/LargeProgrammableBlock`
  (and Small, and the Reskin ones) in "Large Blocks" and "Small Blocks", where the block's
  type is `MyProgrammableBlock`. `HasItem` compares the whole text. Joel asked about the
  editor's "No block of this name here" note on them: the note is right.
- An item is `Type/Subtype` without `MyObjectBuilder_`, or a subtype alone, which fits
  every block of that subtype (`MyGuiBlockCategoryDefinition.HasItem`).
- With `StrictSearch` true a category shows exactly the blocks it lists, also one that
  is not `GuiVisible` because its variant group shows another. Without it a listed block
  with `BlockStages` brings its stages along (`AddCubeDefinitionsToBlocks`). A click on
  several categories is strict only when all of them are.
- The game's `BlockCategories.sbc` has 48 categories. `ShipWeapons` and `ShipTools` have
  `IsBlockCategory` false: they are for a ship's toolbar menu.
- An old Workshop mod is one zip file, `<number>_legacy.bin`, in its folder, with the
  same `Data\...` entries. A world lists its mods as `<ModItem FriendlyName="...">` with
  `<Name>` and `<PublishedFileId>`; a local mod has no id (0) and `Name` is its folder.

## Progression Editor (`tools/ProgressionEditor`, `tools/ProgressionCheck`)

A second Windows program, not a mod: it shows a mod's blocks with what unlocks each in
the game's progression (research blocks and research groups), proposes what the game's
own blocks of the same kind have, and writes the entries into the mod. Joel asked for
it on 2026-12-04: "often a mod is made that does not utilize / implement the games
progression system. I would like a windows app that can edit a mod to create
progression entries for a mods blocks in a easy to use way. I like the way our variant
editor works so we can pull anything we might need from that project and keep a unified
look and feel." User docs: `docs/progression-editor.md`. Joel ran the first version on
Windows the same day: "looks good", and asked for "more information on the existing game
blocks": he was offered group 5 for cargo containers and could not see what is in group
5 or which blocks it unlocks. That is in (the look-up lists below), tried under Mono
with copies of three real mods. Joel ran it on Windows on 2026-12-07: "Works
perfectly". Nothing has been looked at in the game.

- Joel's rule: "the editor would not modify workshop mods only those in the local mods
  folder." A mod below `steamapps\workshop` is `ModResearch.ReadOnly`: shown, grey,
  left out of "Check all mods", and `ProgressionSaver` refuses every write. Keep the
  refusal in the saver, not only in the window.
- Same look as the Variant Group Editor on purpose: the bar's buttons, tree left and
  pages right, the colours, `Em` sizes, `FitColumns`, `AddRow`, `DialogBase`, the same
  start arguments. A change to the look of one should go into both.
- It compiles `tools/VariantGroupEditor/Core/*.cs` from where they are (`BlockId`,
  `BlockCatalog`, `GameData`, `ModData`, `SbcDocument`'s helpers, `Saver.BackupPath`,
  `Settings`, `SteamFinder`). Do not copy them and do not change them for this program
  without looking at what the other needs. Both namespaces are open in most files, so
  a class here must not take a name from there (`Finding`, `Checker`, `Settings`).
  `Ui/` is this program's own: the other's forms hang on its `MainForm`.
- `Core/` has no window types. `ResearchDocument` (entries and groups found and changed
  in the file's text), `Research.cs` (`GameResearch`, `ModResearch`, `World`, `Suggest`),
  `ProgressionSheet` (a mod's page), `MemberSheet` (a group's page), `ResearchChecker`,
  `ProgressionSaver`, `EditorSettings`. `Ui/` only shows and asks.
- `dotnet run --project tools/ProgressionCheck` must pass. With
  `-- real <Content folder> [<mods folder>]` it also changes and restores every entry
  and group of the real files and saves every suggestion into a copy of each mod.
  `dotnet build tools/ProgressionEditor -c Release` must build. Trying the window in a
  cloud session works as for the Variant Group Editor (Mono, Xvfb, `xdotool`). Mono's
  lists there do not scroll with the wheel or the End key: click the scroll bar.
- A file is never written as a whole from its parsed form, as in the other program: an
  entry's or a group's list is replaced in the text, lines of items that stay are kept
  with the comments in front of them, and new lines take the indent of the old ones.
  A new entry is appended to the mod's list of research blocks, a mod without one gets
  `Data\ResearchBlocks.sbc` (groups: `Data\ResearchGroups.sbc`).
- Before writing, the saver compares what all the mod's research files would say
  (`ResearchDocument.Says`) with what was asked for, checks that each file is still as
  it was read, and copies each to `%AppData%\ProgressionEditor\Backups`.
- Only what stands inside `<ResearchBlocks>` and `<ResearchGroups>` is read. Block
  definitions of older mods have a `<ResearchGroup>Tier00Basics</ResearchGroup>` of
  their own, a name and not a group (TSOEnclosedBlocks' survival kits).
- The state the program keeps is in the mod, as comments: `<!-- Always available on
  purpose: Type/Subtype -->` in the list of research blocks, and the other program's
  `<!-- Left out on purpose: Type/Subtype -->` in a group's members.
- The suggestion (`Suggest.For`): what most of the game's public blocks of the same
  type have, the game's blocks in a shared variant group of the mod first. The blocks
  the game's progression starts with (`GameResearch.IsStart`: in a group, no entry) are
  not counted unless the type has no others: the basic cargo containers are free
  because building one unlocks the conveyors, which a mod's container does not. Of two
  answers that are as common, the one with groups wins. With that the suggestion is
  what the authors wrote for all of TSOEnclosedBlocks' 36 and CargoContainers' 4 own
  entries. `Suggestion.Locked` is what a tick takes for a block whose kind is mostly
  free (armor: group 5).
- Looking things up changes nothing and is all in `Core/Browse.cs`, with checks: a
  block's row (`LookRow`: what unlocks it, what building it unlocks), a group's blocks
  and the blocks it unlocks, the Find box (`Browse.Fits`) and what the game's blocks of
  one type have (`Kind`, `KindText`). `Ui/Look.cs` shows it in three places: below the
  list of the "Unlocked by" window (`GroupDetails`), on the pages of "The game's
  progression" in the tree, and in the line below a mod's block list with its window
  "Game's blocks of this type..." (`KindForm`).
- The Find box does not look at the blocks' names in a group's label, or "cargo" would
  fit every block that a cargo container unlocks. `group 5` is taken as that group, not
  as two words.
- "The game's progression" is the last line of the tree on purpose: a tree selects its
  first line by itself when it gets the keyboard (Windows), and that should stay a mod.
- A group is called by its blocks, number first: "Group 22: Battery, Small Battery and
  3 more" (`World.GroupLabel`). The game's group names are numbers that mean nothing.
- An entry for a block that neither the mod nor the game defines is not an error
  (`ProgressionSheet.NotHere`): TSOEnclosedBlocks has 24 for a companion mod's blocks.

Game facts checked against the decompiled game (the game version of 2026-12-04):

- `MySessionComponentResearch.Init`: for every cube block definition with a research
  block entry, each group in `UnlockedByGroups` that exists and has members puts the
  block on the list of blocks that need unlocking, and each member that has a block
  definition becomes something that unlocks it. A group that does not exist or is
  empty is skipped, and a block all of whose groups are skipped is always available. A
  group none of whose members exist locks the block for good.
- Unlocking: `MyCubeGrids.BlockFunctional`, on the server, for hand-welded blocks only.
  Building any one member of any one of a block's groups unlocks it, for the builder
  and the members of the builder's faction who are online.
- It all only applies when `MySession.ResearchEnabled` (world setting `EnableResearch`,
  and not creative mode).
- Research blocks are kept by block id and research groups by subtype
  (`m_researchBlocksDefinitions`, `m_researchGroupsDefinitions`). A mod's definition of
  the same id replaces the game's whole definition (`DefinitionDictionary.Merge`), so a
  mod's group `6` replaces the game's whole member list: the same drift after a game
  update as with variant groups. `Enabled` false removes one. Within one file the last
  of a name wins.
- The lists are `[XmlArrayItem("ResearchBlock")]`, `[XmlArrayItem("GroupSubtype")]
  string[] UnlockedByGroups` and `[XmlArrayItem("BlockId")] SerializableDefinitionId[]
  Members`. `xsi:type="ResearchBlock"` is optional: without it the array's own type is
  used (`MyAbstractXmlSerializer.GetSerializer`). The program writes it when the file's
  root declares `xmlns:xsi`.
- The Progression tab (`MyGuiScreenToolbarConfigBase.CreateResearchGraph`): each group
  is a node that shows its members (the small half of a pair is hidden) and sits under
  each group named in its members' entries. Groups whose members have no entries are
  the roots. A block with an entry that is in no group shows in a "Common" node under
  the group that unlocks it. A group that is named and missing only gives a log line.
- A locked block that is its variant group's shown block still counts as usable while
  any block of the group is (`MySession.CheckResearchAndNotify`).
- The game's data on that date: 985 research blocks (70 name two groups), 25 groups
  named `0` to `31` with gaps, 1576 block definitions. The roots are `0` (Basic
  Assembler), `5` (interior walls and the like, unlocks 362 blocks), `9` (Basic
  Refinery), `14` (landing gear), `15` and `19` (O2/H2 generators), `24` (cargo
  containers), `27` (solar panels) and `30` (algae farm). 72 public blocks are in a
  group and have no entry: the starting blocks. One entry and one member name a block
  without a definition.

## Blueprint Class Editor (`tools/BlueprintClassEditor`, `tools/BlueprintClassCheck`)

A Windows program, not a mod: it finds the blocks and item blueprints of local mods that
are in no blueprint class, so that no assembler lists them, proposes the class the
game's own blocks of that type and size are in, and writes the `BlueprintClassEntries`
lines into the mod. Joel asked for it on 2026-12-05: "Like progression, many mods leave
out the blueprint class entries. lets make a program like our other tools that can
analyze the local mods and create the blueprint class entries if needed." User docs:
`docs/blueprint-class-editor.md`. Tried under Mono with copies of ten of his mods, not
yet run on Windows, and what the assembler shows after a save has not been looked at in
the game.

- Joel's rules for these programs hold here too: local mods only ("the editor would not
  modify workshop mods only those in the local mods folder": `ModClasses.ReadOnly`, and
  `ClassSaver` refuses by itself), the look of the Variant Group Editor, and file paths
  that can be selected and are complete (`PathBox`, the **Files...** window).
- `Core/` has no window types and compiles `tools/VariantGroupEditor/Core/*.cs` in
  place: do not copy or change those for this program. `Markup` (elements and comments
  with their places in the text), `ClassDocument` (entries found and changed in the
  text), `Classes.cs` (`Keys`, `GameClasses`, `ModClasses`, `World`), `ClassSheet.cs`
  (`Suggester`, `ClassSheet`, `ClassChecker`), `Browse`, `ClassSaver`, `EditorSettings`.
  `Ui/` only shows and asks.
- `dotnet run --project tools/BlueprintClassCheck` must pass. With
  `-- real <Content folder> [<mods folder>]` it also tries the game's real files and
  saves every suggestion into a copy of each mod. `dotnet build
  tools/BlueprintClassEditor -c Release` must build. Seeing the window in a cloud session
  works as for the Variant Group Editor (`--no-settings --game --mods --select <Mod>`,
  `--select Game/LargeBlocks`, `--check`).
- A file is never written as a whole: an entry is a line put in, taken out, or its
  `Class` value changed in place, and the save checks that the changed text reads back
  as what was asked for (`ClassSaver.Work.Commit`).
- A name is a "key": `Type/Subtype` for a block (`Keys.OfBlock`), the blueprint's
  subtype for an item. Everything is compared letter for letter, as the game does.
- What counts for a mod's own block is an entry in that mod, or the game's entry when
  the mod replaces a block of the game. Another mod's entry does not count (my choice).
- The suggestion is every class more than half of the game's blocks of the same type
  and size are in, else by size alone. For an item blueprint it goes by the kind of
  result, which is a weak guess: tools and weapons cannot be told apart that way.
- "Without on purpose" is a comment in the mod's list,
  `<!-- No blueprint class on purpose: Type/Subtype -->`, the only state kept about a
  mod, and it is in the mod.
- A new entry goes behind the mod's last entry for the same key, else to the end of the
  list whose entries share the longest start with the new key
  (`ModClasses.FileForEntries`: Joel's Cockpits mod has a file of entries per block
  family), else into a new `Data\BlueprintClassEntries.sbc`.
- Entries that name nothing are shown red and are not findings: they may be for another
  mod's block. A block on the other size's tab is a note only.
- Backups go to `%AppData%\BlueprintClassEditor\Backups`, outside the mod.
- `RowState` is the Variant Group Editor's type, so this program's is `ClassState`.

Game facts checked against the decompiled game (the game version of 2026-12-05)
and its data:

- The game makes a blueprint for every public cube block by itself
  (`MyDefinitionManager.PrepareBlockBlueprints`, `MakeBlueprintFromComponentStack`): a
  composite of the block's components, with the subtype
  `cubeBlockDefinition.Id.ToString().Replace("MyObjectBuilder_", "")`, so `Type/Subtype`,
  and `Door/(null)` for a block without subtype. A block that is not public gets none,
  and neither does a block with a component that has no blueprint.
- `BlueprintClassEntry` (VRage.Game): the attributes `Class`, `BlueprintSubtypeId` and
  an optional `BlueprintTypeId`, and a child element `Enabled` (true unless written).
  Two entries are the same when class and subtype are. A mod's entries are added to the
  game's (`DefinitionSet.OverrideBy`), and one with `Enabled` false takes the same entry
  of the game or of an earlier mod away.
- `AddEntriesToBlueprintClasses` looks up the class and the blueprint
  (`FindBlueprintByClassEntry`: `BlueprintDefinition/<subtype>`, then
  `CompositeBlueprintDefinition/<subtype>`). When either is missing the entry is skipped
  without a word in the log.
- A production block names its classes (`MyProductionBlockDefinition.BlueprintClasses`).
  Its screen shows a button per class and lists that class's public blueprints
  (`MyTerminalProductionController.UpdateBlueprintClassGui`), and the block refuses a
  blueprint that is in none of its classes (`MyProductionBlock.CanUseBlueprint`). The
  `BuildPlanner` class is filled for each character at run time and needs no entries.
- The game's data: 32 classes and 1749 entries. `LargeBlocks` and `SmallBlocks` are
  offered by the Assembler and the Industrial Assembler, with `Components`,
  `EliteEquipment`, `EliteTools`, `EliteWeapons`, `EliteConsumables`, `BuildPlanner`.
  Basic Assembler: `SimpleComponents`, `SimpleEquipment`, `Tools`, `SimpleWeapons`,
  `Consumables`. Survival Kit: the `Basic...` classes and `SurvivalKitIngots`.
  `LargePrototechBlocks`, `SmallPrototechBlocks` and `Ammo` are offered by no block.
- Of the game's 1525 public blocks, 1490 have an entry, and each is in the class of its
  cube size. Without one are three plushies and the 32 mirrored wheel suspensions. 22
  of the game's own entries name blocks that no longer exist.
- `GuiVisible` false is common (the members of a variant group but the first) and is no
  reason to leave a block without an entry.
