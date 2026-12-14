# SHWEZOV PHONE — original SD Phone frontend

This port uses the original SD Phone React frontend from Samuels-Development/sd-phone. It preserves the upstream app UI rather than drawing a substitute phone screen.

## Implemented in this repository's iOS shell
- Original SD Phone demo frontend built from upstream source.
- Native SwiftUI open/close control.
- Full-screen WKWebView host that loads the bundled `index.html` from the app resources.
- Direct UIKit/WebKit touch handling for taps, swipes, scrolling and gestures.
- The iOS archive workflow builds the frontend, bundles it into the app, and verifies the resource exists inside the IPA.

## Build outputs
- `SHWEZOV-PHONE-UI.zip`: standalone frontend artifact from `.github/workflows/shwezov-phone-ui.yml`.
- `ShwezovGTAV.ipa`: iOS shell archive from `.github/workflows/ios-build.yml`, with the SD Phone web bundle inside `ShwezovGTAV.app/SHWEZOV-PHONE/`.

## Critical distinction: iOS shell vs GTA V / VPORT
The WKWebView integration is in this repository's SwiftUI shell. It is not injected into the separate VPORT GTA runtime and does not yet replace GTA's stock phone in the actual game. The public VPORT materials do not document a confirmed native WebKit overlay hook, render-target bridge, or SHVDN raw-touch callback. No FiveM CEF/DUI APIs are assumed to exist in VPORT.

The SD Phone demo build uses local mock data. FiveM-specific NUI/server callbacks still require a new iOS/GTA backend for live contacts, messages, calls, banking, GPS, and other game-connected functions.

## Upstream and license
UI source: https://github.com/Samuels-Development/sd-phone  
The upstream project is GPL-3.0-or-later. The upstream license is copied into the bundled web resource. Preserve GPL notices and comply with source-availability obligations when distributing derivatives.
