# Changelog

## Unreleased

The program is now called **Asoma**. Installing it over an earlier beta replaces the old shortcuts and keeps the downloaded components.

### Added

- Whole phone: see and control the phone's own screen instead of a single app.
- Copy and paste between the PC and the phone with Ctrl+C and Ctrl+V. Clipboard sharing used to be turned off.
- A name, a logo and an icon for the program, its installer and the session window.
- A phone character that rises, worries, smiles and follows the pointer as the connection changes. It stays still when Windows' animation effects are off.
- A list of steps shows which link is missing: components, USB cable, USB debugging or app.
- Phones appear, update and disappear without selecting Refresh devices.
- When ADB lists no phone, the launcher asks Windows what is connected and says whether the cable, USB debugging or the USB driver needs attention.
- Refresh devices restarts ADB when Windows sees the phone and ADB lists nothing.
- Find an app by typing part of its name. The list shows the names seen on the phone next to each package ID.
- CI checks how the app list is read, opens the launcher on Windows, prepares the components, runs a session with a simulated phone and keeps screenshots.

### Changed

- The app list loads by itself when the phone is ready, with the apps you installed first. Entries that cannot be opened are left out.
- One window at a time: the launcher leaves when a session opens and returns when it closes.
- Sessions open in a window unless Fullscreen is selected.
- Redesigned the launcher window. The app list grows with the window.
- The session window is titled with the app's name.
- Reconnecting the same phone keeps the chosen app.

### Fixed

- Wait up to 8 seconds for a phone whose USB link drops for a moment instead of failing at once.
- Show phones that are still connecting or in a special mode instead of hiding them.
- Declare .NET Framework 4.8 as the target so the component download can use the TLS versions enabled in Windows instead of TLS 1.0.
- Say that a package is not installed instead of asking to unlock the phone.
- Show scrcpy's own error, without the device serial, when a session fails, and report a lost USB connection separately.
- Let scrcpy choose a window size that fits the screen instead of forcing a height of 900 pixels.

On a Galaxy S10+ (SM-G975U1, Android 12) the launcher detected the phone, listed its apps by name and opened three of them in their own window. A later test confirmed the new design with another app. Whole phone, copy and paste and the single window have not been confirmed with a physical phone.

## 0.1.0-beta — 2026-10-24

First beta. See the repository's [Releases page](https://github.com/HackingByJT/appbridge-usb/releases) for packages and checksums.

### Added

- Windows launcher for selecting an authorized USB Android device and an installed package.
- Separate Android virtual display using device-reported size and density, with an initial portrait orientation.
- Options for fullscreen, physical panel off, device audio, and restarting the selected app to apply scale.
- Session controller with F12 to enter fullscreen and Esc to leave fullscreen while the session window is active.
- Explicit preparation of the official scrcpy 5.0.1 Windows x64 runtime with a pinned SHA-256 check.
- Per-user installer and portable package preparation.
- English and Spanish documentation, upstream credits, contribution guidance and a security reporting policy.
- Optional XuperTV selection shortcut when its package is already installed.

### Validation and known limits

- Windows 11 x64 and physical Android 12 / API 31 or newer are the beta targets. Device, manufacturer and app compatibility are not universal.
- Android continues to execute the app; the phone and its authorized USB connection remain necessary.
- Device audio can include other apps and notifications. Panel off is separate from Android's PIN lock.
- No APKs, app content, accounts or streams are included. No app authentication or content protection is changed.
- Both application executables, the installer and the portable ZIP compiled successfully locally. The launcher interface was opened and observed without a phone.
- The [initial GitHub Actions build](https://github.com/HackingByJT/appbridge-usb/actions/runs/40073374903) compiled and packaged successfully. An Android session through the new launcher interface and installer installation/removal have not yet been observed.
- These observations do not establish compatibility with any particular Android device or app.
