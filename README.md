# Building Warning Control

English · [한국어](README.ko.md)

Building Warning Control asks Cities: Skylines II to recheck buildings with **No Pedestrian Access** or zoning-related **Condemned** warnings. After you repair a pedestrian connection or zoning layout, the base game reevaluates the affected building. It keeps the warning if the problem persists.

The mod runs automatically and has no settings panel. Warning labels follow the game language. It looks for up to eight rechecks every 10 seconds and gives each building and warning a five-minute cooldown while the warning persists. Zoning rechecks apply to ordinary buildings that grew in a zoned area.

Install [Building Warning Control on Paradox Mods](https://mods.paradoxplaza.com/mods/170614/Windows).

## Build and install

Use Windows, PowerShell 7, and an installed copy of Cities: Skylines II. The build and checks have been run against game version 1.7.0f1.

```powershell
./build.ps1
./verify-mod.ps1
```

For a non-default game installation, pass `-GamePath 'D:\SteamLibrary\steamapps\common\Cities Skylines II'` to both commands. The verification script checks queue deduplication, retry timing, city transitions, and the order of the game's recheck systems. It uses synthetic inputs and installed game assemblies.

Copy the built `dist/BuildingWarningControl` folder to `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods` and launch the game. To uninstall, exit the game and remove the copied folder.
