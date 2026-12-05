# VernierDNS Design Specification

## Design Read

Reading this as: Windows desktop network utility for power users and developers, in a Precision Network Instrument style, dial ENERGY 2 / RHYTHM 2 / MOTION 1.

### Dials

- **ENERGY 2 (Balanced)**: Calm warm-charcoal or warm-stone surfaces paired with one high-contrast amber primary action button (`Scan & Switch Best` / `Run DNS Leak Test`) and clear tabular latency telemetry.
- **RHYTHM 2 (Consistent with structural breaks)**: The top Hero Instrument Panel anchors the window with current adapter and resolver telemetry, followed by a two-tab navigation strip (`DNS Benchmark` and `DNS Leak Test`) with inline provider filtering, a compact Control Strip, conditional status/error banners, a spacious 36px-row data table, and a pinned progress footer.
- **MOTION 1 (Hover states and progress fill only)**: Button hover/pressed fills, keyboard-only focus ring repainting (`ShowFocusCues`), and deterministic progress bar width updates. Zero idle animations, pulsing dots, or decorative loops.

---

## Color Palette and WCAG AA Contrast Verification

All contrast ratios were computed using `contrast-check.py` (`WCAG 2.x` relative luminance formula). Normal text requires `>= 4.5:1`; non-text interactive boundaries and focus rings require `>= 3.0:1`.

### Dark Mode Tokens (`ThemeMode = "Dark"`)

| Token | Hex | RGB | Role |
|---|---|---|---|
| `BgRoot` | `#141311` | `20, 19, 17` | Window backdrop |
| `BgCard` | `#1C1A17` | `28, 26, 23` | Rounded instrument panels and table surface |
| `BgCardAlt` | `#26231F` | `38, 35, 31` | Secondary controls, table headers, inputs |
| `BgRowAlt` | `#181614` | `24, 22, 20` | Alternating table rows |
| `BgHover` | `#332F29` | `51, 47, 41` | Hovered buttons and selected table rows |
| `BgActiveRow` | `#1D2C22` | `29, 44, 34` | Currently active DNS row highlight |
| `BgErrorBanner` | `#3A1B1B` | `58, 27, 27` | Inline error banner surface |
| `BgDisabled` | `#201E1A` | `32, 30, 26` | Disabled button and input fill |
| `Border` | `#7A7368` | `122, 115, 104` | Interactive button, checkbox, and dropdown borders |
| `BorderSubtle` | `#3A3630` | `58, 54, 48` | Non-interactive rounded panel and row dividers |
| `TextPrimary` | `#F5F2EB` | `245, 242, 235` | Primary labels, headings, data values |
| `TextSecondary` | `#C8C2B8` | `200, 194, 184` | Supporting metadata and IP columns |
| `TextMuted` | `#A69F93` | `166, 159, 147` | Field labels, capability tags, disabled text |
| `Accent` | `#F59E0B` | `245, 158, 11` | Focal CTA fill, active tab, checkbox fill, progress fill |
| `AccentHover` | `#FBBF24` | `251, 191, 36` | Primary CTA hover fill |
| `AccentText` | `#141311` | `20, 19, 17` | Text and checkmark on amber fill |
| `AccentTextOnSurface` | `#F59E0B` | `245, 158, 11` | Active IP readout and section headings |
| `FocusRing` | `#F59E0B` | `245, 158, 11` | 2px keyboard focus ring (`ShowFocusCues`) |
| `Success` | `#34D399` | `52, 211, 153` | `OK`, `ACTIVE`, `Matches Active DNS`, low latency (`< 30 ms`) |
| `SuccessFill` | `#065F46` | `6, 95, 70` | `NO LEAK` badge surface |
| `Warning` | `#FBBF24` | `251, 191, 36` | `LOSS`, elevation prompt, medium latency |
| `Danger` | `#F87171` | `248, 113, 113` | `TIMEOUT`, `HIJACK`, `ISP Leak`, high latency |
| `DangerTextOnBanner` | `#FCA5A5` | `252, 165, 165` | Error banner cause text |
| `DangerFill` | `#B91C1C` | `185, 28, 28` | `Cancel Scan`, `LEAK` badge, and error action fill |
| `DangerHover` | `#DC2626` | `220, 38, 38` | `Cancel Scan` hover fill |

### Light Mode Tokens (`ThemeMode = "Light"`)

