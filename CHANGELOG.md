# Changelog

## [1.1.2]

- Fixed a startup crash (`Cannot locate resource from 'ms-appx:///MainWindow.xaml'`) when the executable is renamed by the browser on repeat downloads (such as `BongoCatAutoClaim (1).exe` or `BongoCatAutoClaim (2).exe`).

## [1.1.1]

- Fixed a startup crash (`TryCreate failed`) when launching the executable from a different folder or filename by binding the system tray icon GUID to the current executable path with automatic recovery.
- Added unhandled XAML exception logging to local session logs for easier diagnostics.

## [1.1.0]

- Added optional Paw Pass claiming (when opening a pass) and automatic background duplicate autofill and exchange (without opening Exchange) for the supported Bongo Cat build.
- Added local chest statistics with separate Cosmetic and Emote counts, a history that fits as many records as the window allows and a link to Steam inventory history.
- Added in-app updates with download checks, automatic rollback on startup failure and optional publisher signatures for signed releases.
- Added About with project links, Buy Me a Coffee support, release notes and local diagnostics.
- Added a custom accent picker, optional global shortcuts, paused startup and a preferences reset.
- Added tray countdowns and a shortcut to chest statistics.
- Refreshed the Windows interface with compact countdown cards and grouped settings. The resizable window fits the main views without scrolling.

## [1.0.0]

- Released BongoCat AutoClaim for Windows with live Cosmetic and Emote chest timers.
- Added the system tray, automatic patch recovery after Steam updates and one-click restoration of the original game file.
- Included English and Turkish interface options, Windows startup and a portable executable.
