# Development guide

`Bannerlord.XmlPreview` is a WPF tool for loading, expanding, and rendering Bannerlord Gauntlet prefabs from XML. It provides an inspectable preview for investigating layout, asset, binding, and reference issues without launching the game.

## Solution

Open `Bannerlord.XmlPreview.sln` from the repository root. Production projects are under `src/`; automated test projects are under `tests/`. The [repository layout](../../CONTRIBUTING.md#repository-layout) also identifies shared fixtures, tools, and build output.

- `src/Bannerlord.XmlPreview/Bannerlord.XmlPreview.csproj`: WPF host, DI, UI, and startup arguments
- `src/Bannerlord.XmlPreview.Core/`: generic loading, rendering, node, and Diagnostics logic
- `src/Bannerlord.XmlPreview.Bannerlord/`: Bannerlord-specific adapters, assets, and preview data
- `src/Bannerlord.XmlPreview.DemoData/`: deterministic preview data
- `tests/Bannerlord.XmlPreview.Tests/`: application contract and Diagnostics tests
- `src/Bannerlord.XmlPreview.VisualRegression/`: scenarios, snapshots, capture, comparators, reports, and Baseline Acceptance
- `src/Bannerlord.XmlPreview.VisualRegression.Cli/`: compare, capture, accept, calibrate, and benchmark commands
- `tests/Bannerlord.XmlPreview.VisualRegression.Tests/`: comparison, capture, and workflow tests, plus nine Native cases

Core remains generic. Bannerlord names and semantics belong in the adapter. Mod-specific executable widget code is not loaded; see [ADR 0001](../adr/0001-do-not-execute-mod-code-widgets.md).

Run commands below from the repository root. See [Contributing](../../CONTRIBUTING.md) for prerequisites and the repository layout.

## Create a release

In GitHub, open **Actions → Create Release → Run workflow**, select the branch or tag to release, enter a version tag such as `v0.1.0-preview.1`, and choose whether it is a prerelease (default: yes). The workflow runs only when dispatched manually; pushes and tags do not trigger it. The workflow must be present on the default branch to appear in the manual-run UI.

The workflow builds and tests Release, runs the nine portable Structure Only cases, and creates a GitHub release with two Windows x64 ZIPs, both using ReadyToRun:

- `Bannerlord.XmlPreview-<tag>-win-x64-framework-dependent.zip`: smaller download; requires **.NET 10 Desktop Runtime x64** installed separately.
- `Bannerlord.XmlPreview-<tag>-win-x64-self-contained.zip`: larger download; includes the .NET desktop runtime.

Choose one ZIP, extract it, and run `Bannerlord.XmlPreview.exe`. Each ZIP has a matching SHA-256 checksum and includes third-party notices/licenses and the fidelity matrix, but no game assets. A new tag points to the selected run's commit; an existing tag must already point to that commit. Existing releases are not overwritten. The built-in GitHub token supplies release permissions; no extra secret is required.

Both ZIPs also include `Bannerlord.XmlPreview.VisualRegression.Cli.exe`, the [AI UI creation guide](../guides/create-ui-with-ai.md), and sample scenarios under `docs/images/previews/scenarios/`. The workflow publishes the desktop app and CLI into the same folder with the same version, runtime variant, and ReadyToRun setting; their shared dependencies and runtime are included once. It checks the CLI entry-point files and runs `--help` for both variants before archiving. The self-contained CLI needs no separately installed .NET runtime or SDK; the framework-dependent CLI uses .NET 10 Desktop Runtime x64.

### Mirror releases to Nexus Mods

**Create Release** can also upload each package to its own file on the Nexus Mods page. Each upload waits for approval. It uses the official [Nexus Mods upload action](https://github.com/Nexus-Mods/upload-action), which is still in beta and uses the v3 API.

One-time setup:

1. Create a Nexus Mods API key at <https://www.nexusmods.com/settings/api-keys>.
2. In **Settings → Environments**, create an environment named `nexus`. Add yourself under **Required reviewers** and add the key as the environment secret `NEXUSMODS_API_KEY`. If you limit deployment branches, allow every ref you release from (for example `master` and `v*` tags). The workflow will not upload if the environment has no required reviewers.
3. For each package you want to mirror, upload its ZIP by hand once. The API can add versions to a file that already exists, but it cannot create new files.
4. Copy the file ID from **Files → Advanced** on the mod page, or from the file's edit menu on **Manage Files**.
5. Add it to [`.github/nexus-files.json`](../../.github/nexus-files.json) on the default branch. Keys are package variants:

   ```json
   {
     "files": {
       "self-contained": { "file_id": 12345, "update_mod_version": true },
       "framework-dependent": { "file_id": 12346, "category": "optional" }
     }
   }
   ```

   `category` defaults to `main`. Set `update_mod_version` to `true` on one variant at most, because the mod page has only one version field.

After the GitHub release is created, the `nexus-target` job reads the mapping from the default branch. If no variant is mapped, nothing is uploaded and no approval is requested. Each mapped variant has its own `nexus` job, and each one waits for approval. Once approved, the job checks the ZIP from this run against its SHA-256 checksum. It then uploads the ZIP as a new version of the mapped file and archives the previous version. The Nexus version is the tag without the `v`, for example `0.1.0-preview.1`. The display name is `Bannerlord.XmlPreview V<version> Runtime Included` for the self-contained package and `... Runtime Required` for the framework-dependent one. Prereleases are mirrored too, so reject the approval if a build should stay on GitHub only. Only the approved job sees the API key, and that job has read-only repository access.

## Technical regression

Build/test/start commands are in [Contributing](../../CONTRIBUTING.md). App controls and command-line arguments are in the [README](../../readme.md).

Run automated authoring tests and the six installed Structure Only comparisons (two image cases and four SandBox cases):

```powershell
./tools/run_installed_validation.ps1 `
  -BannerlordRoot 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord'
```

This runs the solution tests, nine portable renderer cases, installed package assertions, and all four installed structural targets. The [image scenarios](../../test-data/visual-regression/m3-scenarios/README.md) explain explicit provider data, active asset module scope, Diagnostics and runtime-only limits. `-PublishFidelity` updates the local fidelity matrix only after validation passes.

`run_installed_validation.ps1` replaces the former M3 and M4 commands and writes
evidence under `artifacts/installed-validation/` by default. Historical extraction
and TPAC investigation tools are retained in [tools/archive](../../tools/archive/README.md).
The standalone widget coverage reporter was retired; preview Diagnostics and
Behavior Traces describe the current Behavior Graph.

Tests use xUnit.net v3 with `xunit.v3.mtp-off`, the Visual Studio adapter, and
Microsoft.NET.Test.Sdk. This preserves VSTest-based `dotnet test --filter` and
`--logger` commands on .NET 10, including the load measurement script. The default
`xunit.v3` package enables Microsoft Testing Platform and requires different test
runner configuration and commands.

For interactive authoring checks, use the [manual testing guide](../testing/m4-steps-to-repeat.md). It includes a disposable fixture, expected outcomes, and a result sheet. For the leaderboard-specific layout and font checks, see [Tournament Leaderboard regression](../testing/tournament-leaderboard.md).

Phase 9 checks six curated fixtures. `Complete` indicates success; timeouts, process failures, missing Diagnostics, `Partial`, and `Failed` produce a nonzero aggregate exit code. Per-fixture Diagnostics and `summary.md` are preserved even when validation fails.

`tools/open_phase0_fixture.ps1` and `tools/run_phase9_validation.ps1` use the checked-in dashboard layout at [`fixtures/AgricultureEstate/GUI/Prefabs/LandManagement.xml`](../../fixtures/AgricultureEstate/GUI/Prefabs/LandManagement.xml) for the `land-management` fixture. Its provenance and dependencies are described in the [fixture documentation](../../fixtures/README.md).

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\run_phase9_validation.ps1 `
  -PerFixtureTimeoutSeconds 30 `
  -OutputRoot C:\path\to\m0-validation
```

Diagnostics include `CompletionStatus`, `TruncationReason`, `RootActual`, `ElementLayout`, and phase timings. This run performs technical validation; visual acceptance is assessed separately.

## Architecture and planning

- [Glossary](../../GLOSSARY.md)
- [Roadmap](../roadmap.md)
- [Milestone plans](../implementation-plans/README.md)
- [Architecture decisions](../adr/)
- [Image fidelity matrix](../fidelity/images.md).
- [Visual Regression workflow](../../test-data/visual-regression/README.md): nine scenarios, portable CI, Reference Packages, and CLI commands.

Key entry points are `src/Bannerlord.XmlPreview/App.xaml.cs`, `src/Bannerlord.XmlPreview/ViewModels/MainWindowViewModel.cs`, `src/Bannerlord.XmlPreview.Core/Services/PrefabLoader.cs`, `src/Bannerlord.XmlPreview.Core/Services/PrefabRenderer.cs`, and `src/Bannerlord.XmlPreview.Core/Rendering/PrefabRenderContext.cs`.
