# Renaming IDEA Unstuck to IDEA Bridge (2026-12-07)

Mr. Pina's decision: IDEA Unstuck is renamed **IDEA Bridge**, because it now does three jobs: beginner SOLIDWORKS help, IDEA Armory check in and check out from inside SOLIDWORKS, and (planned) the IdeaCAD to SOLIDWORKS bridge. The GitHub repository keeps its name, pina-hash/idea-unstuck.

The requirement that shapes everything: a lab PC with Unstuck installed must end up with one IDEA Bridge, not Unstuck and Bridge side by side, and a student's own choices (Add-Ins startup box, text size, dismissed welcome) must survive.

## How others renamed a desktop product

1. **Windows Installer products (Microsoft's own guidance).** A product is identified by its UpgradeCode, not its name. Keeping the UpgradeCode while the display name changes lets the new package find and replace the old one as a major upgrade; a new UpgradeCode makes Windows treat it as an unrelated product installed beside the old one. Sources: [Using an UpgradeCode](https://learn.microsoft.com/en-ie/Windows/Win32/msi/using-an-upgradecode), [Preparing an Application for Future Major Upgrades](https://msdn.microsoft.com/en-gb/library/aa370837.aspx). Our equivalent of the UpgradeCode is the add-in's COM GUID plus the Apps & features key name.
2. **Microsoft Teams classic to new Teams.** New Teams was a new app with a new identity, so the two ran side by side and Microsoft had to ship policies and a script to remove classic Teams from each machine. The cost of a new identity is a cleanup project. Sources: [Upgrade to the new Teams using policies](https://learn.microsoft.com/microsoftteams/new-teams-deploy-using-policies), [Classic Teams client uninstall](https://learn.microsoft.com/en-us/microsoftteams/teams-classic-client-uninstall).
3. **Atom to Pulsar.** Pulsar is a fork under a new name, installed as a separate program that keeps its settings in a new `~/.pulsar` folder, so people moved their setup over themselves. A rename that changes the settings home loses every user's choices unless something copies them. Source: [Pulsar: controlling where customization is stored](https://docs.pulsar-edit.dev/customizing-pulsar/controlling-where-customization-is-stored/).
4. **Figma plugins.** A plugin is identified by the `id` in its manifest ("the plugin ID to publish updates to"); `name` is only what appears in the menu. Renaming is a new `name` with the same `id`, and every installed copy updates in place. Source: [Figma plugin manifest](https://developers.figma.com/docs/plugins/manifest).
5. **SkyDrive to OneDrive (2014).** The service and its Windows client were rebranded in an update to the same app; users kept their files and sign-in and simply saw the new name. Source: [Microsoft announces SkyDrive will soon be renamed OneDrive](https://blogs.microsoft.com/blog/2014/01/27/microsoft-announces-skydrive-will-soon-be-renamed-onedrive/).

## What IDEA Bridge does (the Figma and Windows Installer way)

Keep the identity, change the name people see.

| Kept from Unstuck (identity, never shown to a student) | Renamed (what people see) |
| --- | --- |
| Add-in COM GUID `{962CE2F1-...}`, pane CLSID, ProgIds `IdeaUnstuck.AddIn` and `IdeaUnstuck.Pane` | Task Pane tab title, pane title and its accessible name, welcome card |
| Assembly and namespace names `IdeaUnstuck.*` | SOLIDWORKS Add-Ins **Title** and **Description** (same registry key, rewritten on install) |
| `C:\Program Files\IDEA\Unstuck` | Apps & features **DisplayName** IDEA Bridge (same `...\Uninstall\IDEA Unstuck` key) |
| `HKCU\Software\IDEA\Unstuck` (text size, welcome) | Start menu folder and shortcut (the old **IDEA Unstuck** folder is removed on install) |
| `%LOCALAPPDATA%\IDEA\Unstuck` logs | Flash-drive files `Install/Check/Uninstall IDEA Bridge.cmd`, release asset `IDEA-Bridge-USB-v<version>.zip`, teacher export `IDEA-Bridge-*.zip`, undo label, installer messages |
| Sign-in Run entry `IDEA Unstuck User Startup` | Release title, README, release notes |

Why each kept item is kept: a new GUID would make SOLIDWORKS list a second add-in and leave every student's Add-Ins startup choice behind (the Teams problem); a new install folder or settings key would strand files and choices (the Atom to Pulsar problem); the Run entry and the Uninstall key name are read by the old uninstaller and by the installer's own cleanup, and neither is shown by name in Windows' everyday screens.

`.github/workflows/build.yml` proves it on every push: it installs the real IDEA Unstuck 0.3.1 release, installs 0.4.0 over it, and requires exactly one Apps & features entry and one SOLIDWORKS add-in entry, both titled IDEA Bridge, and no IDEA Unstuck Start menu folder. It does the same over the v0.2 pilot.

The website keeps working for both names: ideabosco.com/armory/bridge offers the newest release whether its ZIP is `IDEA-Bridge-USB-<tag>.zip` or the older `IDEA-Unstuck-USB-<tag>.zip`, and /armory/unstuck answers a permanent redirect to it (idea-app ledger 1004).