| Token | Hex | RGB | Role |
|---|---|---|---|
| `BgRoot` | `#F5F3EE` | `245, 243, 238` | Warm stone-paper window backdrop |
| `BgCard` | `#FFFFFF` | `255, 255, 255` | Rounded instrument panels and table surface |
| `BgCardAlt` | `#EBE7DF` | `235, 231, 223` | Secondary controls, table headers, inputs |
| `BgRowAlt` | `#F8F7F4` | `248, 247, 244` | Alternating table rows |
| `BgHover` | `#E2DDD3` | `226, 221, 211` | Hovered buttons and selected table rows |
| `BgActiveRow` | `#E6F4EC` | `230, 244, 236` | Currently active DNS row highlight |
| `BgErrorBanner` | `#FDECEC` | `253, 236, 236` | Inline error banner surface |
| `BgDisabled` | `#E5E0D7` | `229, 224, 215` | Disabled button and input fill |
| `Border` | `#7A7368` | `122, 115, 104` | Interactive button, checkbox, and dropdown borders |
| `BorderSubtle` | `#D6D0C4` | `214, 208, 196` | Non-interactive rounded panel and row dividers |
| `TextPrimary` | `#1A1815` | `26, 24, 21` | Primary ink text and data values |
| `TextSecondary` | `#4A453E` | `74, 69, 62` | Supporting metadata and IP columns |
| `TextMuted` | `#5C564D` | `92, 86, 77` | Field labels, capability tags, disabled text |
| `Accent` | `#B45309` | `180, 83, 9` | Deep burnt-amber focal CTA, active tab, checkbox fill |
| `AccentHover` | `#92400E` | `146, 64, 14` | Primary CTA hover fill |
| `AccentText` | `#FFFFFF` | `255, 255, 255` | White text and checkmark on burnt-amber fill |
| `AccentTextOnSurface` | `#92400E` | `146, 64, 14` | Active IP readout and section headings |
| `FocusRing` | `#B45309` | `180, 83, 9` | 2px keyboard focus ring (`ShowFocusCues`) |
| `Success` | `#065F46` | `6, 95, 70` | `OK`, `ACTIVE`, `Matches Active DNS`, low latency (`< 30 ms`) |
| `SuccessFill` | `#065F46` | `6, 95, 70` | `NO LEAK` badge surface |
| `Warning` | `#9A3412` | `154, 52, 18` | `LOSS`, elevation prompt, medium latency |
| `Danger` | `#B91C1C` | `185, 28, 28` | `TIMEOUT`, `HIJACK`, `ISP Leak`, high latency |
| `DangerTextOnBanner` | `#991B1B` | `153, 27, 27` | Error banner cause text |
| `DangerFill` | `#B91C1C` | `185, 28, 28` | `Cancel Scan`, `LEAK` badge, and error action fill |
| `DangerHover` | `#991B1B` | `153, 27, 27` | `Cancel Scan` hover fill |

### Key Verified Contrast Ratios (`contrast-check.py`)

| Pairing | Dark Ratio | Light Ratio | Threshold | Result |
|---|---|---|---|---|
| `TextPrimary` on `BgRoot` | `16.61:1` | `15.98:1` | `4.5:1` | PASS |
| `TextPrimary` on `BgCard` | `15.53:1` | `17.72:1` | `4.5:1` | PASS |
| `TextPrimary` on `BgCardAlt` | `13.99:1` | `14.37:1` | `4.5:1` | PASS |
| `TextSecondary` on `BgCard` | `9.81:1` | `9.49:1` | `4.5:1` | PASS |
| `TextMuted` on `BgCard` | `6.62:1` | `7.26:1` | `4.5:1` | PASS |
| `AccentText` on `Accent` | `8.65:1` | `5.02:1` | `4.5:1` | PASS |
| `AccentTextOnSurface` on `BgCard` | `8.08:1` | `7.09:1` | `4.5:1` | PASS |
| `Success` on `BgCard` | `9.03:1` | `7.68:1` | `4.5:1` | PASS |
| `White` on `SuccessFill` (`NO LEAK` badge) | `7.68:1` | `7.68:1` | `4.5:1` | PASS |
| `White` on `DangerFill` | `6.47:1` | `6.47:1` | `4.5:1` | PASS |
| `DangerTextOnBanner` on `BgErrorBanner` | `8.18:1` | `7.28:1` | `4.5:1` | PASS |
| `Border` on `BgCardAlt` | `3.34:1` | `3.80:1` | `3.0:1` | PASS |
| `FocusRing` on `BgCard` | `8.08:1` | `5.02:1` | `3.0:1` | PASS |
| `FocusRing` on `BgErrorBanner` | `7.23:1` | `4.40:1` | `3.0:1` | PASS |

---

## Custom Controls & Visual Fixes

