# NE RP — GTA V iOS roleplay systems

NE RP is a ScriptHookVDotNet mod for the GTA V iOS/VPORT runtime. It runs inside the existing GTA iFruit phone; it is not an IPA or a standalone app.

## Phone app and HUD

- Home-screen app label: `NE RP`.
- Replaces the old Save tile with the supported GTA Multiplayer home-screen tile.
- Minimalist custom HUD is drawn along the bottom edge of the gameplay screen.
- HUD shows in-game date/time, district, cash, bank balance, hunger, thirst, level and wanted level.
- HUD can be toggled in NE RP Settings.

## Roleplay systems currently implemented

- Character profile: identity label, level, XP, occupation, health, needs and wanted status.
- Economy: cash, bank balance, dirty-cash ledger, $500 / $5,000 deposits and withdrawals, transaction history.
- Work: delivery driver, taxi driver and mechanic occupations; GPS task destinations, completion checks, payouts and XP.
- Housing: rent a room for $250 per in-game day, purchase a starter property for $25,000, save residence state and set a home waypoint.
- Vehicles: register the current vehicle, issue a driving licence, repair the current vehicle and refuel it.
- Inventory and needs: water/food stock, purchases, consumption, hunger/thirst/energy/stress simulation.
- Documents: citizen ID, licence, vehicle registration and residence status.
- Contacts: NE RP dispatch, bank, medical and mechanic contacts added to the native GTA phonebook.
- Messages: send a character status SMS into the native phone inbox.
- City services: emergency request logging, taxi/mechanic requests, paid medical restoration and police fine payment.
- Persistence: character, progression, economy, job, inventory, residence, vehicle registration and HUD setting saved to `scripts/NE-RP.ini`.
- Runtime log: `scripts/NE-RP.log`.

## Important technical boundaries

The home-screen icon uses GTA's built-in Multiplayer artwork because iFruit Jailbreak only supports the game's existing home-screen tile art. The app is renamed NE RP and no longer uses the Save icon. A unique image with literal RP lettering needs a custom Scaleform/texture replacement; it cannot be supplied by the existing app registration API alone.

This is an offline single-player RP layer. Phone contacts and SMS use native GTA phone systems, but dispatch, taxi/mechanic NPC dispatch, multiplayer synchronization, persistent world NPC schedules, property interiors, and server-authoritative roleplay are not implemented in this build. Housing and vehicle ownership are saved as profile records; the starter home is represented by a map waypoint rather than a custom interior.

## Install

Copy `NE-RP.dll` into `Documents/GTAV/scripts/`. Keep the already-installed `iFruit Jailbreak.dll` and ScriptHookVDotNet dependency in the same scripts folder. Remove the older `SHWEZOV-RP-PHONE.dll` so two copies do not register the same phone app.

## Compatibility

Target: GTA V Legacy 1.0.3889.0 / VPORT, ScriptHookVDotNet 3.x, iFruit Jailbreak.
