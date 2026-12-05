# CLAUDE.md

## Commits
- Keep commits small: one logical change per commit (a fix, a feature, a refactor, a doc update).
  Don't mix a refactor with a behaviour change; split unrelated edits into separate commits.
- Use Conventional Commits: `type(scope): summary`
  - `feat` new functionality · `fix` bug fix · `refactor` no behaviour change · `docs` README/comments only
  - `perf` faster, same output · `test` tests only · `build` csproj/nuget/build setup · `chore` anything else
  - scope is the area touched: `core`, `cli`, `gui`, `finder`, `a2l`, `c166`, `refs`, `ecu`
  - summary: imperative, lower case, no trailing period, under ~70 chars
    (`fix(refs): count a reference copied next to the exe only once`)
- Add a body when the why isn't obvious from the summary; wrap at ~72 chars.
- The build must pass at every commit (`dotnet build` at the root builds the whole solution).

## Project
- `Me7Vars.slnx` with three projects under `src/` (.NET 10, no NuGet packages; `nuget.config`
  disables package sources so it builds offline). Shared settings: `src/Directory.Build.props`.
  - `Me7Vars.Core`: class library that gets the data (A2L, disassembly, alignment, references, file formats).
  - `Me7Vars.Cli`: `me7vars` command-line tool.
  - `Me7Vars.Gui`: `me7vars-gui` WinForms app (`Views/`, `Models/`, `Services/`).
- Keep SOLID:
  - Core exposes models (`Models/`) and small interfaces (`Abstractions/Interfaces.cs`), one implementation
    class per responsibility. Disassembly and alignment stay `internal`. Core never touches the console or UI;
    report problems through return values or an injected callback.
  - Front ends depend on the interfaces; concrete classes are created only in each `Program.cs` (composition root).
  - New behaviour = new class implementing an interface, not a switch inside an existing one.
  - Forms only lay out, wire events and show dialogs; filtering, selection and export logic live in GUI `Models/`/`Services/`.
- Reference pairs (bin + A2L) live under `references/` (git-ignored) and are copied next to both exes.
- A change to the analysis or the `.ecu` writer must leave the CLI output byte-identical unless the
  change is meant to alter it: compare `.ecu` and `_report.csv` (default and `--all`) before and after.
