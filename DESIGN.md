# Neodash desktop design

The first screen answers two questions for a player getting ready to race. Which profile is active? Which UE4SS mods will load? Keep the launch action in the same row as the profile and show the enabled count below the list. A checkbox changes the draft immediately. The footer shows pending changes with Save and Discard until the player decides.

## Layout and interaction

- Use a 48-unit WinUI title bar with the loader icon, name and version on the left. Center My mods, Mod library and Settings across the window while leaving room for the Windows caption buttons. Hide the version first on smaller screens. Keep tooltips and accessible names if there is only room for icons.
- Give names and enabled state priority when space is tight. Keep search, filters and bulk actions together. Reserve the row menu for editing, repair, restore and uninstall.
- Use Add mod for local packages and Lua creation. Show Open in VS Code on the relevant Lua mod. Keep runtime setup, logs and recovery in Settings.
- Use the native focus indicators, tab order and motion preferences. Keep keyboard shortcuts for saving (Ctrl+S) and refreshing (F5). Use words for status and give icon-only controls an automation name.
- Distinguish an empty installation from an empty search, an unreadable folder and a missing game. Give one action that can resolve each state.

## Theme

[App.xaml](src/Neodash.ModLoader/App.xaml) owns shared theme brushes and styles. Use the system typeface with a 30-unit page title, 16-unit section headings and 13-unit supporting text. Use one bordered list surface with 10-unit corners and thin row dividers.

| Brush | Dark | Light |
| --- | --- | --- |
| Title bar | `#101622` | `#E1EBF5` |
| Workspace | `#151B27` | `#EEF4FA` |
| List surface | `#1C2432` | `#FFFFFF` |
| Row divider | `#324054` | `#D7E1EC` |
| Loader accent | `#56DFF5` | `#006783` |
| On accent | `#082332` | `#FFFFFF` |
| Secondary text | `#B3C4D8` | `#455A72` |

Reserve the loader accent for the main action and selection summary. Use a tinted selection background in the title bar. Native checkboxes follow the Windows accent. High contrast uses Windows window, text, highlight and highlight-text colors.

## Assets and visual review

The icon, game wordmark, loader logo and package artwork come from the existing [project assets](src/Neodash.ModLoader/Assets). The [My mods](docs/screenshots/mods.jpg) and [Mod library](docs/screenshots/library.jpg) images show the Windows app using an isolated copy of the UE4SS folders from a Steam installation and the live Neodash catalog. Refresh both images from real data after layout changes.

The desktop review covered title navigation, profile visibility, enabled counts, pending changes, discard, library actions and Settings at 200% display scaling. The dialog check covered new and renamed profiles, Lua creation, unsaved edits, configuration and progress. Settings labels were adjusted to fit. Include keyboard-only navigation, Windows contrast themes, Narrator and the smallest supported window in [manual release testing](tests/README.md#winui-smoke-checks).
