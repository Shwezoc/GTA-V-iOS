# NE RP — GTA V iOS phone mod

NE RP is a ScriptHookVDotNet mod for the GTA V iOS/VPORT runtime. It registers an app inside the stock iFruit phone through iFruit Jailbreak. It is not an IPA or a standalone app.

## Current implementation

- Home screen app label: `NE RP`.
- Four in-phone sections: Character, Bank, Work, City Services.
- Character overview: identity label, level, XP, job, cash and bank balance.
- Offline bank ledger: deposits and withdrawals of $500 / $5,000, with balance and last transaction.
- Work prototype: Delivery Driver, Taxi Driver and Mechanic; timed 2-minute shifts pay $350 and award 25 XP.
- Local persistence in `scripts/NE-RP.ini`.
- Runtime log: `scripts/NE-RP.log`.

## Important scope

This is the first playable offline foundation, not a finished multiplayer RP server. The city-service entries currently record/display a request locally; there is no dispatch backend, server authority, player identity service, or network synchronization yet. Money and progression are local to the current single-player save/mod instance.

The home-screen artwork currently uses a built-in GTA phone icon instead of the requested custom `RP` tile. iFruit Jailbreak exposes built-in phone icon IDs; a true branded tile requires a separate texture/Scaleform implementation and must be tested on VPORT. The visible app name is already `NE RP`.

## Install

Copy `NE-RP.dll` and the existing `iFruit Jailbreak.dll` into `Documents/GTAV/scripts/`. Keep the same iFruit Jailbreak dependency that was used by the working compatibility probe.

## Next milestones

1. Confirm this build loads on the iPhone and the four screens navigate correctly.
2. Add real contacts, SMS and incoming calls using the iFruit Jailbreak APIs.
3. Add vehicle ownership/garage and inventory persistence.
4. Add job-specific tasks and payout validation.
5. Add dispatch/service state and a server-authoritative backend if multiplayer is required.
6. Replace the built-in home tile artwork with an NE RP logo after validating a supported texture path.
