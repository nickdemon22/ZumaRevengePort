# Zuma's Revenge! x86 / ARM32 Port (WP7 Source)

A native port of **Zuma's Revenge!**, reconstructed and adapted from the decompiled Windows Phone 7 (.xap game) source code.

## Downloads

| Build | Renderer | Requirements | Start |
|---|---|---|---|
| **win-x86** | DirectX (WindowsDX) | none (self-contained .NET 6) | `ZumasRevengeApp.exe` |
| **win-arm** | DirectX (SharpDX) | .NET 6 ARM32 runtime | `run.bat` (`dotnet ZumasRevengeApp.dll`) |

Game content is English-only and stored as DXT5 textures (~214 MB instead of 555 MB).

## Building

Prerequisites: Windows 10+, .NET 6 SDK, MonoGame NuGet packages (restored automatically).

```bat
:: x86 (self-contained, DirectX)
dotnet publish ZumasRevengePort\ZumasRevengePort.csproj -c Release -f net6.0-windows -r win-x86 --self-contained true -o out\x86

:: ARM32 (portable, DirectX)
dotnet publish ZumasRevengePort\ZumasRevengePort.csproj -c Release -f net6.0-windows --no-self-contained -p:PublishReadyToRun=false -o out\arm
```

The full game content (from the original .xap) must be placed in `ZumasRevengePort\bin\Release\net6.0-windows\Content` before publishing.

### Texture tool

`Tools/XnbToDxt` re-encodes XNB textures (raw RGBA) to DXT5 in place, without changing the loader:

```bat
dotnet run --project Tools\XnbToDxt -c Release -- <path>\Content\atlases
```

## Status

Fixed in this fork:
* Options and Help & About open (they were drawn outside the visible area).
* Fullscreen is borderless and the letterbox viewport follows the real backbuffer.
* Resolution picker (Auto / 1066x640 / 1280x720 / 1600x900 / 1920x1080) and live fullscreen toggle in Options.
* FPS counter option.
* ESC touch toolbar (can be disabled in Options).
* Whole wooden sign is clickable in the main menu.
* Swipe paging tuned (one swipe = one page).
* In-game ESC menu no longer shows the pause HUD through the options panel.
* Content size 555 MB -> 214 MB (English-only assets, DXT5 atlases).

Still open:
* Aiming crosshair rendering details in some situations.
* "Continue" after an application restart (needs verification on a full playthrough).
* ARM32 build requires a .NET 6 runtime for win-arm32 (no self-contained build: the WindowsDesktop runtime pack does not exist for win-arm32).

## License & Legal (Disclaimer)

This project is strictly for **educational and preservation purposes only**.
* This is a non-commercial, open-source effort.
* All rights to "Zuma" and "Zuma's Revenge!" belong to **PopCap Games** and **Electronic Arts (EA)**.
* No copyright infringement is intended. You must own a legitimate copy of the game to utilize this port.

Please open an issue if you want to fix something.