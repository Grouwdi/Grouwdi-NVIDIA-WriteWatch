# NV Write Watch

> [!WARNING]
> **Microsoft Defender or SmartScreen may flag this app as a virus or threat. This is a false positive.**
>
> NV Write Watch is new and not yet code-signed. Antivirus tools often flag unsigned apps that read other processes' activity or add themselves to Windows startup, even when they're harmless. The app contains no malware: it only reads the NVIDIA Display Container's write counter and shows alerts. It doesn't connect to the internet or collect any data (the only web link is the Twitch credit, which opens in your browser when you click it).
>
> **All of the source code is in this repo,** so you can read every line yourself, or build the exe on your own PC with `build.cmd` instead of downloading it.
>
> **If Defender blocks it:** open Windows Security → Virus & threat protection → **Protection history**, select the NvWriteWatch entry, then choose **Actions → Allow on device**. If SmartScreen shows "Windows protected your PC", click **More info → Run anyway**. Please don't turn off Defender to run this or any other app.

A small Windows tray app that warns you if the NVIDIA display driver starts hammering your SSD with writes.

![NV Write Watch, normal state](screenshots/main-normal.png)

## Why this exists

In November 2026, GeForce drivers **621.14** and **621.24** had a bug: the `NVDisplay.Container.exe` background service kept rewriting a log file (`C:\ProgramData\NVIDIA Corporation\nvtopps\nct\nvlog.nvlgstg`) while the PC sat idle. Users measured hundreds of MB every few minutes, and up to about 30 GB per hour on some systems, against under 2 MB per 5 minutes on driver 621.01. NVIDIA lists the bug as fixed in driver **621.40** (bug 7116722), but an earlier hotfix (621.35) looked fixed at first and then came back after a few hours.

NV Write Watch runs quietly in the background and tells you right away if it happens again.

## What it does

- Watches **`NVDisplay.Container.exe`** (the "NVIDIA Display Container LS" service), the process behind the bug.
- Every 2 seconds, it reads how many bytes that process has written. This is the same "I/O write bytes" figure Task Manager shows.
- Keeps a rolling total over a time window (default: **5 minutes**) and alerts you when it passes your limit (default: **100 MB**).
- Shows the current write rate, the rolling total, a live chart, the total since launch, the size of `nvlog.nvlgstg`, and your installed NVIDIA driver version.
- Doesn't need administrator rights.

| Setting | Default | Notes |
|---|---|---|
| Alert limit | 100 MB | A healthy driver writes under 2 MB in 5 minutes; during the bug it wrote about 515 MB |
| Time window | 5 min | Rolling window the limit applies to |
| Repeat alert | Every 15 min | While writes stay above the limit |
| Start with Windows | Off | Per-user startup entry (`HKCU\...\Run`); no admin needed |
| Start minimized | On | Starts in the system tray when launched at login |
| Minimize / close to tray | On | Keeps monitoring after you close the window; exit from the tray menu |

Settings save as soon as you change them, to `%LOCALAPPDATA%\NvWriteWatch\settings.ini`.

## What happens when it detects a problem

![Alert state](screenshots/main-alert.png)

When the process writes more than your limit within the time window, the app:

1. **Speaks an alert:** an AI voice says "Excessive writes!" (falls back to the Windows Exclamation sound if the clip can't play).
2. **Shows a Windows notification** from the tray icon.
3. **Opens an alert window** that stays on top until you dismiss it. It shows how much was written, the current rate, the `nvlog.nvlgstg` size and your driver version, plus a button that opens Resource Monitor.
4. **Writes a log line** to `%LOCALAPPDATA%\NvWriteWatch\alerts.log`, for example:
   ```
   2026-11-30 21:49:51  ALERT 523 MB in 5 min (limit 100 MB), rate 1.7 MB/s, nvlog 12.4 MB, driver 621.24
   ```

Each alert type can be turned on or off separately. The alert repeats every 15 minutes while writes stay high. Once they drop below half the limit, the alert resets and the log records "Back to normal".

The status pill, tray icon and chart change color as the writes build up:

| Status | Color | Meaning |
|---|---|---|
| Normal | Moss green | Below 50% of the limit |
| Elevated writes | Ochre | 50 to 99% of the limit |
| Excessive writes! | Terracotta | At or over the limit; alert fired |
| Not found | Stone gray | The NVIDIA process isn't running |

![Elevated state](screenshots/main-elevated.png)

![Alert window](screenshots/alert-popup.png)

## Light on resources

It's built to sit in the tray all day without you noticing it:

- **Idle between checks.** One check every 2 seconds, using a single Windows call that takes a few milliseconds. Nothing runs in a loop.
- **No drawing in the tray.** The window only redraws while it's open.
- **Fixed memory.** It keeps only the data points for the current window (about 150 for 5 minutes), so memory use doesn't grow over time.
- **Almost no disk writes.** It writes only a log line when an alert fires and the settings file when you change a setting.
- **Rare driver lookups.** It checks the driver version at startup and when the NVIDIA service restarts, never on every check.

To check it on your own PC: Task Manager → Details → NvWriteWatch.exe. CPU should sit at or near 0%, and memory should stay flat over hours.

## Install

1. Download `NvWriteWatch.exe` from the [Releases](../../releases) page.
2. Put it anywhere you like, then double-click it. There's no installer.
3. The exe isn't code-signed, so Windows SmartScreen may show "Windows protected your PC". Click **More info → Run anyway**.
4. Click **Test alert** to check that notifications and sound work. Focus Assist / Do Not Disturb can hide notifications.

**Requirements:** Windows 10 or 11, 64-bit. It uses the .NET Framework 4.8 that's already built into Windows, so there's nothing else to install.

## Build from source

Run `build.cmd`. It uses the C# compiler that ships with Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`), so you don't need Visual Studio or an SDK. The output is `bin\NvWriteWatch.exe`.

Run `NvWriteWatch.exe --demo` to see the app with simulated data that rises to the alert level. The screenshots above were taken this way.

## Limitations

- It counts **all** writes by `NVDisplay.Container.exe`, not only writes to `nvlog.nvlgstg`. Windows has no lightweight per-file write counter. In practice, a healthy Display Container writes almost nothing, so a big jump almost certainly means the bug.
- The size of `nvlog.nvlgstg` alone isn't a good signal: the bug rewrote the file over and over instead of growing it, so it can stay small while heavy writes are happening.
- It doesn't watch other NVIDIA processes, AMD drivers, or other software.
- After sleep or hibernate, writes from the gap are added to the total but don't count toward an alert, to avoid a false alarm on wake.

## Credits

- The "Excessive writes!" voice was generated with [Kokoro](https://github.com/hexgrad/kokoro) (Apache-2.0).
- Not affiliated with or endorsed by NVIDIA. NVIDIA and GeForce are trademarks of NVIDIA Corporation.

## License

[MIT](LICENSE)
