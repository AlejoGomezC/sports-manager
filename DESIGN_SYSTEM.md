# Sports Manager Design System

This is the canonical visual reference for the App Shell and design system.
Sprint 01, Task 08.2 records the approved direction and the initial parameters
for prototyping. It does not authorize implementation or define business modules.
Follow the repository [agent instructions](AGENTS.md) when applying it.

## Product principles

- Design for club administrators, managers, and staff doing repeated operational
  work. Prioritize legibility, predictable navigation, and clear actions over
  decoration. Athlete-facing experiences are not the foundation target.
- Express premium quality through alignment, hierarchy, typography, and consistent
  interaction states. Avoid fitness-app styling and generic dashboard ornament.
- Let the brand evoke tennis through color without relying on tennis imagery or
  terminology in the shared shell. Preserve room for other sports.
- Use Liquid Glass only to distinguish a navigation or floating layer. Tables,
  forms, and other dense content remain solid.

## Color and Balanced Identity

The approved brand palette is not the full semantic palette:

| Brand color  | Value     | Intended role                                  |
| ------------ | --------- | ---------------------------------------------- |
| Graphite     | `#151816` | Strong neutral, light-theme primary, dark base |
| Charcoal     | `#343A32` | Secondary neutral and dark selected surface    |
| Optic Yellow | `#D7F52B` | Brand signature and exceptional emphasis       |
| Soft Lime    | `#EAF6B1` | Selected navigation in the light theme         |
| Off White    | `#F6F7F2` | Light canvas, dark-theme text and primary fill |

Default primary actions are neutral. Reserve yellow for identity, the dark
navigation indicator, and a particularly important action when it genuinely
needs to stand above the default primary. Use Graphite labels on yellow. If
the yellow fill does not distinguish the control from its surroundings, add an
adequately contrasting boundary. Do not use yellow for ordinary hover states,
warning messages, or text on light surfaces. Do not rely on hue alone to signal
selection or status.

### Semantic roles

The role mapping follows the approved direction. Supporting hex values are
initial candidates, not final interaction tokens. In the primary-action row,
the fill is listed before the label.

| Role                   | Light theme                          | Dark theme                               |
| ---------------------- | ------------------------------------ | ---------------------------------------- |
| Canvas                 | Off White                            | Graphite                                 |
| Solid work surface     | White `#FFFFFF`                      | `#222722`                                |
| Primary text           | Graphite                             | Off White                                |
| Secondary text         | `#555E56`                            | `#B8C0B7`                                |
| Default primary action | Graphite / Off White                 | Off White / Graphite                     |
| Selected navigation    | Soft Lime, Graphite label and marker | Charcoal, Off White label, yellow marker |
| Functional boundary    | `#788178`                            | `#707970`                                |
| Focus on work surfaces | `#345AC8`                            | `#A9BCFF`                                |

Use spacing and subtle separators for decorative grouping. Keep decorative
separators distinct from boundaries necessary to recognize a field, control,
or state. Do not reuse a focus color against arbitrary fills without checking
the adjacent colors; use an offset with a contrasting gap or a two-tone ring
where needed.

Status colors are independent of the brand. These foreground candidates apply
to text and icons against Off White and `#222722`, respectively; they do not
specify badge fills. Add a readable label and an icon where it helps scanning.

| Status      | Light text / icon | Dark text / icon |
| ----------- | ----------------- | ---------------- |
| Success     | `#176044`         | `#89D7AC`        |
| Warning     | `#795100`         | `#F5CA78`        |
| Error       | `#A12C37`         | `#FFAAB0`        |
| Information | `#2855A3`         | `#ADC7FF`        |

## Typography, spacing, and radius

