# Asoma

**Your phone, peeking into Windows. Open one Android app, or the whole phone, in a Windows window over USB.**

Formerly AppBridge USB. The repository, the program files and the install folder keep that name, so earlier betas upgrade in place.

English · [Español](README.es.md)

**0.1.0-beta** · [Download installer or portable ZIP](https://github.com/HackingByJT/appbridge-usb/releases) · [Source repository](https://github.com/HackingByJT/appbridge-usb) · Apache-2.0

![Asoma: a phone peeking over the edge of a window](https://raw.githubusercontent.com/HackingByJT/appbridge-usb/main/assets/social-preview.svg)

*A connected Android phone runs the app; scrcpy provides the display, input and audio engine.*

Asoma is a Windows launcher for a physical Android device. Choose a connected phone and an installed app to open it on a separate Android virtual display, or choose **Whole phone** to see and control the phone's own screen. The phone runs the app; Windows provides the viewing and control window. A connected, authorized phone is required throughout the session.

The display, input and audio engine is **[scrcpy, by Genymobile, Romain Vimont and contributors](https://github.com/Genymobile/scrcpy)**. Asoma adds its own setup interface, device and package selection, and session controls. It is an independent project and does not imply endorsement by scrcpy or any Android app provider.

## What the beta provides

- Select an authorized USB device and an app already installed on it.
- Show the whole phone instead: home screen, settings and every app.
- Create a separate virtual display using the phone's reported size and density, starting in portrait orientation.
- Start in fullscreen, optionally turn off the phone's physical panel, and forward device audio.
- Press **F12** to enter fullscreen and **Esc** to leave it while the session window is active.
- Optionally restart the selected Android app to apply its display scale.
- Prepare the pinned official scrcpy components on request, with a SHA-256 check.

The beta requires Android hardware; it does not emulate Android or convert an Android app into a standalone Windows program. It includes no APKs, app accounts, channels or streams, and does not change an app's authentication, subscription or content protection.

## Requirements

| Component | Beta requirement |
| --- | --- |
| Computer | Windows 11, x64 |
| Runtime | .NET Framework 4.8 or a compatible newer 4.x runtime |
| Android | Physical device running Android 12 / API 31 or newer |
| Connection | USB data cable; USB debugging enabled and this computer authorized |
| Android app | Already installed, with access supplied by its own provider |
| Internet | Required to prepare scrcpy components; individual Android apps may also require it |

Some manufacturers require an additional ADB USB driver or permission for keyboard and mouse control. Follow the [Android device setup instructions](https://developer.android.com/studio/run/device) and your device manufacturer's instructions. Android Studio is not required to use Asoma.

Android 12 is this beta's minimum target, not a promise that every device or app works. Virtual displays, input, orientation, audio capture and protected video depend on the app, Android build and manufacturer.

## First use

Download the Windows x64 installer or portable ZIP from [GitHub Releases](https://github.com/HackingByJT/appbridge-usb/releases), or build from source:

1. Install the setup package, or extract the entire portable ZIP to a writable folder. Keep `AppBridge.exe` and `AppBridgeControls.exe` together.
2. Open `AppBridge.exe` and select **Prepare components**. This explicitly requests the official scrcpy download. Wait for verification and extraction.
3. Enable USB debugging on the phone, connect a USB data cable, unlock it and accept its authorization prompt for this computer.
4. The phone appears by itself. The steps on the left show which one is missing if it does not. Leave **One app** selected, or choose **Whole phone** to see the phone's own screen, including its notifications. The app list loads by itself, with the apps you installed first; **Reload apps** reloads it. Type part of the app's name, or pick it from the list.
5. Review the options. **Turn phone screen off** and **Phone audio on this PC** are enabled initially; **Fullscreen** is not. **Restart app to apply scale** is optional and initially disabled; it force stops the selected app before launch and may interrupt unsaved work. It does not apply to **Whole phone**.
6. Select **Start USB session**. The session takes the place of the Asoma window. Close it to end the session and return to Asoma.

**Copy and paste** with Ctrl+C and Ctrl+V. Ctrl+V in the session window pastes what you copied on the PC; the phone's own Paste button only has it after that. What you copy on the phone reaches the PC clipboard at once. Any app that can read the clipboard can read that text, and some apps, such as banks, block pasting.

F12 and Esc apply to the active session window. Esc leaves fullscreen; it does not close the app or end the session.

### Physical panel, lock screen and audio

**Turning the phone panel off is different from locking it with a PIN.** Unlock the phone normally when Android requests authentication. Locking the device may interrupt an app or the session; Asoma does not bypass the lock screen. The physical power button can turn the panel back on. See scrcpy's [screen power documentation](https://github.com/Genymobile/scrcpy/blob/v5.0.1/doc/device.md#turn-screen-off).

**Phone audio on this PC captures the device's system audio output**, which can include other apps and notifications, rather than only the selected virtual display. Review what is playing before starting. Android 12 supports this capture path, but apps, protected content and manufacturer behavior can limit the result. See [scrcpy audio documentation](https://github.com/Genymobile/scrcpy/blob/v5.0.1/doc/audio.md).

### Optional XuperTV profile

If the package `com.msandroid.mobile` is already installed, **Reload apps** makes **Use XuperTV** available as a selection shortcut. It is optional. Asoma does not supply the APK, an account, content, or a connection to its provider. Availability and permitted use are determined by that app and its provider.

## Components and local data

The Asoma installer and portable archive contain eight payload files: `AppBridge.exe`, `AppBridgeControls.exe`, their two `.config` files, `README.md`, `README.es.md`, `LICENSE` and `THIRD_PARTY_NOTICES.md`. The installer uses [NSIS](https://nsis.sourceforge.io/) and creates its own uninstaller. Android tooling is obtained separately after **Prepare components** is selected:

| Item | Pinned source |
| --- | --- |
| scrcpy | [Official Genymobile release v5.0.1](https://github.com/Genymobile/scrcpy/releases/tag/v5.0.1) |
| Windows archive | `scrcpy-win64-v5.0.1.zip` |
| SHA-256 | `b12a2c4ee8be317422451fc7dcf8ee20a71b5ea7ef9ad73ddd825a25316227a5` |
| Expected hash reference | [Upstream Windows instructions for v5.0.1](https://github.com/Genymobile/scrcpy/blob/v5.0.1/doc/windows.md) |
| Runtime location | `%LOCALAPPDATA%\AppBridgeUSB\runtime` |

The download goes directly to the official upstream release; Asoma does not host a repackaged scrcpy build. A checksum mismatch stops preparation. The local runtime contains the scrcpy/ADB components and their supporting libraries, with separate upstream licensing; see [Third party notices](THIRD_PARTY_NOTICES.md).

Device discovery uses local ADB commands. App names are read by scrcpy, which copies its small server file to the phone, as it does for a session. If ADB lists no phone, the launcher reads the list of connected USB devices from Windows to explain why; nothing is stored or sent. The session window's icon is saved in `%LOCALAPPDATA%\AppBridgeUSB\icons`. The clipboard is shared during a session, as described above. The beta does not offer recording. USB debugging gives the authorized computer significant access to the phone: authorize computers you trust and revoke authorization on the phone when it is no longer needed.

## Installation and removal

The per-user installer targets `%LOCALAPPDATA%\Programs\AppBridgeUSB`, creates a Start menu shortcut and offers an optional desktop shortcut. Remove it through Windows Installed apps or its uninstaller. The portable edition runs from its extracted folder.

The beta is unsigned; no code signing or certification is claimed.

Uninstalling preserves the separately downloaded runtime. To remove those components too, first close Asoma and its session windows, then remove `%LOCALAPPDATA%\AppBridgeUSB`. Asoma does not uninstall or erase the Android apps on the phone.

## Troubleshooting

| Symptom | Next step |
| --- | --- |
| Components are missing | Select **Prepare components** and check the network connection. A failed hash check must be resolved before using the archive. |
| No USB phone appears | Follow the message under the phone list: it says whether the cable, USB debugging or the USB driver needs attention. Then select **Refresh devices**. |
| Device is unauthorized or offline | Reconnect it and accept the authorization prompt on the phone, then refresh the list. |
| App is missing | Search for the name shown under its icon, then select **Reload apps** again. Apps in Samsung Secure Folder or a work profile are not listed, and neither are entries that cannot be opened. Asoma does not install APKs. |
| Blank, blocked or incomplete app window | The app or device may restrict virtual displays or protected content. Include this limitation in a compatibility report. |
| Wrong scale after launch | End the session and try **Restart app to apply scale**. This restarts the selected app. |
| No audio | Check the phone/app volume and the audio option. Capture may be restricted; compare with the upstream audio documentation. |
| Phone locks during use | Unlock it on the phone. Panel off does not disable Android's authentication requirements. |

For feedback, include the Asoma version, Windows version, phone model, Android version, app package, selected options and a concise description. Remove device serials, account details and private content. The source tree contains `CONTRIBUTING.md` and `SECURITY.md` with contribution and security reporting guidance.

## Build from source

### Validation status of 0.1.0-beta

| Check | Observed result |
| --- | --- |
| Local compilation of both executables, installer and portable ZIP | Successful |
| Launcher interface without a connected phone | Opened and observed |
| Android session through the new launcher interface | Not yet verified |
| Installer installation and uninstallation | Not yet observed |
| Initial GitHub Actions build | [Successful](https://github.com/HackingByJT/appbridge-usb/actions/runs/40073374903) |

These observations do not establish compatibility with any particular Android app or device. See [detailed release checks](https://github.com/HackingByJT/appbridge-usb/blob/main/docs/RELEASE-CHECKS.md) for the recorded scope and remaining checks.

### Build commands

Use Windows PowerShell with the Windows .NET Framework compiler available. The sources target .NET Framework 4.8, x64 and C# 5. From the repository root:

```powershell
.\scripts\build.ps1
```

The application outputs are `build/app/AppBridge.exe` and `build/app/AppBridgeControls.exe`. No scrcpy download is needed to compile the launcher.

To create distribution packages, obtain the NSIS build tool from [its official project](https://nsis.sourceforge.io/) and supply its compiler path:

```powershell
.\scripts\package.ps1 -MakeNsisPath 'C:\Tools\NSIS\makensis.exe'
```

The outputs in `dist/` are `AppBridgeUSB-0.1.0-beta-win64-setup.exe` and `AppBridgeUSB-0.1.0-beta-win64-portable.zip`, plus a payload manifest and `SHA256SUMS.txt`. Building a package does not by itself verify installation, removal or compatibility with a device. The source tree also contains `CHANGELOG.md`, `installer/TOOLCHAIN.md` and the release and community plan in `docs/LAUNCH.md`.

## License and credits

The project's original code, documentation and artwork are licensed under [Apache License 2.0](LICENSE), copyright 2026 HackingByJT and contributors. Separate downloaded components retain their own licenses.

Asoma depends on the work of the [scrcpy project](https://github.com/Genymobile/scrcpy), [Android Open Source Project / ADB](https://android.googlesource.com/platform/packages/modules/adb/), [FFmpeg](https://ffmpeg.org/), [SDL](https://www.libsdl.org/) and [libusb](https://libusb.info/). Please visit and credit those projects. Their licenses and the role of NSIS are described in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
