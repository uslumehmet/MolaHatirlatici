# Break Reminder (Mola Hatırlatıcı)

[Türkçe](README.md) | **English**

A small Windows app that reminds you to take breaks and rest your eyes while working at the computer. It runs in the notification area on the right side of the taskbar.

**[Download MolaHatirlatici.exe](https://github.com/uslumehmet/MolaHatirlatici/releases/latest/download/MolaHatirlatici.exe)** · Windows 10 / 11 · No installation needed

![Settings](docs/ayarlar.png)

![Notification](docs/bildirim.png)

## What can it do?

- Reminders **every X minutes**, **daily at a set time** or **only once**
- Add as many reminders as you like and write your own messages
- Show reminders as a notification in the bottom-right corner, as a window in the center of the screen, or both
- **Snooze**, **Skip** and **Don't show again** buttons
- Windows notification sound, your own sound file (.wav, .mp3) or silent, with adjustable volume
- Timers restart after sleep or the lock screen (can be turned off)
- Pause reminders by right-clicking the icon
- Turkish and English interface
- Starts automatically in the notification area when Windows starts

By default it follows the 20-20-20 rule: every 20 minutes, it reminds you to look about 6 meters (20 feet) away for 20 seconds.

## Why do eye breaks help?

When looking at a screen for a long time, your eyes keep working to focus up close and you blink much less than usual. This causes burning, dryness, blurred vision and headaches ("digital eye strain"). Looking away at short intervals eases these symptoms. They are temporary, and screens do not cause permanent eye damage. Taking breaks reduces strain, but it is not a substitute for treating an eye problem.

## Usage

Download the exe and double-click it. Edit your reminders in the window that opens and click **Save**. Closing the window keeps the app running in the notification area. Click the eye icon to open the settings, or right-click it and choose **Exit** to quit completely.

On first launch Windows may show a "Windows protected your PC" message. The app is not code-signed, so you can get past it with **More info → Run anyway**.

## Development

Written in C# with .NET 10 (WinForms). Building the code requires the [.NET 10 SDK](https://dotnet.microsoft.com/download). It is not needed to use the app.

```
dotnet run --project src/MolaHatirlatici
dotnet test
```

- `src/MolaHatirlatici`: tray icon, notifications and the settings window
- `src/MolaHatirlatici.Core`: scheduling logic and settings
- `tests`: unit tests

## License

[MIT](LICENSE)
