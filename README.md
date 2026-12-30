<div align="center">
  <img src="assets/icon_256.png" width="84" alt="KuroKaze Crest" />

  <h1>KUROKAZE</h1>
  <p><strong>BLACK WIND THERMAL HUD</strong></p>

  <p>
    A sleek, 100% offline, copyright-free dark anime thermal &amp; fan control HUD, CLI utility,<br />
    local <code>SYSTEM</code> helper service, and standalone Windows installer for ASUS laptops.
  </p>

  <p>
    <img src="https://img.shields.io/badge/Best%20For-ASUS%20TUF%20Laptops-FF2E4C?style=for-the-badge" alt="Best for ASUS TUF Laptops" />
    <img src="https://img.shields.io/badge/Mode-100%25%20Offline-FF2E4C?style=for-the-badge" alt="100% Offline" />
    <img src="https://img.shields.io/badge/Platform-Windows%20x64-120C11?style=for-the-badge&logo=windows&logoColor=FF2E4C" alt="Windows x64" />
    <img src="https://img.shields.io/badge/Runtime-.NET%204.0%20WPF-C084FC?style=for-the-badge" alt=".NET 4.0 WPF" />
    <img src="https://img.shields.io/badge/License-MIT-F97316?style=for-the-badge" alt="MIT License" />
  </p>

  <br />

  <img src="assets/screenshots/overview.png" alt="KuroKaze Main Thermal HUD" width="100%" />
</div>

<br />

> [!IMPORTANT]
> **⚡ Best for ASUS TUF Laptops** — Purpose-tuned for **ASUS TUF Gaming** series laptops (such as A15 / F15 / A17 / F17 with `ASUS System Control Interface v3` / `ATKACPI`), including direct hardware curve support, dual CPU + GPU fan control, and offline operation. Also works with compatible ASUS laptops supporting `ATKACPI` or `AsusWinIO64.dll`.

## Showcase

<table>
  <tr>
    <td align="center" width="50%">
      <img src="assets/screenshots/overdrive.png" alt="RAGE OVERDRIVE Burst Mode" width="100%" /><br />
      <strong>RAGE · OVERDRIVE Burst</strong><br />
      <sub>One-shot crimson slash, shockwave rings &amp; eye flare on Max 99%</sub>
    </td>
    <td align="center" width="50%">
      <img src="assets/screenshots/curve.png" alt="Interactive Fan Curve Editor" width="100%" /><br />
      <strong>Interactive Fan Curve</strong><br />
      <sub>Drag nodes, double-click to add, hysteresis &amp; safety floor guard</sub>
    </td>
  </tr>
  <tr>
    <td align="center" width="50%">
      <img src="assets/screenshots/intro.png" alt="Opening Awakening Splash" width="100%" /><br />
      <strong>Awakening Intro</strong><br />
      <sub>Skippable ~1.95s startup sequence; 0% idle animation overhead</sub>
    </td>
    <td align="center" width="50%">
      <img src="assets/screenshots/installer.png" alt="Standalone Offline Installer" width="100%" /><br />
      <strong>Standalone Offline Installer</strong><br />
      <sub>Single-file dark WPF wizard (<code>KuroKaze-Setup.exe</code>)</sub>
    </td>
  </tr>
</table>

<p align="center">
  <img src="assets/screenshots/settings.png" alt="System, Safety & Hardware Diagnostics" width="88%" /><br />
  <sub><strong>Safety Guards, Tray Options &amp; Hardware Diagnostics</strong></sub>
</p>

> **100% Offline** — Zero telemetry, zero online update checks, zero internet required. Built with Windows' built-in `.NET Framework 4.0 x64` compiler (`csc.exe`) with no external SDKs or packages needed.

## Features

- **Thermal Core Dial** — Sweeping 260° circular gauge with dynamic color ramp, scale markers (`20°`–`100°`), live status pill, and `Min / Avg / Peak` readouts.
- **Smooth Telemetry History** — Dual-series Bezier spline chart plotting CPU Temperature (°C) and Fan Duty (%) with interactive hover crosshair tooltip.
- **Animated Turbine Fan Gauges** — Auto-detected cooling units with rotating vector rotors, glowing duty arcs, acoustic level hints (`Whisper` / `Quiet` / `Balanced` / `Performance` / `Turbo Max`), and labeled sliders (`0%`–`99%`).
- **Low-CPU Anime HUD** — Original copyright-free dark crimson artwork with static idle mode (0% continuous animation overhead), a skippable ~1.95s opening awakening intro, and a 0.75s one-shot surge effect on mode/preset switches.
- **Linked & Independent Control** — Toggle `Link All Fans` to sync all units or tune each fan separately.
- **Modes & Quick Presets** — `Auto (EC)`, `Manual` (`Quiet 45%`, `Bal 60%`, `Perf 80%`, `Max 99%`), and `Fan Curve`.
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
├── assets/
│   ├── screenshots/           # Main aesthetic HUD, curve, intro & installer previews
│   ├── app.ico                # Multi-resolution application icon
│   ├── icon_256.png           # High-DPI crest icon
│   ├── eclipse_warrior.jpg    # Original copyright-free showcase artwork
│   └── crimson_bg.jpg         # Atmospheric blood-moon backdrop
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
