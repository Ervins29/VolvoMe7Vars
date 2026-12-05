# CLAUDE.md

## Commits
- Keep commits small: one logical change per commit (a fix, a feature, a refactor, a doc update).
  Don't mix a refactor with a behaviour change; split unrelated edits into separate commits.
- Use Conventional Commits: `type(scope): summary`
  - `feat` new functionality · `fix` bug fix · `refactor` no behaviour change · `docs` README/comments only
  - `perf` faster, same output · `test` tests only · `build` csproj/nuget/build setup · `chore` anything else
  - scope is the area touched: `me7vars` (CLI), `gui`, `finder`, `a2l`, `c166`, `refs`, `ecu`
  - summary: imperative, lower case, no trailing period, under ~70 chars
    (`fix(refs): count a reference copied next to the exe only once`)
- Add a body when the why isn't obvious from the summary; wrap at ~72 chars.
- The build must pass at every commit (`dotnet build` and `dotnet build Gui`).

## Project
- `me7vars` CLI: root `Me7Vars.csproj`, entry point `Program.cs`. .NET 10, no NuGet packages
  (`nuget.config` disables package sources so it builds offline).
- `me7vars-gui`: `Gui/Me7Vars.Gui.csproj` (WinForms). Compiles the root `*.cs` except `Program.cs`;
  the root project excludes `Gui/**`.
- Reference pairs (bin + A2L) live under `references/` (git-ignored) and are copied next to both exes.
- A change to the analysis or the `.ecu` writer must leave the CLI output byte-identical unless the
  change is meant to alter it: compare `.ecu` and `_report.csv` (default and `--all`) before and after.
