# Design system: shared tokens for Crippled Toe and Dragon These Dungeons

One token source, two apps:
- **Crippled Toe** (Flutter) uses the `cyber` theme.
- **Dragon These Dungeons** (`tomasakko/dndBattlemap`, Angular) uses `grey` (default), `bordeaux` and `dark-blue`.

Tokens follow the DTCG 2025.10 format and build with Style Dictionary 5 to CSS variables, SCSS and typed Dart constants.

## Build

```bash
cd design-system
npm i -D style-dictionary@5
node build.mjs          # writes build/ (git-ignored); build-sample/ is a checked-in copy
```

| Output | Contents | Use |
|---|---|---|
| `build/css/tokens.css`, `build/scss/_tokens.scss` | Base scales | Angular `styles.css` |
| `build/css/<theme>.css`, `build/scss/_<theme>.scss` | Semantic colours, `:root` for grey, `html[data-theme='<id>']` for the rest | Same theme switch as dndBattlemap's ThemeService |
| `build/dart/tokens.dart` | `abstract final class Tokens` with `Color`, `double`, `BoxShadow`, `Shadow`, `BorderSide`, `Duration`, `Cubic`, `LinearGradient`, records for the rays | Flutter, wrapped in a `ThemeExtension` |
| `build/dart/<theme>_colors.dart` | `CyberColors`, `GreyColors`, ... | One per theme |

The Dart output was type-checked with Dart 3.14 (`dart analyze`, no issues), using stand-ins with Flutter's const constructors.

## Token files

- `tokens/base.tokens.json`: palettes, fonts, spacing, radius, cut corners, borders, shadows and glows, motion, background gradient, light rays, chart series, coin colours and sizes.
- `tokens/themes/*.tokens.json`: the **same 27 semantic colours** in every theme (`bg`, `surface`, `text`, `text-muted`, `accent`, `gain`, `loss`, `warning`, ...). Components only use these, so a component built for one app works in the other.

## Crippled Toe (cyber) at a glance

Taken from the approved cyberpunk screens (design canvas, 18 Dec 2026):

| Role | Token | Value |
|---|---|---|
| Background | `color.bg` + `gradient.background` | `#020615`; 160° gradient `#061033` → `#030a22` → `#01040f` |
| Light rays | `effect.rays-beams`, `rays-glow`, `rays-fade` | 5 beams from (-180, -260) px, colour `#96d2ff` at 10–20%, radial glow, faded out by 1100 px |
| Panels | `color.surface`, `border.hairline`, `cut.md` / `cut.lg` | `rgba(6,12,32,.8)`, 1px cyan at 18%, 8/14 px clipped corners |
| Accent | `color.accent`, `color.accent-alt`, `color.on-accent` | cyan `#00e5ff`, magenta `#ff2bd6`, `#020615` |
| Text | `color.text`, `text-secondary`, `text-muted` | `#e8f1ff`, `#c9d6ee`, `#8a98b8` |
| Gain / loss | `color.gain`, `color.loss` (+ `-bg`) | `#3dffa8`, `#ff5c8a`; always with ▲▼ or +/−, never colour alone |
| Warning | `color.warning` (+ `-bg`) | `#ffd400` ("Soon" badges, caution) |
| Coins | `color.coin.*`, `opacity.coin-tint-*` | BTC `#f7931a`, ETH `#627eea`, SOL `#9945ff`, ADA `#2a71d0`, XRP `#c9d6ee`; row fill 16%, edge 55% |
| Chart series | `color.chart.series-1..6`, `chart.other` | `#00a9c2 #e07a24 #f22fcf #4f86ff #b39500 #a070ff`, then `#8a98b8` for "Other" |
| Fonts | `font.family.display`, `font.family.body` | Silkscreen (headings only), Chakra Petch (everything else, numbers too) |
| Glow | `shadow.glow-accent`, `text-shadow.glow-accent` / `glow-hero` | Neon glow on active dots, headings, P&L number |

### Notes on colour
- **Chart series** are for coins without a brand colour and for multi-line charts. They are slightly darker than the neon accents on purpose: the series passed every check of the palette validator on `#020615` (lightness band, chroma, colour-blind separation, contrast). Use them in fixed order, never cycled; a 7th+ series goes into "Other".
- **Coin brand colours** stay as approved, but ETH `#627eea` and SOL `#9945ff` are hard to tell apart (also for colour-blind users). In the donut, keep the gaps between slices and the coin labels/legend so identity never relies on colour alone.
- Gain/loss are status colours, never chart series.

## Flutter notes
- Inset shadows (Dragon These Dungeons panels) have no Flutter equivalent and are left out of `tokens.dart`; cyber uses `border.*` instead.
- Clipped corners: `BeveledRectangleBorder` cuts all four corners; the design cuts only top-right and bottom-left, so use a small custom `ShapeBorder`/`CustomClipper` sized from `Tokens.cutMd`.
- Light rays: draw with a `CustomPainter` (a `SweepGradient` around `origin` with the beam stops, plus a `RadialGradient` glow), masked by `effectRaysFade`.
- Letter spacing tokens are in em: multiply by the font size for Flutter's `letterSpacing`.

## Dragon These Dungeons notes
Source: `tomasakko/dndBattlemap`, `src/styles.css` (from the "D-D-Battlemap" Figma file). Values hard-coded in component CSS were grouped into scales (6px radius → 8px; odd spacings 1/5/9/14px are not in the scale). The new semantic colours (`gain`, `loss`, `warning`, `accent`, ...) got sensible values in the D&D themes so shared components work there too.

### Components worth porting to Flutter (Widgetbook) + Storybook (Angular)
Button (field, pill, primary, danger), text field and select, search bar, dialog and confirm dialog, collapsible sidebar / nav rail, panel tabs, bottom drawer, theme picker. Not shared: map, water, statblocks, initiative tracker.
