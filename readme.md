# Bannerlord.XmlPreview

Preview and inspect Mount & Blade II: Bannerlord Gauntlet XML prefabs without launching the game. Open a prefab, explore its widget tree, adjust preview data and resolution, and investigate layout, asset, binding, and reference issues.

## Preview examples

These comparisons show what to expect from the preview today. XML previews were captured at 1920 × 1080 using installed Bannerlord assets (v1.4.7; Land Management with v1.5.7) and illustrative Preview Scenario data. The supplied in-game screenshots use different framing and resolutions. Live game backgrounds are replaced with black in the previews; text, values, fonts, and layout can also differ. These examples do not establish pixel-perfect fidelity.

| Screen | In game | XML preview |
| --- | --- | --- |
| **LandManagement** — Preview uses AgricultureEstate v1.4.7.3; estate panels, upgrade cards, icons, and controls. Settlement art, labels, and values differ. | [![Land Management in game](docs/images/previews/land-management-ingame.png)](docs/images/previews/land-management-ingame.png) | [![Land Management XML preview](docs/images/previews/land-management.png)](docs/images/previews/land-management.png) |
| **GameMenuTournamentLeaderboard** — Native; three sample entries, alternating rows, and player highlighting. Portraits and clan banners are absent; this preview is `Partial`. | [![Tournament leaderboard in game](docs/images/previews/tournament-leaderboard-ingame.png)](docs/images/previews/tournament-leaderboard-ingame.png) | [![Tournament leaderboard XML preview](docs/images/previews/tournament-leaderboard.png)](docs/images/previews/tournament-leaderboard.png) |
| **EscapeMenu** — Native; populated pause menu and game-tip panel. The preview uses a different tip, with tip navigation disabled, and omits the campaign map. | [![Escape menu in game](docs/images/previews/escape-menu-ingame.png)](docs/images/previews/escape-menu-ingame.png) | [![Escape menu XML preview](docs/images/previews/escape-menu.png)](docs/images/previews/escape-menu.png) |

Open either image at its original resolution. Text, values, and selections in the previews are sample data.

## Download and install

You need Windows x64 and a local Bannerlord installation for game assets. Game assets are not included. Validation currently covers Bannerlord v1.5.7 (Native and SandBox); other versions may differ.

