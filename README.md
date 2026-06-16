# TokenWatcher

Diablo-style **health + mana globes** for your Claude Code token usage.

Two frameless orbs float at the bottom-left corner of your screen, just above the taskbar:

- 🔴 **Red health globe** — your **weekly (7-day)** token usage. Full = lots of headroom; drains
  toward empty as the week's usage climbs.
- 🔵 **Blue mana globe** — your **5-hour "session"** usage, shown **inverse** (as remaining): 10%
  of the session used → 90% mana; 99% used → 1% mana.

Both are an ambient, glance-able "how much is left in the tank." Always-on-top, out of your way.

**Interactive:**
- **Drag** the orbs anywhere — the position is remembered across launches.
- **Hover** to reveal a **✕ close button** above the orbs.
- **Click** to open a **stats panel** with both the **session (5h)** and **weekly (7d)** gauges,
  each with an approximate "oldest usage frees up ≈ HH:mm" (rolling-window relief), plus a token
  breakdown (input / output / cache write / cache read), message count, an approximate **dollar
  cost** (from list prices), and a per-model rollup.
- **System tray → Reset orb position** snaps them back to the default corner.

```
   _____        _____
  /█████\      /     \     red  = weekly health (drains as the week fills up)
 |███████|    |       |    blue = 5h session mana (fills with remaining capacity)
 |██     |    |░░░░░░░|    ▲ each globe's liquid = how much is LEFT
  \     /      \░░░░░/
   ‾‾‾‾‾        ‾‾‾‾‾
   health        mana
```

## ⚠️ Important: this is an *estimate*, not your real limit

Your exact "% of account limit" lives on Anthropic's servers and **is not stored anywhere on
disk**, and **no API exposes it for a Pro/Max subscription** (see below). TokenWatcher instead
reads the local Claude Code transcript files and adds up the tokens you've used in two rolling
windows (5-hour session, 7-day weekly), then compares each to a round number **you choose**
(`SessionGaugeMax` / `WeeklyGaugeMax`). Personal fuel gauges you calibrate — not authoritative
quota readouts.

## How it works

- **Data source:** `%USERPROFILE%\.claude\projects\**\*.jsonl` (read-only). Each message line has a
  `timestamp`, a `model`, and `message.usage` token counts.
- **Computation:** sum `input_tokens + output_tokens + cache_creation_input_tokens +
  cache_read_input_tokens` for messages within each rolling window, divide by that window's gauge
  max, clamp to 0–100%. A globe's fill = `100 − usage%` (remaining), so the blue mana globe is the
  inverse of session-used exactly as a mana bar should be.
- **Two windows:** 🔵 session = last **5 hours**; 🔴 weekly = last **7 days** (168h).
- **Render:** WPF globes whose liquid level = remaining. Past the warning threshold a globe pulses;
  at empty it sits dark and depleted.
- **Placement:** the physically left-most monitor, bottom-left, above the taskbar (DPI-correct via
  `GetMonitorInfo`). On a single monitor it just uses that one.

> **Heads-up on cache tokens:** `cache_read_input_tokens` are re-counted on every message and can
> reach *millions* per window for heavy users — that's why the gauge defaults are large. If a globe
> starts empty, raise that window's gauge max; if it never drains, lower it.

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
for **Reset orb position**, **Open config file**, **Reload config**, and **Quit**.

## Why there's no "live API quota" readout

A reasonable ask is "just call the Claude API and show my real session %, reset time, and weekly
limit." That isn't possible for a **Pro/Max subscription** — and this was verified empirically:

- The OAuth subscription token authenticates fine (`Authorization: Bearer` + `anthropic-beta:
  oauth-2025-04-20`), but a `/v1/messages` **429** returns only `x-should-retry: true` — **no**
  `retry-after`, **no** reset time, **no** `anthropic-ratelimit-unified-*` headers.
- Anthropic's usage-reporting surfaces — the **Admin API `usage_report`** and the
  **`anthropic-ratelimit-*`** headers — belong to **API-organization accounts** and need an
  admin/API key (`sk-ant-…`). They don't exist for an OAuth subscription.
- Claude Code's own `/usage` reads a **private, undocumented endpoint**; replicating it would be
  fragile (breaks on any update) and a passive monitor would otherwise have to spend your tokens
  on probe calls.

So both globes are derived locally from transcripts, and the stats panel also applies published
per-million-token **list prices** (cache writes ×1.25, cache reads ×0.1) for an approximate cost.
Treat the %, the "frees up" estimate, and the cost as estimates — not billing truth.

## Configuration

Settings live in a plain JSON file created on first run at
`%APPDATA%\tokenwatcher\config.json`. Edit it, then **Reload config** from the tray (no restart).

| Key | Default | Meaning |
|---|---|---|
| `SessionGaugeMax` | `2000000` | Tokens that empty the blue mana globe (5h session "full tank"). |
| `SessionWindowHours` | `5.0` | Length of the session window (blue globe). |
| `WeeklyGaugeMax` | `20000000` | Tokens that empty the red health globe (7-day "full tank"). |
| `WeeklyWindowHours` | `168.0` | Length of the weekly window (red globe), 168h = 7 days. |
| `RefreshSeconds` | `10` | How often to recompute (min 10). |
| `Opacity` | `90` | Orb opacity, 10–100 (%). |
| `WarnThreshold` | `80` | Usage % at which the orb starts pulsing. |
| `OrbDiameterPx` | `96` | Orb size in device-independent pixels. |
| `FallbackBottomOffsetPx` | `48` | Bottom offset used if the taskbar can't be measured. |
| `LeftMarginPx` | `12` | Gap from the left screen edge (default placement). |
| `BottomGapPx` | `14` | Gap between the orb and the taskbar (default placement). |
| `PosX` / `PosY` | `null` | Saved orb top-left (physical px), written when you drag it. **Reset orb position** clears these. |

## Privacy

100% local. **No network calls, no admin rights.** TokenWatcher only *reads* your transcript files
to count tokens; it never reads message content or transmits anything. It reads
`.credentials.json` only to note your subscription tier and never logs any secret from it.

## Known limitations (v1)

- Assumes the taskbar is on the **bottom** edge. Side/top/auto-hide taskbars fall back to a fixed
  offset.
- The usage numbers are estimates (see above), not your real Claude limits.
- "Frees up ≈" reflects rolling-window expiry of the oldest usage, not a hard server reset.

## Project layout

| File | Role |
|---|---|
| `Config.cs` | Load/save settings, defaults, first-run creation. |
| `DataReader.cs` | Tolerant JSONL reader + pure `ParseLine`. |
| `UsageCalculator.cs` | Pure rolling-window math → health + detailed breakdown. |
| `Pricing.cs` | List-price table → approximate dollar cost. |
| `OverlayWindow.xaml(.cs)` | The orb: render, drain, warning pulse, drag, hover-close, click. |
| `StatsWindow.xaml(.cs)` | The click-to-open local reconciliation panel. |
| `Positioner.cs` / `NativeMethods.cs` | DPI-correct monitor placement, dragging, panel placement. |
| `TrayController.cs` | System-tray icon, menu, tooltip. |
| `App.xaml.cs` | Coordinator: single instance, timer, wiring. |
| `TokenWatcher.Tests/` | xUnit tests for the calculator and reader. |
