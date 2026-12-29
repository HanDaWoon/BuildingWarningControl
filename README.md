# Building Warning Control

English · [한국어](README.ko.md)

Building Warning Control asks Cities: Skylines II to recheck buildings with **No Pedestrian Access** or zoning-related **Condemned** warnings. It is for buildings that still show a warning after you repair the pedestrian connection or zoning layout. The game's own systems recheck each candidate and keep the warning if the building still fails validation.

Install [Building Warning Control on Paradox Mods](https://mods.paradoxplaza.com/mods/170614/Windows), enable it in your playset, and open your city. The mod runs automatically and has no panel or settings menu. Warning labels follow the game's language.

## Common use cases

- **No Pedestrian Access after a road edit.** Restore the connection between the building's entrance and the pedestrian network, then let the simulation run. If the icon is still present, the mod requests another check for eligible entrances on that building.
- **Condemned after moving a road or repainting zoning.** Restore suitable zoning and the road connection for the existing lot. The mod can then ask the game to check the lot again if it is a standing, zoned building that still carries the warning.

## Which warnings are rechecked

| Warning | Game check requested |
| --- | --- |
| **No Pedestrian Access** | Rechecks the building's pedestrian entrance connections. Pedestrian spawn locations that the game is moving are skipped for that pass. |
| **Condemned** | Rechecks the game's lot and zoning conditions on ordinary buildings that grew in a zoned area. Signature buildings, abandoned or destroyed buildings, and buildings being placed or deleted are excluded from this check. |

The mod queues rechecks through the same game systems that handle road and zoning updates. Other alerts, including new park alerts and placement warnings, continue to be handled by the game.

Once a city loads, the mod checks for warnings every 10 seconds of real time while its game update phase is running. Each scan attempts at most eight building-and-warning pairs. Multiple icons of the same kind for one building share a slot. The oldest eligible warnings go first, including retries that have finished their cooldown. A warning that persists becomes eligible again after five minutes. Once the mod observes that it has cleared, a later recurrence is eligible for a new attempt.

## Compatibility and removal

Building Warning Control **1.0.3** was built and tested against **Cities: Skylines II 1.7.0f1**. The scan reads icon data in batches and looks up buildings only for the two supported warnings. You can enable it for an existing city or a new one. The recheck queue and retry history are kept in memory and reset when you load a city. To stop automatic rechecks, remove it from your playset or close the game and remove the manually installed folder. There are no mod options or saved mod state to restore before removal.

## Troubleshooting

- If a warning stays, first check the underlying connection or zoning. A successful recheck request still leaves the icon visible when the game finds a real problem.
- Give the simulation time to run after editing the road or zoning. A recent attempt enters the five-minute cooldown, and a large queue can take several scans.
- To confirm the mod is active, look for `[BuildingWarningControl] Loaded` in `Player.log` in the game's user data folder. The first scan and scans that submit rechecks also include a `Found ... building warnings. Requested ...` line. Those counts show the observed warning and recheck activity. The game determines the validation result.
- In a report, include the game and mod versions, the warning name, what you changed, and the relevant log lines.

## Build and install

Use Windows, PowerShell 7, and an installed copy of Cities: Skylines II. The build and checks have been run against game version 1.7.0f1.

```powershell
./build.ps1
./verify-mod.ps1
```

For a non-default game installation, pass `-GamePath 'D:\SteamLibrary\steamapps\common\Cities Skylines II'` to both commands. The verification script checks queue deduplication, retry timing, city transitions, and the order of the game's recheck systems. It uses synthetic inputs and installed game assemblies.

Copy the built `dist/BuildingWarningControl` folder to `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods` and launch the game. Keep one active copy in the playset if you've also installed the Paradox Mods release.
