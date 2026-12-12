# SpaceEngineers_ModdingTools

Tools that make creating and editing Space Engineers mods easier. They work on any mod:
your own, or a copy of someone else's in your local Mods folder. MIT licensed, see `LICENSE`.

```
tools/VariantGroupEditor/    a Windows program: shows a mod's block variant groups next to the game's and keeps them up to date
tools/VariantGroupCheck/     runs the tests for that program's reading and changing of definition files
docs/variant-group-editor.md how to use the program and how it is built
tools/CategoryEditor/        a Windows program: shows the build menu (G) of a world or of all local mods and moves, renames, makes and deletes the categories of local mods
tools/CategoryCheck/         runs the tests for that program
docs/category-editor.md      how to use the program and how it is built
tools/ProgressionEditor/     a Windows program: gives a mod's blocks a place in the game's progression (what has to be built to unlock them)
tools/ProgressionCheck/      runs the tests for that program
docs/progression-editor.md   how to use the program and how it is built
tools/BlueprintClassEditor/  a Windows program: finds a mod's blocks that no assembler lists and writes their blueprint class entries
tools/BlueprintClassCheck/   runs the tests for that program
docs/blueprint-class-editor.md  how to use the program and how it is built
tools/ModCheck/              compiles a mod's scripts against the real game DLLs, outside the game
tools/WhitelistCheck/        finds System types the game refuses in mod scripts (ModCheck runs it)
```

The four editors only ever write mods in your local Mods folders, never the game's
files or Workshop mods, and keep a backup of every file they change in `%AppData%`.

## Building

You need the .NET SDK (8 or later). The Windows programs are built for .NET Framework 4.8,
so the one `.exe` runs on any Windows without installing anything:

```
dotnet build tools/VariantGroupEditor -c Release
dotnet build tools/CategoryEditor -c Release
dotnet build tools/ProgressionEditor -c Release
dotnet build tools/BlueprintClassEditor -c Release
```

The programs land in `tools/<Name>/bin/Release/net48/<Name>.exe`. The tests run anywhere:

```
dotnet run --project tools/VariantGroupCheck
dotnet run --project tools/CategoryCheck
dotnet run --project tools/ProgressionCheck
dotnet run --project tools/BlueprintClassCheck
```

## ModCheck

The game compiles mod scripts itself, with C# 6 and a whitelist of allowed types. When
that fails, the game only says the script is missing. ModCheck answers "will it compile
in game?" in seconds:

```
dotnet build tools/ModCheck -p:SeBin64="C:\Steam\steamapps\common\SpaceEngineers\Bin64" -p:ModDir="C:\path\to\MyMod"
```

`ModDir` is one mod's folder (the one with `Data` in it) or a folder of mods. It puts
the same `using` lines in front of every script that the game does, then runs
`tools/WhitelistCheck` on the result. Game types are not checked against the whitelist,
so a mod still needs a run in the game.

## What the game allows in mod scripts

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

