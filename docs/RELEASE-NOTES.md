# IDEA Bridge release notes

## 0.4.0 (not yet published): IDEA Unstuck is now IDEA Bridge

- **New name.** The add-in, its SOLIDWORKS Task Pane tab, the Add-Ins list, Settings > Apps, the Start menu and the flash-drive files now say **IDEA Bridge**. It does three jobs: beginner SOLIDWORKS help, IDEA Armory check in and out from inside SOLIDWORKS, and next, the IdeaCAD to SOLIDWORKS bridge (planned, not in this release).
- **Upgrades Unstuck in place.** Run **Install IDEA Bridge.cmd** on a PC with IDEA Unstuck (0.2 or later). It replaces it: one entry in Add-Ins and one in Settings > Apps. Each student's text size, dismissed welcome and Add-Ins startup choice are kept. Why it is safe: [research/rename-to-bridge-2026-12.md](research/rename-to-bridge-2026-12.md).
- **IDEA Armory card** (first release with it). When the open part, assembly or drawing is in the IDEA Armory folder, the pane shows whether it is checked out to you and one button: Check out, Make it editable, Check in, or "Save first". See the README's [IDEA Armory card](../README.md#idea-armory-card).
- Release asset: `IDEA-Bridge-USB-v0.4.0.zip`. Teacher exports are now named `IDEA-Bridge-<date>-<id>.zip`.
- Unchanged on purpose: install folder `C:\Program Files\IDEA\Unstuck`, settings and logs under `IDEA\Unstuck`, the add-in's GUID. The repository is still pina-hash/idea-unstuck.
- Not checked yet: loading inside SOLIDWORKS 2025 or 2026, a real Armory round trip, a second Windows login. See [CHECK-v0.3.md](CHECK-v0.3.md) and [../TEST_PLAN.md](../TEST_PLAN.md).

## 0.3.1 (2026-09-29), as IDEA Unstuck

"Your part right now" is back on the Help tab, and the search follows the SolidWorks Day post's updated scoring. Asset `IDEA-Unstuck-USB-v0.3.1.zip`.

## 0.3.0 (2026-09-29), as IDEA Unstuck

Flash-drive installer for every Windows user, Help and Practice tabs, the post's search. Asset `IDEA-Unstuck-USB-v0.3.0.zip`.
