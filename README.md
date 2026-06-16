# TokenWatcher

A tiny Diablo-style **health globe** for your Claude Code token usage.

A frameless red orb floats at the bottom-left corner of your screen, just above the taskbar.
It starts **full** and **drains toward empty** as your recent token usage climbs — an ambient,
glance-able "how much gas is left in the tank" gauge. Click-through and always-on-top, so it
never gets in your way.

```
   _____
  /█████\      full  = lots of headroom
 |███████|     ▼ drains as you burn tokens
 |██     |     empty = at/over your gauge max
  \     /
   ‾‾‾‾‾
```

## ⚠️ Important: this is an *estimate*, not your real limit

Your exact "% of account limit" lives on Anthropic's servers and **is not stored anywhere on
disk**. TokenWatcher instead reads the local Claude Code transcript files and adds up the tokens
you've used in a rolling time window, then compares that to a round number **you choose**
(`GaugeMax`). It's a personal fuel gauge you calibrate — not an authoritative quota readout.

## How it works

- **Data source:** `%USERPROFILE%\.claude\projects\**\*.jsonl` (read-only). Each message line has a
  `timestamp` and `message.usage` token counts.
- **Computation:** sum `input_tokens + output_tokens + cache_creation_input_tokens +
  cache_read_input_tokens` for messages within the rolling window (default **5 hours**), divide by
  `GaugeMax`, clamp to 0–100%. Health = `100 − usage%`.
- **Render:** a WPF orb whose liquid level = health. Past the warning threshold it pulses; at zero
  it sits dark and depleted.
- **Placement:** the physically left-most monitor, bottom-left, above the taskbar. On a single
  monitor it just uses that one.

> **Heads-up on cache tokens:** `cache_read_input_tokens` are re-counted on every message and can
> reach *millions* per window for heavy users. That's why `GaugeMax` defaults to **2,000,000**.
> If the orb starts empty, raise `GaugeMax`; if it never drains, lower it.

## Requirements

- Windows 10 / 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download) to build (a published exe is self-contained)

## Build & run

```powershell
# from the repo root
dotnet build -c Debug
dotnet run --project TokenWatcher

# run the tests
dotnet test
```

### Publish a portable single-file exe

```powershell
dotnet publish TokenWatcher -c Release
# output: TokenWatcher\bin\Release\net10.0-windows\win-x64\publish\TokenWatcher.exe
```

Double-click the exe to launch. A small red-globe icon appears in the system tray — right-click it
for **Open config file**, **Reload config**, and **Quit**.

## Configuration

Settings live in a plain JSON file created on first run at
`%APPDATA%\tokenwatcher\config.json`. Edit it, then **Reload config** from the tray (no restart).

| Key | Default | Meaning |
|---|---|---|
| `GaugeMax` | `2000000` | Tokens that equal an empty orb (your personal "full tank"). |
| `WindowHours` | `5.0` | Length of the rolling usage window. |
| `RefreshSeconds` | `10` | How often to recompute (min 10). |
| `Opacity` | `90` | Orb opacity, 10–100 (%). |
| `WarnThreshold` | `80` | Usage % at which the orb starts pulsing. |
| `OrbDiameterPx` | `96` | Orb size in device-independent pixels. |
| `FallbackBottomOffsetPx` | `48` | Bottom offset used if the taskbar can't be measured. |
| `LeftMarginPx` | `12` | Gap from the left screen edge. |
| `BottomGapPx` | `8` | Gap between the orb and the taskbar. |

## Privacy

100% local. **No network calls, no admin rights.** TokenWatcher only *reads* your transcript files
to count tokens; it never reads message content or transmits anything. It reads
`.credentials.json` only to note your subscription tier and never logs any secret from it.

## Known limitations (v1)

- Assumes the taskbar is on the **bottom** edge. Side/top/auto-hide taskbars fall back to a fixed
  offset.
- The usage number is an estimate (see above), not your real Claude limit.
- Tracks the 5-hour rolling window only (no separate weekly gauge yet).

## Project layout

| File | Role |
|---|---|
| `Config.cs` | Load/save settings, defaults, first-run creation. |
| `DataReader.cs` | Tolerant JSONL reader + pure `ParseLine`. |
| `UsageCalculator.cs` | Pure rolling-window math → health. |
| `OverlayWindow.xaml(.cs)` | The orb: render, drain animation, warning pulse. |
| `Positioner.cs` / `NativeMethods.cs` | Left-monitor / above-taskbar placement + click-through. |
| `TrayController.cs` | System-tray icon, menu, tooltip. |
| `App.xaml.cs` | Coordinator: single instance, timer, wiring. |
| `TokenWatcher.Tests/` | xUnit tests for the calculator and reader. |
