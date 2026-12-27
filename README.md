# QR Notice

A small tray app for Linux and Windows that finds QR codes with your webcam.

Right-click the tray icon:

| Menu item | What it does |
|---|---|
| **Detect** | Scans for up to 2 seconds, then shows the picture with every QR code outlined and numbered next to its content |
| **Webcam** | Picks the webcam to use. **Refresh** looks for newly connected ones |
| **Quit** | Closes the app |

If another app, such as Discord, is already using the webcam, QR Notice reads the codes from the open windows instead.
Keep that app's camera picture visible and reasonably large. On Linux this needs X11 (or XWayland) windows.

Links never open by themselves: `http` and `https` links get an **Open** button, and everything can be copied.

Built with [Avalonia](https://avaloniaui.net), [FlashCap](https://github.com/kekyo/FlashCap) and [ZXingCpp](https://github.com/zxing-cpp/zxing-cpp).
