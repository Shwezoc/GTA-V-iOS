# NE RP — GTA V iOS roleplay mod

NE RP is a ScriptHookVDotNet mod for the GTA V iOS/VPORT runtime. It runs inside the existing GTA iFruit phone; it is not an IPA or standalone app.

## Branding and HUD

- App label: **NE RP**.
- The previous Save tile has been replaced by GTA's supported Multiplayer tile.
- Minimalist custom HUD is drawn along the bottom edge of the gameplay screen.
- HUD: in-game date/time, district, cash, bank, health, hunger, thirst, level and wanted level.
- HUD can be toggled from NE RP Settings.

## Systems implemented in this build

- Character profile: identity label, level, XP, occupation, health, needs and wanted status.
- Economy: cash, bank balance, dirty cash, deposits/withdrawals, transaction history and laundering ($500 dirty cash -> $350 bank).
- Work: delivery driver, taxi driver and mechanic; GPS destinations, distance validation, payouts and XP.
- Crime/gangs: Grove Street Families, Ballas and Los Santos Vagos affiliation; illegal GPS deliveries, dirty-cash rewards, gang reputation and wanted-level risk.
- Housing: room rental ($250 per in-game day), starter home purchase ($25,000), residence persistence and home waypoint.
- Vehicles: current-vehicle registration ($500), driving licence, repair ($500) and refuelling ($250).
- Inventory and needs: water/food stock, purchases, consumption, hunger/thirst/energy/stress simulation.
- Documents: citizen ID, licence, vehicle registration and residence status.
- Contacts: NE RP Dispatch, Bank, Medical and Mechanic contacts in the native GTA phonebook.
- Messages: character status SMS through the native GTA inbox.
- City services: emergency/mechanic dispatch notifications, paid medical restoration and police fine payment. Taxi dispatch remains native GTA.
- Persistence: character, progression, economy, job, crime affiliation, dirty cash, inventory, residence, vehicle registration and HUD settings saved to `scripts/NE-RP.ini`.
- Runtime log: `scripts/NE-RP.log`.

## Technical limits

The app uses GTA's built-in Multiplayer home-screen tile because iFruit Jailbreak only accepts the game's existing home-screen artwork. The app name is NE RP and the old Save tile is no longer used. A bespoke image with literal RP lettering requires a custom Scaleform/texture replacement, beyond the app registration API.

This is an offline single-player RP layer. Contacts/SMS use native GTA phone systems, but live multiplayer synchronization, server-authoritative identity/economy, dispatch NPCs, taxi/mechanic NPC dispatch, custom property interiors, and persistent NPC schedules are not part of this package. The starter home is represented by a map waypoint, not a custom interior.

## Install

Copy `scripts/NE-RP.dll` from the archive into `Documents/GTAV/scripts/`. Keep the already-installed `iFruit Jailbreak.dll` and ScriptHookVDotNet dependency in the same scripts folder. Remove the older `SHWEZOV-RP-PHONE.dll` so two copies do not register the same app.

Target: GTA V Legacy 1.0.3889.0 / VPORT, ScriptHookVDotNet 3.x, iFruit Jailbreak.

## First launch and character identity

- Opening NE RP with no saved character starts the character-creation flow inside the native iFruit app.
- The player enters first name and surname, selects age, gender, nationality and one of five appearance presets (freemode model, hair/clothing variation and eye/hair tint), then receives a persistent San Andreas state ID/passport.
- Initial profile: **$1,000 cash**, **$500 Maze Bank balance**, rented room in **Sandy Shores (Blaine County)**, no owned vehicle and no driving licence.
- The character uses the GTA Online freemode male/female base model. The saved profile includes identity, finances, housing, progression and last position; the mod restores the profile on later launches.
- The room costs $250 per in-game day. Taxi dispatch remains the original GTA phone service and is not replaced by NE RP.

## Social relationships

- The phone includes a persistent relationship list (up to five named contacts).
- Each relationship has a trust score. Spending time increases trust; gifts cost $100 and increase trust by 10 points.
- These are local RP relationship records; they are not yet connected to live NPC dialogue or multiplayer players.

## Story-mode marker suppression

- NE RP periodically hides known story-character, stranger and mission-only map blip sprites.
- This is marker suppression only. It does **not** terminate Rockstar story scripts or guarantee that every mission trigger, prompt or story event is disabled. Full story-flow removal requires a deeper runtime/engine-level change and must be validated separately on VPORT.