- **`RoundedPanel`**: Smooth double-buffered panel with `8px` corners and `1px` `BorderSubtle` outlines.
- **`ThemedComboBox`**: Owner-drawn dropdown + custom `WM_PAINT` frame replacing the stock Win32 bright-white dropdown chrome in Dark mode.
- **`ThemedCheckBox`**: Custom-painted rounded `16x16` checkbox in the amber accent palette with `TextFormatFlags.NoPrefix`.
- **`ApplyControlDarkChrome`**: Applies `AllowDarkModeForWindow` and `SetWindowTheme("DarkMode_Explorer" / "Explorer")` so `ListView`, `ListBox`, and `TextBox` scrollbars match the active theme.
- **No `"_"` Mnemonic Prefix Bug**: All `Label` controls set `UseMnemonic = false` and all `TextRenderer.DrawText` calls pass `TextFormatFlags.NoPrefix`, so `"Scan & Switch Best"`, `"Settings & Custom DNS"`, and `"Control D Ads & Tracking"` render `&` literally.
- **Keyboard-Only Focus Rings (`ShowFocusCues`)**: Focus rings appear during keyboard navigation (`Tab`) and stay hidden after mouse clicks or initial startup.
- **Provider Brand Icons (`ProviderIconRenderer.cs`)**: `22x22` cached geometric emblems in the benchmark table and `32x32` emblem in the Hero panel (`36px` table row height).

---

## Views and UI States

1. **Hero Instrument Panel (`_pnlHero`)**: Adapter selector (`370px` wide), `Refresh`, privilege indicator (`Admin: Elevated` / `Elevate as Admin`), `Switch to Light` / `Switch to Dark`, `32x32` active provider icon, active provider heading, IPv4 readout, DoH + scan timestamp, and action buttons (`Scan & Switch Best`, `Scan Only`, `Restore DHCP`).
2. **View Switcher & Filter (`_pnlTabs`)**: `DNS Benchmark` (`Ctrl+1`) and `DNS Leak Test` (`Ctrl+2`), plus instant text filter (`_txtSearch` + `Clear`) on the Benchmark view.
3. **DNS Benchmark View**: Control strip (`Pool`, `Auto-Switch`, `Every`, `Min Gain`, `Windows 11 DoH`, `Settings & Custom DNS`), error/empty banners, zero-match overlay, and sortable `BufferedListView` with 36px rows and rounded latency bars.
4. **DNS Leak Test View**: Summary panel with verdict badge (`READY`, `TESTING`, `NO LEAK`, `LEAK`, `MIXED`, `ERROR`), actionable recommendation, `Run DNS Leak Test` / `Cancel Leak Test`, `Copy Leak Report`, empty state banner, and observed egress resolver table.
5. **Footer (`_pnlFooter`)**: Progress bar, live operation status, auto-scan countdown, and `Activity Log`.

---

## App Icon (`assets\icon.png` / `assets\app.ico`)

- Minimalist flat geometric icon on `#1C1A17` warm charcoal rounded square with a `#F59E0B` hairline border, two concentric `#F5F2EB` warm ivory open vernier/signal arcs, a radial precision tick mark, and a `#F59E0B` center dot.
- `build.ps1` packages `assets\icon.png` into multi-resolution `assets\app.ico` (`16`, `32`, `48`, `64`, `256` px).

---

## Keyboard Shortcuts

- `Ctrl+1` / `Ctrl+2`: Switch between `DNS Benchmark` and `DNS Leak Test`
- `F5`: Run `Scan Only` (on Benchmark view) or `Run DNS Leak Test` (on Leak Test view)
- `Ctrl+Shift+S`: Run `Scan & Switch Best`
- `Enter` on selected benchmark row: Switch active adapter to that DNS provider
- `Ctrl+T`: Toggle Dark / Light theme and persist `ThemeMode`
- `Ctrl+L`: Open `Activity Log`
- `Escape`: Cancel active scan/leak test, or close `SettingsDialog` / `ActivityLogDialog`

---

## R-31 Design Decisions (One-Line Reasons)

- **Warm charcoal / stone + single amber accent (`#F59E0B` dark, `#B45309` light)**: Reduces glare across long monitoring sessions while concentrating visual weight on the primary action button and active telemetry.
- **Custom `ThemedComboBox`, `ThemedCheckBox`, `RoundedPanel`, and `DarkMode_Explorer` scrollbars**: Replaces unstyled Win32 white dropdowns, sharp boxes, and bright scrollbars so every control belongs to one instrument surface.
- **22x22 and 32x32 geometric provider icons**: Makes scanning 26+ resolvers faster by pairing brand silhouettes with tabular IPv4 columns inside comfortable 36px rows.
- **Two-tab workspace (`DNS Benchmark` + `DNS Leak Test`)**: Separates latency optimization from egress leak verification without crowding a single view or spawning extra windows.
- **Strict `TextFormatFlags.NoPrefix` + `UseMnemonic = false`**: Eliminates WinForms `&` -> `_` accelerator rendering artifacts on labels and provider names.
- **Keyboard-only `ShowFocusCues` focus rings**: Keeps mouse interactions visually calm while guaranteeing high-contrast 2px focus rings as soon as the user navigates with `Tab`.
