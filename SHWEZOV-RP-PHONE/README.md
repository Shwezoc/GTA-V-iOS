# SHWEZOV RP PHONE — VPORT compatibility probe

This is a **GTA V ScriptHookVDotNet mod**, not an IPA or a standalone iOS app.

It uses the open-source [iFruit Jailbreak](https://github.com/sruckstar/iFruitJailbreak) library to register a real app in GTA V's stock iFruit phone and draw the app screen through the phone's Scaleform movie.

## What this first build tests

- VPORT's SHVDN host can load the iFruit Jailbreak library.
- SHVDN's `GlobalVariable.Get(9509).MemoryAddress` exposes the app-table global.
- The phone app can register on GTA V Legacy build b3889 / Online 1.73.
- The app screen and four rows can be navigated with the phone's existing controls.

This is deliberately a compatibility probe, not the finished RP phone. It does not claim that all RP backends are implemented.

## Install

Copy both DLLs from the build artifact into the game's `scripts` folder:

- `iFruit Jailbreak.dll`
- `SHWEZOV-RP-PHONE.dll`

The iFruit library downloads/caches its versioned global-index database on first initialization. Keep network access available on first launch.

## Test

1. Launch GTA V and enter Story Mode.
2. Open the stock phone.
3. Look for **SHWEZOV RP** on the home screen.
4. Open it and move through the four test rows.
5. Check `scripts/SHWEZOV-RP-PHONE.log`.

A successful compile is not proof of runtime compatibility. The log and an in-game test are required before treating this as working.

## Source and license

The iFruit Jailbreak source is maintained by its upstream author and is licensed under GPL-3.0-or-later. This probe references that project rather than pretending it is an original SHWEZOV implementation.
