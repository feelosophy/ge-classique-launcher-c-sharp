# GE Classique Launcher (Windows, .NET 8, WPF)

Windows-only game launcher focused on patch downloading and patch application.
The launcher is expected to be placed in the game root folder, for example `D:\Granado Espada\`.

## Features

- Automatic update start on launcher startup.
- One main button with strict behavior:
  - `STOP` while update is active.
  - `START` while idle.
- STOP semantics:
  - Current download is canceled immediately.
  - If patch processing has started for the current zip, it is allowed to finish.
  - The launcher stops before starting the next zip.
- Separate `Play` button.
- Optional auto-start game after updates.
- Dynamic server buttons generated from config.
- Selected server is saved to `launcher_config.json` immediately.
- Timestamped English logs.
- Two progress areas:
  - download progress (overall and current file)
  - patch processing progress for current zip

## Repository Layout

- `GeClassiqueLauncher.App/` - WPF application.
- `GeClassiqueLauncher.Tests/` - xUnit tests for pure logic.
- `launcher_config.example.json` - external config template.
- `tools/iz.exe`, `tools/ez.exe`, `tools/af.exe` - input binaries for bundling into launcher at publish time.

## Bundled Patch Tools

Patch tools are embedded into the launcher executable as resources at build/publish time.

Required input files in repository before publish:
- `tools/iz.exe`
- `tools/ez.exe`
- `tools/af.exe`

Runtime behavior:
- Launcher first checks external tool locations (next to launcher or `tools/` subfolder) for development override.
- If not found, launcher extracts bundled tools from executable resources to a temp directory and uses them.

For production with only two files (`launcher exe` and `launcher_config.json`), make sure real tool binaries are present in repository `tools/` before running `dotnet publish`.

## Configuration

Runtime config file name: `launcher_config.json`.
Location: next to launcher executable.

Use `launcher_config.example.json` as the template.

### Fields

- `servers`: map `serverKey -> baseUrl`.
- `selectedServerKey`: selected server key.
- `gameLanguage`: current game language (`en`, `ru`, extensible).
- `gameExeByLanguage`: map language -> executable name.
- `gameExeArgsByLanguage`: map language -> argument array.
- `autoStartGameAfterUpdate`: auto-start after full successful update.
- `stateFileName`: local state filename.
- `uiText`: optional English labels override.

## Patch Source Format

Each server provides:
- `updater.revision`: ordered list of zip names, one per line.
- Patch archives named `N.zip` where `N` is numeric and non-consecutive is allowed.

Example `updater.revision`:

```text
1.zip
52.zip
53.zip
102.zip
```

## State and Resume Logic

State file path: `<gameRoot>\<stateFileName>`.
State content: one line, last successfully installed zip filename.

Rules:
- Missing or empty state means no patches installed.
- Pending patches are all entries after the state value in revision order.
- State is updated only after:
  - non-IPF copy succeeded
  - all IPF pipelines succeeded
- On next `START`, update resumes from the next patch after the last successful state.

## Update Flow

1. Load `launcher_config.json`.
2. Determine `gameRootDir` from launcher executable location.
3. Download `updater.revision`.
4. Parse ordered zips.
5. Read local state file.
6. Calculate pending zips.
7. Process pending zips sequentially:
   - download with resume/retry/stall timeout
   - apply patch
   - on success: update state and delete downloaded zip
   - on failure: log typed error and stop

Error categories:
- `ConfigError`
- `DownloadError`
- `PatchApplyError`
- `ToolExecutionError`

## Download Behavior

- Sequential downloads only.
- Retry count: 3.
- Stall timeout: 30 seconds without read progress.
- Range resume is attempted when partial file exists.
- If server ignores range support, launcher falls back to full redownload.

## Patch Application Rules

Working directories:
- `<gameRoot>\temp\`
- per zip: `<gameRoot>\temp\<zipBaseName>\`
- extraction: `<gameRoot>\temp\<zipBaseName>\extracted\`

Rules:
- Non-IPF files are copied recursively to game root with overwrite.
- IPF files are never copied directly into game directory.

IPF pipeline for each patch IPF:
1. run `iz.exe` on patch IPF -> expected `<name>.zip`
2. run `ez.exe` on `<name>.zip` -> expected folder `<name>`
3. rename `<name>` -> `<name>-DEU.af`
4. run `af.exe <targetIpfPath> <afFolderPath>`

Target full IPF must exist at:
- `<gameRoot>\ge\<ipfFileName>`

If target IPF is missing, patch apply fails.

## Play Button Rule

`Play` is enabled when:
- no update is running, and
- launcher is considered up-to-date after the latest update check/processing.

Game launch path:
- executable: `<gameRoot>\release\<gameExeByLanguage[gameLanguage]>`
- args: `gameExeArgsByLanguage[gameLanguage]`

Launch uses `ProcessStartInfo` with argument list (no shell command construction).

## Build and Publish

Prerequisites:
- Windows machine with .NET 8 SDK.

Build:

```bash
dotnet build GeClassiqueLauncher.sln -c Release
```

Test:

```bash
dotnet test GeClassiqueLauncher.Tests/GeClassiqueLauncher.Tests.csproj -c Release
```

Publish (framework-dependent, faster startup):

```bash
dotnet publish GeClassiqueLauncher.App/GeClassiqueLauncher.App.csproj -c Release -r win-x64 --self-contained false
```

Publish (single-file, self-contained):

```bash
dotnet publish GeClassiqueLauncher.App/GeClassiqueLauncher.App.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

Single-file tradeoff:
- easier deployment (one main executable),
- may have slower first launch and extraction overhead depending on publish options.

If you need a custom launcher filename:

```bash
dotnet publish GeClassiqueLauncher.App/GeClassiqueLauncher.App.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:AssemblyName=Launcher
```

## Known Limitations

- Resume behavior depends on server support for HTTP Range requests.
- IPF tool output expectations (`<name>.zip`, `<name>` folder) are enforced; if tool output contract differs, adjust `PatchApplier`.
- Placeholder binaries in `tools/` are not usable. Replace them with real binaries before publish.