Use Geist Variable as the single UI family, with a system fallback while it
loads. Inter is the alternative if Geist fails validation, not a second
family to ship. Start with one self-hosted variable WOFF2 and retain the
license notice for the selected release. The
[upstream Geist project](https://github.com/vercel/geist-font) publishes under
SIL OFL 1.1; the exact font asset, its license, payload, and features still
need to be checked before adoption.

| Role                      | Size / line height | Weight  |
| ------------------------- | ------------------ | ------- |
| Page title                | 28 / 34 px         | 600     |
| Section title             | 20 / 28 px         | 600     |
| Local heading             | 16 / 24 px         | 600     |
| Body, controls, and table | 14 / 21 px         | 400–500 |
| Noncritical metadata      | 12 / 17 px         | 400–500 |

The 28, 14, and 12 px sizes are approved starting parameters. Other scale
values are provisional. Express type in relative units in implementation.
Do not use metadata sizing for instructions, errors, or critical actions.
Right-align comparable numeric values and use tabular figures where the
chosen font asset supports them.

Reuse a small spacing rhythm: tighter inside controls and related groups,
more generous between sections. Align content gutters across views. Do not
trade away pointer target size to make dense tables more compact. Use a modest
shared radius for controls and a larger radius only where it helps identify an
overlay or panel. Do not fix a full spacing or radius scale before testing
the shell, table, and form samples.

## Material, elevation, and motion

Use conventional glassmorphism on one navigation surface at a time. Start
with a 52% surface tint, 16 px of backdrop blur and 125% backdrop saturation.
Keep a continuous neutral canvas with one restrained tonal shift behind
navigation, plus a translucent edge and soft shadow. Keep text opaque. Avoid
optical refraction, artificial glow, stacked blur and animated blur.

Build the design around an opaque equivalent. Use it when backdrop filtering
is unavailable, when reduced transparency is requested where supported, or
when a translucent surface fails contrast or performance validation.

Start with **150 ms** for interaction transitions and drawer motion. Motion
should communicate a state or spatial change, not delay interaction. Honor
`prefers-reduced-motion` by removing nonessential movement and transitions;
preserve immediate visual and accessible state feedback.

## App Shell and responsive behavior

The Task 12 App Shell is the approved visual reference for future modules.
Follow the [Product Roadmap](PRODUCT_ROADMAP.md) for functional scope: Finances
is the primary module, and unavailable destinations must not act as links.

- **Sidebar:** start at **240 px** on desktop. Show identity and labeled
  destinations with a clear current-page state. Keep one level visible
  initially; add hierarchy only when the approved information architecture
  needs it.
- **Sidebar organization:** keep the brand at the top, let primary navigation
  fill the available space, and place theme, Settings and the account summary
  below it. Keep the panel scrollable on short viewports. Use the same controls
  in the mobile drawer, with a labeled Light, Dark and System radio group.
- **Header:** omit the global desktop header. Align the page heading near the
  top of the floating sidebar and keep a compact mobile header for the drawer
  trigger. Future modules own their contextual page headers and relevant
  actions; do not add placeholder business actions to the shell.
- **Floating shell:** use a consistent exterior inset on a full-width canvas,
  without centering the shell in a maximum-width wrapper. Apply glass only to
  the sidebar or drawer; keep the mobile header and content solid.
- **Main:** provide a main landmark, a clear page title, consistent gutters,
  and solid data surfaces. Keep wide-table scrolling local when two-dimensional
  layout is essential; the shell itself should reflow.
- **Narrow layouts:** collapse the sidebar into a labeled, on-demand drawer
  when the content needs the space. Choose the breakpoint by testing usable
  content width, not by device labels. Keep destinations and current state
  consistent across widths and themes; do not start with an icon-only rail.
  For a modal drawer, move focus inside, keep keyboard focus within it while
  open, close with Escape, and restore focus to the trigger on dismissal.
  After navigation, place focus at a sensible destination in the new view.

## Accessibility and validation

Target [WCAG 2.2 AA](https://www.w3.org/TR/WCAG22/) in both themes. Require at
least 4.5:1 for normal text, 3:1 for WCAG-defined large text, and 3:1 for
visual information necessary to identify controls and states against the
relevant adjacent colors. Label controls and inputs, use semantic navigation,
headings and tables, provide a skip link, and expose the current page with
`aria-current="page"`. Provide visible keyboard focus in a logical order;
sticky regions must not obscure it. Use pointer targets of at least
24 × 24 CSS px unless a WCAG exception applies, and make touch controls
larger where practical. Do not encode instructions or errors by color alone.

### Verified at design review

The following ratios were calculated from solid sRGB colors using WCAG
relative luminance. They do not validate glass, state treatments, or a
rendered interface.

| Pair                                                          | Ratio                    | Implication                           |
| ------------------------------------------------------------- | ------------------------ | ------------------------------------- |
| Graphite / Off White                                          | 16.61:1                  | Neutral primary and label pairing     |
| Graphite / Optic Yellow                                       | 14.47:1                  | Legible label on exceptional action   |
| Optic Yellow / Off White; / White                             | 1.15:1; 1.24:1           | Not a functional boundary on light    |
| Graphite / Soft Lime; Soft Lime / Off White                   | 15.60:1; 1.06:1          | Legible label; use a selection marker |
| Charcoal / Graphite                                           | 1.53:1                   | Insufficient as sole functional edge  |
| Secondary text on corresponding work surfaces                 | Above 6:1 in both themes | Validate other adjacencies separately |
| Functional boundary / Off White; / dark surface, respectively | 3.74:1; 3.37:1           | Starting border pairs only            |
| Focus / Off White; / dark surface, respectively               | 5.67:1; 8.20:1           | Validate the ring next to controls    |
| Status foregrounds / Off White or dark surface                | 6.52:1–9.85:1            | Recalculate if badge fills change     |

### Pending prototype acceptance

- Check contrast in both themes across actual adjacencies and default, hover,
  focus, active, selected, and applicable disabled states. Measure composite
  glass over the lightest and darkest permitted backdrops. Test opaque,
  reduced-transparency, and forced-colors rendering.
- Exercise the full keyboard path, skip link, current-page announcement,
  drawer focus handling, and sticky-region focus visibility. Check zoom,
  text resizing, reflow at 320 CSS px equivalent, touch targets, and localized
  horizontal scrolling for data tables. Combine automated checks with manual
  keyboard and assistive-technology checks.
- Check Geist in a representative table and form with Spanish diacritics,
  long names, dates, amounts, percentages, and ambiguous characters such as
  I/l/1. Verify glyph coverage, tabular figures, font payload and fallback
  layout behavior. Compare Inter only if Geist fails the requirements.
- Compare identical opaque and glass shells while scrolling and opening the
  drawer on representative hardware and browsers. Confirm reduced-motion
  behavior and use the solid surface if the effect costs responsiveness.
- Refine supporting tokens, breakpoint, spacing, and radii from the prototype.
  Record departures from approved direction before treating them as canonical.

## Minimum viable scope and implementation boundary

Use shared primitives for color, type, spacing, radius, and the minimum overlay
elevation. Expose semantic roles as CSS custom properties with theme overrides;
map them into the [Tailwind CSS 4 theme](https://tailwindcss.com/docs/theme)
instead of scattering raw values. Introduce component-specific tokens only
where a stable requirement cannot be expressed by shared roles.

Validate the shell and drawer, navigation link, primary and secondary actions,
a labeled field with help and error text, and a representative table.
Do not build a separate component library, a full token matrix, business
screens, or business modules for this foundation. Theme switching and
persistence mechanics, the final interaction values, and the browser test
matrix remain implementation considerations. No browser, font binary, or
performance validation has been completed by this specification.
