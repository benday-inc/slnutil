# slnutil: `survey`, `mergesolutions` and `generatepipelines`

Spec for three new commands in `slnutil` (repo: `benday-inc/slnutil`). Written for Claude Code. Revised to keep the scope small: "pretty good" confidence over completeness.

## Context

A large TFVC estate is being migrated into a handful of Git repositories. One repo can hold 40–60 independent components, each with its own `.sln` in a `sln/` folder, plus copied projects, ASP.NET Web Site projects and .NET Framework solutions. The goal is one build per repo per commit, one version number, everything built from the same commit.

- **`survey`**: walk a repo (or a raw TFVC checkout) and flag the landmines. Run it before the migration, and again afterwards to show the junk didn't come along.
- **`mergesolutions`**: find every solution and generate one `Everything.slnx` that references every project, so MSBuild builds one project graph instead of N solutions one after another.
- **`generatepipelines`**: find every solution and generate Azure DevOps build YAML.

All three share one discovery layer. Build in this order: discovery + `survey`, then `mergesolutions`, then `generatepipelines`.

## Ground rules

- Follow the repo's conventions: one command class per command, deriving from `Command` (`Benday.CommandsFramework` v5), `OnExecute(CancellationToken)`, argument names in `Constants.cs`, `KnownException` for user-facing errors. Look at `FindSolutionsCommand` for the pattern.
- **Every argument is single-valued.** CommandsFramework doesn't support repeated arguments, so there is no `--exclude`.
- Dry run uses the existing `--preview` argument (`Constants.ArgumentNamePreview`).
- Keep the existing target frameworks (`net8.0;net9.0;net10.0`).
- No new NuGet dependencies. Emit YAML and `.slnx` with a string builder, not a library, so output is byte-stable.
- Tests use the repo's conventions (xunit v3, `Benday.Common.Testing`). Build fixture trees **in a temp folder at test time**, not as checked-in files: `.gitignore` ignores `bin/`, `obj/`, `packages/` and `*.pfx`, and a `Foo`/`foo` pair or a 200+ character path can't be checked out on Windows.
- Add a release-notes entry to `Benday.SolutionUtil.ConsoleUi.csproj` and regenerate the README with `update-readme-files-from-generated.sh`.
- Do not commit. Leave the working tree for review.

## Shared: solution discovery

### Parser

The repo has no solution-file parser; `SolutionAnalyzer` and `ListSolutionProjectsCommand` run `dotnet sln list`, which can't see Web Site projects or type GUIDs and needs an SDK installed. Add a small in-process `SolutionFileParser`:

- **`.sln`**: read `Project("{type-guid}") = "Name", "relative\path", "{guid}"` lines. Skip solution folders (`{2150E333-8FDC-42A3-9474-1A3956D46DE8}`). Web Site projects have type GUID `{E24C65DC-7377-472B-9ABA-BC803B73C61A}` and a folder path.
- **`.slnx`**: XML; every `<Project Path="…" />`, at any depth inside `<Folder>` elements.
- Ignore configurations and platforms entirely.
- Never throw on a bad solution file. Record a warning and continue.

Leave `SolutionAnalyzer` as it is; moving it onto the new parser is a possible follow-up, not part of this work.

### Model

```
DiscoveredSolution
  SolutionPath      absolute
  RelativePath      relative to root, forward slashes
  ComponentName
  ComponentFolder   relative path of the folder the component name came from
  Projects          list of DiscoveredProject
  Warnings          list of string

DiscoveredProject
  ProjectPath       absolute; for Web Site projects, the folder
  RelativePath      relative to root, forward slashes
  Name              as the solution names it
  Kind              DotNet (.csproj/.vbproj/.fsproj) | WebSite | DataTools (.sqlproj/.dtproj/.rptproj/.dwproj) | Other
  Exists            false if the solution points at something missing
  IsSdkStyle        true if the project file's root element has an Sdk attribute
```

### Rules

- Search recursively for `*.sln` and `*.slnx`. Skip `.git`, `.vs`, `node_modules`, `bin`, `obj`, `packages`, `TestResults`.
- Skip the tool's own output: `<name>.slnx` at the root (default `Everything.slnx`).
- If a folder has both `Foo.sln` and `Foo.slnx`, use the `.slnx` and warn.
- A project that doesn't exist on disk: keep it with `Exists = false` and warn.
- **ComponentName** is the name of the nearest ancestor folder of the solution file that is not one of `sln`, `src`, `lib`, `app`, `web`, `solution`, `solutions`. Compare whole folder names, ignoring case. `Website/HomeGoQuote/sln/HomeGoQuote.sln` → `HomeGoQuote`. If the solution is at the root, use the solution file name without extension.
- **Name collisions:** process solutions sorted by relative path. If a later solution resolves to a name already taken, suffix it with the parent folder of its component folder (`ClaimBroker-Broker`) and warn.

