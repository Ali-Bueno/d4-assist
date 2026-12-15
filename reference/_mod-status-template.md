# STATUS — <GAME NAME>

> **What this is:** the per-mod status ledger. Copy this file to the mod's repo root as `STATUS.md` and
> keep it current. **Open it first** when resuming work on this mod — it replaces re-discovering progress
> from the code/git every session (saves context and time). Keep it short; it's a dashboard, not docs.
> Update the **Next step** and the section table whenever you finish a chunk. Derive every value from the
> game's real data — no guessed offsets (see PRINCIPLES §5).

**Last updated:** <YYYY-MM-DD>

## Identity (from the CLAUDE.md dispatch table)

- **Engine / framework:** <e.g. Unreal / native C++ on Reloaded-II>
- **Screen-reader transport:** <e.g. Lua C module `prism_bridge.dll` → `prism.dll`>
- **Build command:** <e.g. `dotnet build`, `build.ps1`>
- **Mod install path:** <where the build copies the artifact>
- **Run / test:** <how to launch the game with the mod + screen reader>

## Code map (where things are)

Read this before searching; it replaces exploring the repo at the start of a session. One row per
component, paths from the repo root (game symbols: their file in the decompilation/dump). Keep it to
~10–20 rows and update it when the structure changes. Values such as offsets go in *Derived facts*.

| What | Where |
|---|---|
| Mod entry point / plugin class | <path> |
| Speech sink (PRISM adapter) | <path> |
| Patches / hooks | <folder> |
| Accessibility services (state tracker, audio cues…) | <folder> |
| <key game class or method we hook> | <decompiled file path> |
| Decompilation / dump location | <path outside the repo, e.g. `D:\code\decompiled games\<game>\`> |

## Section status

Track features, not screens. `done` = works with the screen reader on; `wip` = started; `todo` = not begun.

| Section / feature | Status | Notes |
|---|---|---|
| Adapter + Speech (`Speak("test")` through PRISM) | todo | The pipeline validator — do this first |
| <main menu> | todo | |
| <inventory> | todo | |
| <navigation / audio cues> | todo | style(s): … |
| … | | |

## Derived facts (so we never re-RE them)

Offsets, symbols, type names, method signatures and constraints already recovered — **exact values,
with their source and how they were verified**, so the next session reuses them instead of
re-decompiling. Unverified hypotheses say so in the last column.

| Fact | Value | Source (how derived) | Verified |
|---|---|---|---|
| <e.g. PlayerController class> | <name> | <Object Explorer / Ghidra / il2cpp dump> | <runtime test YYYY-MM-DD / static only / hypothesis> |
| … | | | |

## Decisions

Architecture and approach choices, one line each, so they aren't re-litigated. The *why* in depth goes in
`reference/`; link it.

| Decision | Why (one line) | Date | Details |
|---|---|---|---|
| <e.g. P/Invoke prism.dll instead of Prismatoid> | <host is net472> | <YYYY-MM-DD> | <link> |

## Next step

<one line: the single next thing to do>

## Known issues / open questions

- <e.g. menu X not read because …>
