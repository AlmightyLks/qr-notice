# QR Notice

A small tray app for Linux and Windows that finds QR codes with your webcam.

Right-click the tray icon:

| Menu item | What it does |
|---|---|
| **Detect** | Scans for up to 5 seconds, then shows the picture with every QR code outlined and numbered next to its content |
| **Webcam** | Picks the webcam to use. **Refresh** looks for newly connected ones |
| **Quit** | Closes the app |

Links never open by themselves: `http` and `https` links get an **Open** button, and everything can be copied.

## Build

Needs the .NET 11 SDK and the [Native AOT prerequisites](https://learn.microsoft.com/dotnet/core/deploying/native-aot/#prerequisites).
Native AOT cannot cross-compile between operating systems, so publish on the system you are targeting.

```sh
dotnet publish src/QrNotice -c Release -r linux-x64 -o artifacts   # or win-x64
```

## Test

```sh
dotnet test   # fails below 100% line, branch and method coverage
```

The entry point (`Program.cs`) is excluded from coverage because it needs a real display.

Built with [Avalonia](https://avaloniaui.net), [FlashCap](https://github.com/kekyo/FlashCap) and [ZXingCpp](https://github.com/zxing-cpp/zxing-cpp).
