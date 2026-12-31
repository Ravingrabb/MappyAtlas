# Publishing Mappy Atlas

**GitHub About**

Originally built for personal use. Inspired by OpenMap for WoW Forever. A Dalamud map plugin for FFXIV with zoomable regions, quest focus and transport previews.

**Topics**

ffxiv, final-fantasy-xiv, dalamud, dalamud-plugin, mappy, openmap, wow-forever, maps, xivlauncher

**First publication**

Create an empty GitHub repository. Run these commands from the local repository after replacing YOUR-ACCOUNT with your GitHub login.

~~~powershell
git remote add origin https://github.com/YOUR-ACCOUNT/MappyAtlas.git
git push -u origin main
git push origin v0.5.4
~~~

Create a GitHub pre-release for v0.5.4. Attach MappyAtlas-0.5.4.zip as the binary asset. Keep the corresponding source tag public. GitHub renders README.md by default. Both language links are relative.

**Maintaining the fork**

Keep changes in Git commits. Stay on 0.x until a stable release is explicitly planned. Build and run the route checks described in README.md before tagging. For each binary archive include the Release DLLs, JSON files, both README files and both license files. Archive only tracked files for the source distribution. Never include local game data or plugin settings.
