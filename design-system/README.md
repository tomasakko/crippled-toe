# Shared design system: Dragon These Dungeons → Crippled Toe

Source: `tomasakko/dndBattlemap` (Angular 22, "D&D Session Helper"), last commit 10 Dec 2026.
Not `tomasakko/dungeonsAndDragons`: that is a 2025 Next.js starter with default create-next-app styles only.

## What the source has
- Tokens already exist as CSS custom properties in `src/styles.css` (comment says they come from the "D-D-Battlemap" Figma file), plus 3 colour themes (Grey default, Bordeaux, Dark blue) switched via `html[data-theme]`.
- Many values are still hard-coded in component CSS (font sizes 9–40px, gaps 1–12px, radii 2/3/4/6/8/10/40/50%/61/70px, ~15 different black-alpha shadows). These were normalised into scales here.
- Dark-only UI. Font: Kiwi Maru (Google Fonts) + Material Symbols Outlined.
- No Storybook, no Figma tokens export yet.

## Files
- `tokens/base.tokens.json`: palette, font, spacing, radius, shadow, motion, layout sizes (DTCG 2025.10 format).
- `tokens/themes/{grey,bordeaux,dark-blue}.tokens.json`: semantic colours (`color.bg`, `surface`, `highlight`, `field`, `text`, `error`, ...). Components should only use these.
- `style-dictionary.config.mjs` + `build.mjs`: builds CSS variables, SCSS and Dart per theme. Verified with Style Dictionary 5; sample output in `build-sample/`.

## Normalisations to decide on
- Radius 6px and 61/70px pills folded into `radius.lg` (8) and `radius.pill` (40).
- Odd spacings (1, 5, 9, 14px) not in the scale; would become nearest step when refactoring.
- `#5e5e5e`/`#20221d` (HP bar) and water gradient left out as battlemap-specific.
- Crippled Toe will need tokens DTD doesn't have: gain/loss (green/red), chart series, a light mode, and probably a more neutral font than Kiwi Maru. Add them to the shared base so both apps get them.

## Components: port natively to Flutter (Widgetbook) + Storybook in Angular
| Component (Angular source) | Flutter widget | Why |
|---|---|---|
| Raised field button + pill button (`ui.css`, `modal-dialog.css`) | `AppButton` (variants: field, pill, primary, danger; sizes compact/page) | Used everywhere |
| Sunken text field / select / textarea (`.ui-page-form`, `.ui-panel-form`) | `AppTextField`, `AppSelect` | Amount inputs, alert forms |
| Search pill with results popover (`suite/search`) | `AppSearchBar` | Coin search |
| Modal + confirm dialog (`shared/ui/modal-dialog`, `confirm-dialog`) | `AppDialog`, `showConfirm()` | Confirm before actions |
| Collapsible sidebar nav (`suite/shell/app-nav`) | `AppNavRail` (expanded 215 / collapsed 82) | Desktop layout |
| Panel tabs joined to panel (`suite/shell/panel-tabs`) | `AppPanelTabs` | Portfolio/news/alerts tabs |
| Bottom drawer with header (`.ui-drawer`) | `AppDrawerPanel` | Details sheets |
| Theme menu with swatches (`suite/shell/theme-menu`) | `ThemePicker` | Same 3 themes in both apps |

Not worth sharing (D&D-specific): map/Leaflet, water canvas, statblocks, initiative tracker, area editor, marker popup, player screen. `dropdown-picker` and `.ui-toolbar` are still unstyled (system colours), so restyle first before porting.

## Suggested next steps (need Toma's OK before any PR)
1. Put tokens in their own small repo or folder (e.g. `design-tokens`), published as npm package + Dart package, or as a git submodule.
2. PR on dndBattlemap: replace `styles.css` variables with the generated CSS, replace hard-coded values, add Storybook for the 8 components above.
3. In Crippled Toe (phase 1/2): consume the Dart output via a `ThemeExtension`, build the widgets above in Widgetbook.
