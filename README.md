# Mappy Atlas

**English** · [Русский](README.ru.md)

![Mappy Atlas demo — zooming between local and regional maps](docs/demo.webp)

Mappy Atlas is a map replacement for Final Fantasy XIV and Dalamud. I originally built it for personal use. **Inspired by OpenMap for WoW Forever**, this fork of Mappy lets you explore a region, zoom into a zone and preview where a ferry, airship or chocobo will take you.

**0.5.7 · experimental · Windows · Dalamud API 15**

This is an independent community fork. Please report Atlas issues here instead of contacting the upstream maintainers.

Choose English or Russian in the **Language / Язык** tab. Hover over a control for help. In **Map Functions → Map transitions**, **Restore defaults** resets only transitions. **Restore saved** retrieves the values from before your first edit. **Save preset** replaces that snapshot.

## Install

1. Install XIVLauncher and enable Dalamud. Disable Mappy, Gratis and other map replacements before loading Atlas.
2. If you installed Atlas manually, disable the dev copy and remove its DLL path from **Dev Plugin Locations**.
3. Open **/xlsettings → Experimental → Custom Plugin Repositories**. Paste the following URL, click **+** and save.

   `https://raw.githubusercontent.com/ravingrabb/MappyAtlas/main/pluginmaster.json`

4. Open **/xlplugins → All Plugins**, search for **Mappy Atlas** and click **Install**. Press **M** to open the map. Use the plugin installer to check for updates. This feed includes experimental releases.

### Manual installation

1. Complete step 1 above.
2. In this repository’s **Releases**, download the **MappyAtlas-0.5.7.zip** binary asset. Extract the entire archive into a permanent folder. The automatic GitHub source archives require a build.
3. In FFXIV, open **/xlsettings → Experimental → Dev Plugin Locations**. Add the full path to **MappyAtlas.dll**, click **+** and save.
4. Open **/xlplugins → Dev Tools → Installed Dev Plugins**, enable **Mappy Atlas** and press **M**. If prompted about spoilers, hold Ctrl + Shift while clicking **I understand**.

For updates, disable Atlas, replace the extracted files in the same folder and re-enable it. To revert, disable Atlas, remove the dev path and enable your previous map plugin.

## Explore the map

| Action | Result |
| --- | --- |
| Click a region name on the world map | Fit the whole region. The wheel only zooms the world map. |
| Scroll over a region or zone | Zoom between map levels. Reverse the wheel immediately to go back. |
| Click a zone, exit arrow or destination label | Open the destination. A gold pulse marks a matched entrance. |
| Click a quest | Focus its location when the client supplies a matching target. |
| Hover a supported transport icon | See destinations. Click to preview a single route or choose from a list. No travel or payment occurs. |
| Click an aetheryte | Review the current gil quote. Only **Yes** requests teleportation. |
| Back | After an exit or transport preview, restore the previous map, zoom and position. Closing the map clears the history. |

Enable **Map Functions → Transport → Show transport routes**. **Only on hover** is on by default. On regional maps, gold dots mark chocobos, blue dots mark boats and purple dots mark airships. Turn off **Transport dots on region maps** to hide all regional stops and route lines. The colors match the destination list. Lines show suggested connections to stops, departure labels or nearby exits. A “via” name identifies the first intermediate map. When no exit is known, use the destination preview. The actual ride may differ.

Click a gold neighboring region name to open the full region. The reverse connection pulses for four seconds when a matching marker is available.

**Zoom Options** controls quest zoom, icon sizes, glow and label size. **Map transitions** controls the zoom thresholds (0.520, 1.830, 0.900 by default) and the zoom-based local blend. Disable **Lock Center on Map** if you want to focus on arrival points.

## Coverage and limitations

- 18 region maps and 81 linked local maps in the tested game data. Alignment is approximate. Multiple entrances are matched by spatial order.
- Example: click Sweetbloom Pier in East Shroud to see Westshore Pier in Old Gridania. The return pier has multiple destinations.
- 90 porter stops, 29 ferry departure markers and 7 airship departure markers. Porter destinations come from the client tables. Ferry and airship links are curated. See the [official Gold Saucer travel guide](https://eu.finalfantasyxiv.com/lodestone/playguide/contentsguide/goldsaucer/).
- Routes are previews. They may require story progress or unlocked stops. Coverage is partial and the plugin does not check personal eligibility. Coordinates and English names were checked against game data. In-game rendering and every route have not been independently verified.
- English is the default for Atlas prompts. Russian prompts follow Cyrillic game data. Most settings are in English. No translation patch is required.

Square Enix prohibits third-party tools. See its [official notice](https://na.finalfantasyxiv.com/lodestone/topics/detail/36c4d699763603fadd2e61482b0c5d56cb2e4547) before installing.

## Build and test

Use Windows, .NET 10 SDK and the Dalamud API 15 development assemblies in the XIVLauncher dev directory. KamiLib is included. From the repository root in PowerShell run

~~~powershell
dotnet build Mappy/Mappy.csproj -c Release -p:Platform=x64
dotnet run --project tests/Routes.csproj -- "D:\Games\FFXIV\game\sqpack"
~~~

Replace the example path with your local game data directory. The test reads English data without launching the game. The DLL and dependencies are in **Mappy/bin/x64/Release**. Keep the complete set of DLLs and JSON files together.

## Credits and license

Based on [Mappy by MidoriKami and harbingerftw](https://github.com/harbingerftw/Mappy/tree/37bb2d1c1eb4a3af068b210825d228042c93e1ec) and [MappyLib](https://github.com/harbingerftw/MappyLib/tree/da6ab37ee3e63978673d1eee1f683b42d3e85960). Atlas changes include map transitions, labels, quest and travel interactions, and route previews. [GNU AGPL v3 or later](LICENSE) · [KamiLib license](KamiLib/LICENSE). Map textures are loaded from your local game installation.
