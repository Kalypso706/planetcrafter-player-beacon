# Player Beacon 1.0.1

A standalone suit module for The Planet Crafter on Windows. Built against Steam build 27444506 with BepInEx 5.4.23.6. All assembly references and the three Harmony targets were checked against this installation. In-game and multiplayer testing are still needed.

## Changes in 1.0.1

Map pins are one-third their original width and height. The tip follows facing direction, including when standing still or walking backward. Labels stay steady. The HUD icon and crafting recipe are unchanged. Hosts and guests need the same version because the beacon message now includes heading.

## Install

1. Close the game and back up the world before testing a custom item. Windows saves are in %USERPROFILE%\AppData\LocalLow\MijuGames\Planet Crafter.
2. With BepInEx 5 installed, extract the ZIP into the game folder beside Planet Crafter.exe. Merge the BepInEx folders. The resulting file should be BepInEx\plugins\PlayerBeacon\PlayerBeacon.dll.
3. Install the same version on the host and every guest before joining. Keep just one copy of the DLL per installation.

## Craft and use

At Craft Station T2, look for Player Beacon with a cyan helmet pin. In normal crafting mode it costs one Aluminium, one Silicon and one Iridium. The recipe uses the game's crafting rules, including any existing free-crafting setting. No rover, vehicle blueprint, or other mod is required beyond BepInEx.

Equip it in a free suit slot. Carrying it in your backpack leaves it off. It can be worn alongside a compass. Anyone in the session can see a wearer, even without a module of their own. Other wearers appear by name and distance when you face them with beacons visible. Your own marker appears only on the map. Open a working world map to see named pins for all wearers. This module does not unlock mapping. Names and descriptions for the new item are in English.

## Quick test on a spare world

- Face a landmark and open the map. Turn a quarter turn in place and reopen the map. Check that the tip turns with you and the name stays steady.
- Craft one and confirm the three resources are consumed. Equip it and check your map while moving and zooming.
- Have a guest without a module face you and check your name and distance, then check your map pin. Swap roles. Equip both modules and check for two pins.
- Move far apart, toggle the game's beacon visibility, then unequip one module. Only the remaining wearer should appear. Disconnect and rejoin to check cleanup.
- Save and reload with the mod installed. Check the suit slot and map again.

If the recipe is missing, search BepInEx\LogOutput.log for "Player Beacon" and check for a registration message or errors. Before uninstalling, remove all copies of the item from the world, including storage and guest inventories. Keep a backup from before installation in case the game cannot load custom items after removal.

## Build from source

Install a recent .NET SDK and BepInEx 5 in your game directory. From the repository root, run the following in PowerShell, replacing the example path with your game folder.

```powershell
.\Source\Build.ps1 -Game 'C:\Program Files (x86)\Steam\steamapps\common\The Planet Crafter'
```

The build reads the game and BepInEx libraries from that folder. It writes `BepInEx\plugins\PlayerBeacon\PlayerBeacon.dll` inside the repository. Copy that DLL into the corresponding game folder with the game closed.
