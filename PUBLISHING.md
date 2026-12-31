# Publishing Mappy Atlas

**GitHub About**

Originally built for personal use. Inspired by OpenMap for WoW Forever. A Dalamud map plugin for FFXIV with zoomable regions, quest focus and transport previews.

**Topics**

ffxiv, final-fantasy-xiv, dalamud, dalamud-plugin, mappy, openmap, wow-forever, maps, xivlauncher

**Publishing the Dalamud feed**

1. Push the source tag with `git push origin v0.5.4`. Create a public [GitHub pre-release](https://github.com/ravingrabb/MappyAtlas/releases/new) for that tag and attach `MappyAtlas-0.5.4.zip`. Publish it before pushing the feed.
2. The first pluginmaster.json is already generated. For future releases run `./Update-Repository.ps1 ../MappyAtlas-0.5.4.zip` in PowerShell with the new archive name. Use a new version for every binary change. The script expects 0.x.y.0 in the manifest and v0.x.y on GitHub.
3. Verify that DownloadLinkInstall downloads the intended ZIP while signed out. Commit any changed pluginmaster.json and run `git push origin main`.
4. Check the raw URL in README.md and test installation in Dalamud. GitHub pre-releases listed here are available to everyone using this feed.

**Maintaining the fork**

Keep changes in Git commits. Stay on 0.x until a stable release is explicitly planned. Build and run the route checks described in README.md before tagging. For each binary archive include the Release DLLs, JSON files, both README files and both license files. Archive only tracked files for the source distribution. Never include local game data or plugin settings.
