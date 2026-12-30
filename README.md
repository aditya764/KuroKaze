# KuroKaze — Black Wind Thermal HUD

A sleek, 100% offline, copyright-free dark anime thermal & fan control HUD, CLI utility, local `SYSTEM` helper service, and standalone Windows installer for ASUS laptops (native `ATKACPI` direct EC + `AsusWinIO64.dll` via `KuroKazeSvc`).

> **100% Offline** — Zero telemetry, zero online update checks, zero internet required. Built with Windows' built-in `.NET Framework 4.0 x64` compiler (`csc.exe`) with no external SDKs or packages needed.

## Features

- **Thermal Core Dial** — Sweeping 260° circular gauge with dynamic color ramp, scale markers (`20°`–`100°`), live status pill, and `Min / Avg / Peak` readouts.
- **Smooth Telemetry History** — Dual-series Bezier spline chart plotting CPU Temperature (°C) and Fan Duty (%) with interactive hover crosshair tooltip.
- **Animated Turbine Fan Gauges** — Auto-detected cooling units with rotating vector rotors, glowing duty arcs, acoustic level hints (`Whisper` / `Quiet` / `Balanced` / `Performance` / `Turbo Max`), and labeled sliders (`0%`–`99%`).
- **Low-CPU Anime HUD** — Original copyright-free dark crimson artwork with subtle static idle mode (0% continuous animation overhead), a skippable ~1.95s opening awakening intro, and a 0.75s one-shot surge effect on mode/preset switches.
- **Linked & Independent Control** — Toggle `Link All Fans` to sync all units or tune each fan separately.
- **Modes & Quick Presets** — `Auto (EC)`, `Manual` (`Quiet 45%`, `Balanced 60%`, `Perf 80%`, `Turbo 99%`), and `Fan Curve`.
- **Interactive Fan Curve Editor** — Drag nodes, double-click to add, right-click to remove, presets, configurable hysteresis (`0°`–`5°`), safety floor zone, and live temperature indicator.
- **Local `KuroKazeSvc` Helper Service** — Runs `AsusWinIO64.dll` over a strictly local, ACL-protected Named Pipe (`\\.\pipe\KuroKazeFanControl`, `Network` SID denied, whitelisted commands only) so installed copies work completely offline **without `PsExec`, `ADMIN$`, UAC prompts, or stopping Armoury Crate**.
- **Hardened Portable Launcher (`run.bat`)** — Launches immediately with no elevation when `KuroKazeSvc` is running; otherwise starts `KuroKazeSvc` or falls back to a hardened `PsExec` launcher (cleans stale `PSEXESVC`, ensures `LanmanServer`/`LanmanWorkstation`, retries up to 3×).
- **Standalone Offline Installer (`KuroKaze-Setup.exe`)** — Single-file dark WPF wizard that extracts all payloads, unblocks `Zone.Identifier` streams, registers `KuroKazeSvc`, creates shortcuts, and installs a matching uninstaller.
- **Safety First & Portable Settings** — `Forbid unsafe settings (40–99%)` and `Turn off control on exit` enabled by default; saves configuration to `settings.json` beside the executable with system tray quick presets.

## Project Structure

```text
├── src/
│   ├── AsusFanControl/        # ATKACPI + WinIO backends, FanIpc, KuroKazeSvc & CLI
│   ├── AsusFanControlGUI/     # Theme, JSON settings, vector WPF controls, intro & HUD
│   └── Installer/             # Standalone offline WPF setup & uninstaller wizard
├── assets/                    # app.ico, icon_256.png, eclipse_warrior.jpg, crimson_bg.jpg
├── .github/workflows/build.yml# GitHub Actions CI build (windows-latest)
├── build.bat                  # Compiles AsusFanControl.exe & AsusFanControlGUI.exe
├── build-installer.bat        # Bundles single-file KuroKaze-Setup.exe
├── run.bat                    # Smart launcher (KuroKazeSvc fast path + PsExec fallback)
├── setup-github.bat           # Interactive helper to initialize & push to GitHub
├── AsusFanControl.exe.config  # Disables .NET online publisher CRL/OCSP checks
└── AsusFanControlGUI.exe.config
```

## Build from Source

No Visual Studio or .NET SDK download required — runs on any Windows 10/11 PC:

1. Build the CLI/service and GUI executables:
   ```bat
   build.bat
   ```
2. To build the standalone offline installer (`KuroKaze-Setup.exe`), place the required third-party binaries in the project root first:
   - `AsusWinIO64.dll` (ASUSTeK Computer Inc., validly signed)
   - `PsExec.exe` (Microsoft Sysinternals, optional fallback for portable runs without `KuroKazeSvc`)

   Then run:
   ```bat
   build-installer.bat
   ```

## CLI Usage (`AsusFanControl.exe`)

```text
AsusFanControl.exe --get-fan-speeds
AsusFanControl.exe --set-fan-speeds=0-100
AsusFanControl.exe --get-fan-count
AsusFanControl.exe --get-fan-speed=0,1
AsusFanControl.exe --set-fan-speed=0:60,1:70
AsusFanControl.exe --get-cpu-temp
AsusFanControl.exe --diag
```

`--service` is used internally by the `KuroKazeSvc` Windows Service.

## Disclaimer & License

Use fan override utilities at your own risk. Keep **Safety Guard (40–99%)** and **Turn off control on exit** enabled during normal use. Source code is released under the [MIT License](LICENSE). Third-party binaries (`AsusWinIO64.dll`, `PsExec.exe`) belong to their respective owners and are excluded from this repository via `.gitignore`.
