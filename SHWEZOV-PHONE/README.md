# SHWEZOV PHONE — SD Phone UI port (iOS/VPORT research build)

This folder tracks the port of the **original SD Phone frontend** from Samuels-Development/sd-phone. It does not replace the UI with a mock rectangle or recreate the app grid.

## What this build contains
- The upstream React 19 / TypeScript SD Phone application, built in its own demo mode.
- The upstream phone shell, app icons, app navigation, lock screen, settings and local demo state.
- A packaged web bundle produced by the workflow in `.github/workflows/shwezov-phone-ui.yml`.

## Important runtime boundary
The FiveM implementation uses CEF/DUI and FiveM NUI callbacks. Those host APIs are not GTA V natives and are not provided by the public VPORT technical contract. A web bundle alone cannot appear in the GTA world. The VPORT runtime must expose a native iOS WebKit surface (or a render-texture bridge) and a way to open/close it from SHVDN. Neither interface has been verified in the public VPORT materials.

Therefore this is a **frontend port/build artifact**, not yet an installable in-game mod. It does not claim that WKWebView has been injected into VPORT, that the GTA phone prop is hidden, or that game touch events are routed. No unsupported FiveM DUI natives are called.

## Build
The GitHub Actions workflow checks out the upstream SD Phone source at build time, runs its `build:demo` script, and uploads `SHWEZOV-PHONE-UI.zip` as an Actions artifact. The demo build calls the upstream `devInjectMockData()` path and opens the complete upstream UI with offline sample data.

## Next runtime integration requirement
A VPORT-side host hook is required for:
1. Creating a transparent, touch-enabled WKWebView on the iOS main thread.
2. Loading the packaged `index.html` from the mod's local files.
3. Sending the open/close lifecycle and GTA state to the page.
4. Suppressing the stock GTA phone while the SD Phone surface is active.
5. Returning close/home actions to the game.

Until that host hook exists, the package must not be described as a working GTA phone replacement.

## Upstream and license
UI source: https://github.com/Samuels-Development/sd-phone  
The upstream project is GPL-3.0-or-later. Its license and notices must accompany redistributed builds. This repository does not claim authorship of the upstream SD Phone UI.