Download a ZIP from [GitHub Releases](https://github.com/DasNeo/Bannerlord.XmlPreview/releases):

| Package | Choose this when |
| --- | --- |
| `win-x64-self-contained.zip` | You want the included .NET desktop runtime. |
| `win-x64-framework-dependent.zip` | You already have the .NET 10 Desktop Runtime x64 installed and want a smaller download. |

Extract the entire ZIP to a folder and run `Bannerlord.XmlPreview.exe`. Each ZIP has a matching SHA-256 checksum file.

## Open your first preview

1. Start `Bannerlord.XmlPreview.exe`.
2. In the **Bannerlord** field, enter your game installation directory, or use **Browse**. Select **Apply**.
3. Select **Open Prefab** and choose a Gauntlet XML prefab from the game or a mod. For example, open `Modules\Native\GUI\Prefabs\Standard\Standard.Window.xml` inside your Bannerlord installation.
4. Explore the preview and widget tree to inspect layout and Diagnostics. Change the **Preview** width and height to check another resolution.

The prefab can also belong to a mod outside the game folder, such as its source folder. The app looks upwards from the prefab for a folder with a `SubModule.xml` and loads that module's brushes, sprites, images, and DLL for the preview. If the same module is installed, the folder replaces the installed copy, so assets and DLLs that exist only in the installed copy are not found. Diagnostics name the folder that was used.

Assets load directly from installed module TPAC packages. Verified editable mod packages can use their RuntimeDataCache companion; manual DDS export is not required.

## Work on a prefab

Edit the XML in your preferred editor. The app watches loaded dependencies; use **Reload** to request a fresh preview. If loading fails, the **Last Good Preview** remains visible and is marked as stale. Check Diagnostics for the failure before relying on that view.

Use **Scenario** controls to create, save, clone, rename, or delete a Preview Scenario. A scenario preserves preview data, widget states, and resolution so you can return to the same setup. Bindings and list contents are editable in the app. Save changes before switching scenarios.

Scenarios are stored in `%LOCALAPPDATA%\Bannerlord.XmlPreview\Scenarios`. Use **Edit Scenario** to edit JSON for widget states, dynamic image masks, and reference capture settings. To enable editor navigation, set `BANNERLORD_PREVIEW_EDITOR` to an editor executable that accepts `--goto file:line:column`; otherwise source actions copy the location.

## Show a mod's image files

Mods often draw PNG or JPG files with their own widget class and build the path in C#. The preview does not run that code, so such a widget is shown as a labeled placeholder until its binding has a value. In **Bindings**, or in an entry under **Mocks**, open the dropdown of the binding and choose a file from the mod's folder. Clicking the placeholder in the preview lists its binding directly. The preview updates immediately; click **Save** to keep the choice in the scenario.

The dropdown appears on bindings that only the mod's own widget uses, so it can also be offered for a binding that does not hold an image. You can type any other value there. Use **Reload** to list files that were added after opening the prefab.

## Find and edit the bindings of an element

You do not need to know a screen's binding names. Click an element in the preview, or in the **Node Tree**, and **Bindings** lists only the values that affect it: those of its own attributes, and those that show or hide its parents. An element of a list entry lists the fields of that entry. **Show all bindings** returns to the full list.

It also works the other way round. Focus a field under **Bindings** or **Mocks**, and the preview outlines every element that uses it and scrolls to the first one. The selection and the focused field survive the reload after each change, so you can go from field to field with Tab.

- **Fitting editors:** on/off values have a switch, numbers and colors are checked when you enter them, and image paths have a dropdown. A value that has not been chosen yet is shown as **Not set**.
- **Full list:** it is grouped into **Images**, **Visibility**, **Text** and **Other**. Bindings that only list entries use are found under **Mocks** instead. **Only changed** lists what you have set, and the arrow next to a changed value resets it.
- **Hidden elements:** when the selected element is hidden, the panel says so and names the bindings responsible. **Show this** sets them. If something else hides the element, such as a fixed value in the prefab, the panel says that instead and changes nothing.

## Use mocks to populate a preview

Prefabs normally receive text, values, and lists from the game. Supply those values through **Bindings** and **Mocks** to preview different screen states without running a campaign.

- **Bindings** sets shared values such as a screen title, a counter, or a visibility flag. Use **Filter Bindings** to find a field by name or value.
- **Mocks** supplies entries for discovered template lists, such as leaderboard rows or menu buttons. Each entry has its own binding values.

1. Open a prefab and create or select a **Scenario** to save your setup.
2. Expand **Mocks**, find the list you want to populate, and click **Add**. Edit the entry's fields; use **Remove** to delete an entry. Remove all entries to check the empty-list layout.
3. Click outside an edited field to apply its value. The preview reloads automatically. Use the switches for on/off fields.
4. Click **Save** in the Scenario controls to keep both list entries and shared bindings. Save before switching scenarios.

For example, open `Modules\Native\GUI\Prefabs\GameMenu\GameMenuTournamentLeaderboard.xml` and add an entry with `@Name` = `Caladog`, `@RankText` = `1`, `@Victories` = `24`, and `@IsMainHero` = `false`. Add another entry with `@IsMainHero` = `true` to inspect player highlighting. Keep each entry's automatically assigned `@__key` unique.

These values affect the preview only; they do not read or change your saved game. Portraits and other runtime images need separate image inputs and may remain unavailable even when list text is populated.

## Create UIs with AI

**Create UIs with an AI coding agent:** describe your screen and let your agent write XML, render it to an image, inspect the result, and refine the layout. Bannerlord.XmlPreview supplies the visual feedback for that loop.

Give your agent a design brief, a sketch, or an example screen. With terminal access and image viewing, it can:

1. Create or edit Gauntlet XML in your mod.
2. Render a PNG using the CLI and sample preview data.
3. Inspect the image and Diagnostics for clipping, overlap, spacing, and missing assets.
4. Revise the XML and repeat across different data states and resolutions.

Review the images as you go and steer the design with feedback such as “widen the list” or “move the upgrade cost above the button.” Verify the finished screen and its game-side interactions in Bannerlord.

**[Start here: Create Bannerlord UIs with an AI coding agent](docs/guides/create-ui-with-ai.md)** — includes setup, capture commands, and a prompt you can give your agent.

For a reusable agent workflow, install the [Bannerlord UI skill](skills/bannerlord-ui/SKILL.md) using the guide's [installation instructions](docs/guides/create-ui-with-ai.md#optional-install-the-bannerlord-ui-skill).

Both release packages include `Bannerlord.XmlPreview.VisualRegression.Cli.exe` for automatic PNG capture, along with the guide and sample scenarios. The self-contained package includes its runtime; no SDK or source build is needed.

## Compare with a reference

**Compare Reference** opens an image comparison for the current scenario, with reference, actual, side-by-side, overlay, and diff views. Shared zoom and pan help inspect differences. Its uncalibrated default does not certify in-game fidelity.

**Open Comparison Report** opens saved Visual Regression artifacts for the active saved scenario. A Full run includes pixel comparison; a Structure Only report records pixels as `NotRun` and has no image comparison views. See the [Visual Regression workflow](https://github.com/DasNeo/Bannerlord.XmlPreview/blob/master/test-data/visual-regression/README.md) for preparing reference packages and running comparisons.

## Understand preview limits

The preview helps investigate prefabs, but a successful structural check does not establish pixel-perfect agreement with the game. Check the [image fidelity matrix](docs/fidelity/images.md) for verified behavior and known limitations.

- Mod-specific Code Widgets based on a standard type such as `ScrollablePanel` render as that type, without their custom behavior. Others show the loose PNG or JPG they name, or a labeled placeholder. The app reads their base type from the mod's DLL but does not execute its code.
- Images that require live game state need explicit scenario data. Unavailable runtime content remains visibly `Partial`.
- Missing assets or references appear in Diagnostics. Confirm the installation path and relevant module assets when a preview is incomplete.

When reporting a problem, include the game and mod versions, prefab path, Preview Scenario, Diagnostics, and expected behavior. [Report an issue](https://github.com/DasNeo/Bannerlord.XmlPreview/issues).

## Command line

From the extracted application folder:

```powershell
.\Bannerlord.XmlPreview.exe `
  --bannerlord-root "C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord" `
  --prefab "C:\path\to\YourPrefab.xml"
```

| Argument | Purpose |
| --- | --- |
| `--bannerlord-root <path>` | Set the Bannerlord installation directory. |
| `--prefab <path>` | Load a prefab directly. |
| `--diagnostics-out <path>` | Write a Diagnostics snapshot. |
| `--exit-after-load` | Exit after the technical validation run. |

## Development

This project was developed with assistance from AI coding tools. The maintainer is responsible for the published code, testing, and releases.

For building, testing, architecture, and release instructions, see [Contributing](https://github.com/DasNeo/Bannerlord.XmlPreview/blob/master/CONTRIBUTING.md).

## License

Original project code and documentation are licensed under the [MIT License](LICENSE).
Third-party components, game and mod content, and screenshots containing that content are excluded from this grant and retain their respective rights and license terms. See [third-party notices](THIRD-PARTY-NOTICES.md).
