# Mappy Atlas Config Switcher

Run Build.ps1 on Windows with .NET Framework 4.8 to test the profile switch and build MappyAtlas-Config.exe beside the repository. The utility is separate from the plugin ZIP.

1. Disable all copies of Mappy Atlas in Dalamud or close FFXIV. The utility cannot check plugin state inside a running game.
2. Click **Бэкап и чистый запуск**. Enable Atlas to generate fresh settings.
3. Disable Atlas again. Click **Вернуть мои настройки** and re-enable Atlas.

The utility moves only the MappyAtlas folder under %APPDATA%\XIVLauncher\pluginConfigs. Both dev and repository installations can use this folder. It does not change the plugin version or game files.

Backups are kept under %APPDATA%\XIVLauncher\MappyAtlasBackups. Original holds the active restore point. Dated Backup folders preserve your original files and Test folders preserve the test data. These folders are never automatically pruned. Keep them private.
