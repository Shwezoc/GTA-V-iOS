# SHWEZOV PHONE — implementation status

## Completed
- Original SD Phone frontend is built in demo mode by GitHub Actions.
- Build artifact `SHWEZOV-PHONE-UI.zip` was produced successfully (9.2 MB compressed; 17 MB extracted web bundle).
- The iOS SwiftUI shell now has a native open/close control and a full-screen `WKWebView` host.
- The web view loads `SHWEZOV-PHONE/index.html` from the app bundle and receives real UIKit touch input directly through WebKit.
- The iOS packaging workflow checks out the upstream SD Phone source, builds the demo frontend, bundles it into the app resources, and verifies that the bundled index exists in the IPA.

## Important scope boundary
This is a working integration path for the repository's SwiftUI iOS shell. It is **not** an injection into the separate VPORT GTA runtime. The public VPORT documentation does not expose a confirmed native WebKit overlay hook, render-target bridge, or SHVDN raw-touch callback. Therefore the stock GTA phone is not yet replaced in VPORT, and no claim is made that this shell is the GTA V game.

## Remaining work
1. Run the iOS archive workflow and fix any Xcode/project packaging errors.
2. Install and test the IPA on a device: confirm SD Phone layout, scaling, touch gestures, audio, and close/reopen behavior.
3. Implement a VPORT-side host bridge (or obtain a supported native overlay API) before claiming in-game replacement.
4. Replace FiveM server/NUI callbacks with a GTA/iOS backend; demo/mock mode currently supplies frontend data only.

## Licensing
The SD Phone frontend is GPL-3.0-or-later. The upstream license is copied into the bundled web resource. Any distributed derivative must preserve applicable GPL notices and source availability obligations.