## Command 1: `survey`

```
slnutil survey [--rootdir <path>] [--output <csv path>]
```

A read-only scan for things that will hurt during or after the migration. One hit per file or folder.

- Stdout: a count per kind, sorted by count descending, then the number of files scanned.
- `--output`: a CSV with one row per hit: `Kind,Path,Detail`. Path is relative to the root with forward slashes.
- Skip `.git`, `.vs` and `node_modules`. Do **not** skip `bin`, `obj` or `packages`; those are what we're looking for.
- Read file contents only where the detection rule needs it (project files, `.sln` files, config files). Everything else goes by name, size and folder structure.
- One pass over the tree; no spawned processes. It should cope with a few hundred thousand files.
- Exits 0 whatever it finds. Fails only if `--rootdir` doesn't exist.

| Kind | Detection | Detail |
|---|---|---|
| `WebSiteProject` | Folder with a `web.config` plus at least one `.aspx`/`.asmx`/`.ashx`/`.svc`, and no `.csproj`/`.vbproj` in that folder | Which of `Bin`, `App_Code`, `*.refresh` are present |
| `NonSdkProject` | `.csproj`/`.vbproj`/`.fsproj` whose root element has no `Sdk` attribute | |
| `PackagesCheckedIn` | Folder named `packages` containing `*.nupkg` files or subfolders | |
| `PackagesConfig` | `packages.config` | |
| `BuildOutputCheckedIn` | `bin` or `obj` folder containing files, next to a project file | File count |
| `SccBinding` | `*.vssscc` or `*.vspscc`; a project file containing `<Scc`; a `.sln` containing `TeamFoundationVersionControl` | |
| `Unbuildable` | `.vbp` (VB6), `.vdproj` (setup project), `.wdproj` (web deployment project) | Extension |
| `KeyInSource` | `.snk`, `.pfx`, `.p12` | |
| `SecretFile` | `web.config`, `app.config` or `appsettings*.json` matching `(password\|pwd)\s*=\s*[^;"'\s]` (case-insensitive) | Never the value |
| `LongPath` | Relative path over 200 characters | Length |
| `CaseCollision` | Two entries in the same folder whose names differ only by case | The other name |
| `LargeFile` | Over 50 MB | Size in MB |
| `DuplicateProject` | Same project file name at two or more paths; one row per path | Number of copies |

## Command 2: `mergesolutions`

```
slnutil mergesolutions [--rootdir <path>] [--name Everything] [--filters] [--preview]
```

Writes `<rootdir>/<name>.slnx` referencing every project in every discovered solution.

