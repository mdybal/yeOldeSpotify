# Spotify Web Shell

A small Windows app that runs the Spotify web player (open.spotify.com) in its own window, using WebView2
(the Edge engine that ships with Windows 11), with playback controls on the taskbar.

## Features
- **Taskbar thumbnail buttons**: hover the taskbar icon for ⏮ / ⏯ / ⏭.
- **Tray icon**: left-click shows/hides the window, middle-click plays/pauses, right-click opens a menu
  (Play/Pause, Next, Previous, Minimize to tray, Close to tray, Reload, Exit).
- The window title and taskbar tooltip show the current "Artist – Title".
- Media keys and the Windows media flyout work, because WebView2 supports Media Session.
- Stays logged in (profile is stored in `%LOCALAPPDATA%\SpotifyShell`), remembers the window position, single instance.

## Two builds
| File | Size | Needs |
|---|---|---|
| `publish\SpotifyShell.exe` | ~1.5 MB | .NET 10 Desktop Runtime: https://dotnet.microsoft.com/download/dotnet/10.0 |
| `publish-standalone\SpotifyShell.exe` | ~67 MB | nothing (.NET is included) |

Both need the WebView2 Runtime, which Windows 11 already has.

## Build
```powershell
dotnet publish -c Release -o publish
dotnet publish -c Release -o publish-standalone -p:SelfContained=true -p:EnableCompressionInSingleFile=true
```
