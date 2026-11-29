# EP Launcher

The **Engaged Productions** mod launcher for Valheim.

## For players
1. Download **EPLauncher.exe** from the [latest release](../../releases/latest).
2. Run it and click **INSTALL LAUNCHER** (adds Desktop and Start Menu shortcuts; it updates itself from then on).
3. Tick the EP mods you want and click **APPLY CHANGES**. The launcher installs BepInEx, Jotunn and your mods into the right Valheim folders automatically.
4. Click **PLAY**.

Untick a mod and click Apply to remove it. **Mods: ON/OFF** switches to plain Valheim without uninstalling anything.
To uninstall the launcher: Windows Settings > Apps > Installed apps > EP Launcher.

## For Engaged Productions: adding a mod
Add an entry to [`catalog.json`](catalog.json). Every launcher picks it up on its next start, no rebuild needed.

```json
{
  "id": "mynewmod",
  "name": "My New Mod",
  "description": "One line shown on the mod card.",
  "source": "github",
  "kind": "plugin",
  "repo": "Drewsaffur14/MyNewMod",
  "pluginFolder": "EngagedProductions-MyNewMod",
  "dependencies": ["bepinex", "jotunn"]
}
```
`source` is `github` (latest release's .dll/.zip) or `thunderstore` (`namespace` + `package`).
`library: true` hides the toggle and installs it only when another mod depends on it.

## Releasing a new launcher
Publish a release (tag like `v1.0.1`). GitHub Actions builds `EPLauncher.exe` and attaches it; installed launchers offer the update.