- **Dedupe by project path**, ignoring case. A project referenced by several solutions appears once.
- **One `<Folder Name="/ComponentName/">` per component.** A project that belongs to several components goes in the alphabetically first one; warn with the others' names.
- **Web Site projects are left out** (the `.slnx` format can't hold them) and listed in the summary.
- **Missing projects are left out** and warned about.
- No configuration or platform entries; let the defaults apply.
- Deterministic ordering (components alphabetically, projects by relative path), forward-slash paths relative to the `.slnx`.
- **`--filters`** also writes `<name>.<ComponentName>.slnf` per component, next to the `.slnx`:
  ```json
  { "solution": { "path": "Everything.slnx", "projects": [ "Website/HomeGoQuote/lib/HomeGoQuote.Core.csproj" ] } }
  ```
- Re-running overwrites its own output files (the `.slnx`, and the `.slnf` files when `--filters` is given). It never touches anything else.
- **`--preview`** prints the components, project counts, Web Site exclusions and warnings, and writes nothing.
- Summary at the end: solutions found, unique projects, components, Web Site projects left out, warnings.
- Fails if `--rootdir` doesn't exist or no solutions were found. Warnings don't change the exit code.

## Command 3: `generatepipelines`

```
slnutil generatepipelines [--rootdir <path>] [--mode single|jobs] [--solution <path>]
                          [--output <dir>] [--vmimage windows-latest]
                          [--configuration Release] [--preview]
```

Azure DevOps only. Writes two files under `--output` (default `<rootdir>/.pipelines`):

- `build.yml`: the pipeline
- `templates/build-solution.yml`: a jobs template that builds one solution

### Modes

- **`single`** (default): one job that builds one solution: `--solution`, or `Everything.slnx` at the root. If neither is available, fail with a message saying to run `mergesolutions` first. If the solution contains a Web Site project, fail. Publishes one artifact named `build`.
- **`jobs`**: one job per discovered solution, all in one stage, no dependencies between them. Each job publishes an artifact named after its component. **Solutions that contain a Web Site project are skipped** and listed in the summary.

Both modes call the template with `- template: templates/build-solution.yml` under `jobs:`.

### Template parameters

`solution`, `artifactName`, `buildMode` (`msbuild` | `dotnet`), `configuration`, `vmImage`, `artifactSourceFolder`.

### Build mode

- **msbuild** if any project is not SDK-style, or is `DataTools` or `Other`. Uses `VSBuild@1` with `/restore /p:RestorePackagesConfig=true /p:Version=$(Build.BuildNumber)`. If `DataTools` projects are present, add a YAML comment saying SSIS/SSRS/SSAS projects need the matching Visual Studio workload, which hosted agents don't have.
- **dotnet** otherwise. Uses `UseDotNet@2` (10.x), then `dotnet build <solution> -c <configuration> -p:Version=$(Build.BuildNumber)`.

### Artifacts

Copy `**/bin/<configuration>/**` from the artifact source folder (the component folder in `jobs` mode, the root in `single` mode) and publish with `PublishPipelineArtifact@1`. No per-project publish step.

### Versioning and triggers

- `name: $(Date:yyyy.M.d)$(Rev:.r)` at pipeline level, so every artifact from a run carries the same number.
- `trigger:` on `main`, `pr:` on `main`. No path filters, no schedules.

### Output rules

- Every generated file starts with `# generated by slnutil generatepipelines -- edits will be overwritten`.
- On re-run, overwrite only files that start with that line. Skip and warn on any that don't.
- **`--preview`** prints each file's path and content and writes nothing.
- Summary: files written and skipped, solutions covered, build mode per solution, solutions skipped for Web Site projects, warnings.

## Tests

One fixture builder creates the tree in a temp folder. Assert:

- **Discovery:** component names (including the root-level and collision cases), `.slnx` preferred over `.sln`, Web Site projects parsed from a classic `.sln`, missing projects flagged, and a malformed solution file warned about rather than thrown.
- **`survey`:** each kind in the table is found at least once in a fixture built to contain it; the `SecretFile` value never appears in stdout or the CSV; the CSV has one row per hit.
- **`mergesolutions`:** a duplicate project appears once, in the alphabetically first component; the Web Site project is left out and reported; `--filters` writes one `.slnf` per component with the right projects; a re-run doesn't pick up `Everything.slnx` as a solution; golden-file comparison of the `.slnx`.
- **`generatepipelines`:**
  - `jobs` mode: one job per solution; msbuild mode for the non-SDK and `.sqlproj` solutions, dotnet mode for the SDK-style ones; the Web Site solution skipped.
  - `single` mode: fails with the `mergesolutions` hint when `Everything.slnx` is missing; with it, one job.
  - A file without the marker line is skipped, with a warning.
  - Golden-file comparison of the YAML.

## Out of scope

Deliberately dropped to keep this small. Each can be added later on top of the same discovery layer.

- GitHub Actions output.
- `split` mode (one pipeline per component with path-filtered triggers). If build volume becomes a problem, first try `single` mode on `Everything.slnx`.
- Building Web Site projects, and the classic `.sln` output that would include them.
- `--exclude`, `--component-depth`, `--template`, `--pool`, and a configurable trigger branch.
- Per-component artifacts in `single` mode.
- Deploy stages and running tests.
- Finding projects that aren't in any solution.
- Anything that talks to Azure DevOps. Files in, files out.

## To verify during implementation

- That `dotnet build` and Visual Studio accept a `.slnf` pointing at a `.slnx` on the SDK versions we target. If not, mention it in the command's help text.
- That `VSBuild@1` with `/restore /p:RestorePackagesConfig=true` restores `packages.config` projects in a `.slnx` on `windows-latest`. If not, fall back to a `NuGetCommand@2` restore step.
