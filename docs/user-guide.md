# Using Neodash Mod Loader

You need Windows 10 or 11 on x64 and a Steam installation of Neodash. The portable EXE includes the .NET and Windows App SDK runtimes. Library refreshes and downloads require internet access. You can import local folders and ZIPs offline.

## First launch

1. [Download Neodash-Mod-Loader-win-x64.exe](https://github.com/Boosterfrank/Neodash-Mod-Loader/releases/latest/download/Neodash-Mod-Loader-win-x64.exe) or [build the EXE locally](development.md). Run it from a writable folder.
2. Let the loader detect Neodash through Steam or choose the game folder. You can select the installation root or its `Runway/Binaries/Win64` folder. The loader looks for `Runway-Win64-Shipping.exe`.
3. Close the game and choose **Install UE4SS**. CustomServer is optional. If UE4SS is already installed, you can skip setup and check its status in **Settings**.
4. Choose **Mod library** to install a package or **My mods → Add mod** to import a ZIP or folder. You can also drop packages onto the list. Only use mods from authors you trust.
5. Pick a profile, select the mods you want, choose **Save changes**, then **Launch Neodash**.

Close Neodash before changing files. The loader manages UE4SS folder mods. It does not manage PAK files.

## App updates

The portable app checks GitHub Releases on startup. You can also use **Settings → Check for updates**. Review the release notes and choose **Download update**. If you have unsaved mod changes, choose **Save and download** to apply them first or **Cancel** to keep editing. The loader verifies the file, replaces the running EXE in its current folder and restarts. If startup fails, the update worker tries to bring back the previous version.

**Update all** in the library updates managed mods. **Settings → UE4SS runtime → Install, update or repair** manages UE4SS separately.

### Moving from 1.4.1

When the one-time update is available, accept the prompt in the old loader. The migration opens the portable app and its folder at `%LOCALAPPDATA%\Programs\Neodash Mod Loader\`. Pin the new EXE or open it directly next time. Existing shortcuts still open the old loader. If you already have a different EXE at that destination, the migration preserves it.

You can also download the portable EXE directly. Both paths use the same settings, profiles and backups. Close the previous version before using the new one.

## My mods

Use the buttons in the title bar to switch between **My mods**, **Mod library** and **Settings**. My mods reads your installation’s `Mods` and `DisabledMods` folders. It skips the UE4SS support folders `Keybinds` and `shared`.

The [online catalog](https://neodashweb.pages.dev/modloader/mods/modlist.json) supplies the listings for **Mod library**. Each entry points to its own ZIP download. If the service is offline or returns an invalid listing, **Cached catalog** shows the last valid listing saved in `mod-library.json`. Its versions may be out of date. An installed mod can show **version unknown** if the loader has no record of its installed version.

When several local folders match different spellings of a catalog name, the loader needs a recorded installation or an explicit catalog folder list to treat them as one package. You can still manage each folder in **My mods**.

Search by name or entry point, then filter the list by enabled state. **Bulk edit** applies only to the rows shown. **Save changes** applies the entire draft, including edits outside the current filter. **Discard** returns to the last saved selection.

### Mod actions

Open a mod's action menu on **My mods** to access its folder, configuration, repair, backup restore, or uninstall action.

| Action | Behavior |
| --- | --- |
| Enable / disable | Changes take effect after **Save changes**. Disabled mods are kept in `DisabledMods` so they can be enabled again. |
| Open in VS Code | Opens the folder containing the mod's Lua entry point (`Scripts` or `Script`). Appears for Lua mods, including disabled and mixed Lua/DLL mods, and is disabled when VS Code isn't found. |
| Repair / reinstall | Reinstalls a package tracked by the loader using its recorded source. That source must still be available. |
| Restore last update backup | Restores the previous files, enabled state and recorded repair source. If an older backup has no download information, reimport the matching ZIP or folder to repair it. |
| Uninstall | Permanently deletes the mod's enabled and disabled copies, including files inside those folders. For a tracked package with multiple mod folders, all of its folders are removed. |

Keep a separate copy of any configuration or other files you want to retain before uninstalling.

### Creating a Lua mod

Choose **My mods → Add mod → Create Lua mod…**, enter a unique mod name, then choose **Create mod**. The loader creates `Mods/<name>/Scripts/main.lua`, registers it in `mods.txt`, and enables it in the active profile. The starter script prints a loaded message. Add your own Lua code to it. Existing enabled or disabled folders and package-owned names are protected from replacement.

Use the mod's action menu → **Open in VS Code** to edit its script folder. The loader finds standard user/system VS Code installations and portable installations on `PATH`. Installing VS Code is optional. You can also use **Open mod folder** and your preferred editor. Mod creation currently supports Lua only.

For Lua API examples and the script layout, see the official [UE4SS Lua mod guide](https://docs.ue4ss.com/dev/guides/creating-a-lua-mod.html).

### Mod packages

Supported packages contain UE4SS mod folders, such as a folder with `Scripts/`, `Script/main.lua`, or `dlls/`. ZIP packages may contain several mod folders or a supported wrapper layout. Archives containing a single mod directly at the root can be imported with a chosen folder name. See the [mod package installer](../src/Neodash.ModLoader/Core/Mods/ModPackageInstaller.cs) for the exact validation rules.

The **Entry point** column shows a mod's native DLL, Lua script, or both. Package updates replace the old mod folders, removing obsolete DLLs while keeping supported user configuration and a recovery snapshot. UE4SS updates also remove obsolete runtime DLLs recorded for that game. Unrelated DLLs and files inside user mod folders are preserved.

Downloads show transferred size, speed, percentage, and an approximate time remaining when the server supplies a total size. Operations support safe cancellation where available and report completion in a dismissible notice. Configuration editing uses a wider dialog and keeps your draft open if saving fails.

### Profiles

Use the profile controls on **My mods** to save and switch enabled-mod selections. Profiles store the names of enabled mod folders. Share the corresponding mods and configuration files separately. Importing a profile does not download missing mods. Install those packages separately.

If the game folder, active profile or enabled mods change while you are switching profiles, refresh **My mods** and choose the profile again. If saving the profile fails, the loader tries to restore the previous folders and the original `mods.txt` file.

### Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl+S` | Save pending enabled-mod changes on My mods. |
| `F5` | Refresh the current My mods or Mod library list. |

## Settings and recovery

The loader stores its data here.

```text
%LOCALAPPDATA%\Neodash Mod Loader\
```

| File or folder | Purpose |
| --- | --- |
| `settings.json` | App preferences, selected game path, and managed installation records. |
| `profiles.json` | Named profiles and the active profile. |
| `Backups/` | Mod snapshots used for update restoration and operation recovery. |
| `operations-*.log` | Installation, settings, and recovery diagnostics, rotated daily and at 10 MiB. |
| `crash.txt`, `crash_*.txt` | Unhandled exceptions, including inner exceptions and stack traces. |

Open these locations from **Settings → Diagnostics and recovery**. Mods themselves remain in the selected game's `Win64/Mods` and `Win64/DisabledMods` folders.

Logging uses Serilog with local-PC timestamps such as `[2026-10-15 04:27:01] [INF]`. Each log stream retains up to 14 files. Diagnostic buttons open the newest rolled file. The old `operations.log` remains available as a fallback. Settings → Neodash Mod Loader shows the build's embedded Git commit as a GitHub link, with a **Copy** button for bug reports. Source builds without Git metadata show that the commit is unavailable.

Older settings and profiles are supported, including legacy installed-version keys and unknown settings fields. Settings resaved by version 1.3 after using a newer version are decoded on load. The next normal save writes installation lists and version mappings in the current format. If an existing settings or profile file cannot be read or validated, the app preserves it and blocks writes that would overwrite it. Back up the file before repairing it, and check the operation log for the reported error.

Settings and profiles use versioned storage contracts, independent of the app version. Unsupported newer schemas are preserved and cannot be overwritten. See the [settings format](settings-format.md) and [profile format](profiles-format.md) migration rules before changing persisted fields.

UE4SS status detection accepts version numbers and prerelease/build labels without a hard-coded release list. It checks DLL metadata first, then the official startup banner in `UE4SS.log`, labelled **last run**. Both the legacy flat runtime location and the newer `ue4ss/UE4SS.dll` location are detected. Logs older than the selected DLL are ignored. An installation with no readable version is shown as installed.

### Troubleshooting

| Problem | What to check |
| --- | --- |
| Neodash is not found | Use **Settings → Detect through Steam** or **Choose game folder**. Confirm that the selected installation contains `Runway-Win64-Shipping.exe`. |
| A mod operation is blocked | Close Neodash and check the operation log for the specific path, ownership, or persistence error. |
| The mod library cannot refresh | Check your connection. The app can fall back to a previously saved, valid catalog when a refresh fails. |
| Repair or restore is unavailable | These actions require a loader-managed package and an available source or backup. Manually installed folders can still be enabled, disabled, or uninstalled. |
| UE4SS is incomplete or mods do not load | Check the UE4SS log and configuration from Settings, then use **Install, update or repair** if loader files are missing. |

## Reporting a problem

[Open an issue](https://github.com/Boosterfrank/Neodash-Mod-Loader/issues) with your loader version or commit, Windows version, steps to reproduce, mod names and the relevant error message. Remove personal paths and private information from logs before sharing them.
