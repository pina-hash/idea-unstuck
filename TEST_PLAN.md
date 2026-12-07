# IDEA Bridge test plan (was IDEA Unstuck)

Use disposable parts and standard English templates. Tests change only their own fixtures. The console prints one PASS or FAIL per executed case and a final count. A caught API exception fails its case. See TEST_RESULTS.md for actual runs.

| Trap or behavior | Expected diagnosis or evidence | Rescue and assertion | Coverage |
| --- | --- | --- | --- |
| Millimeter units | millimeters | Set units to inches gives IPS, inches, 3 decimals | Live SelfTest |
| Left sketch | left-sketch | Get back into my sketch opens it | Live SelfTest |
| Open contour | open-contour | Student drags open ends together; automatic geometry repair is not provided | Detection live; repair manual |
| Crossing sketch lines | sketch-error with native status | Validation leaves the selection unchanged | Live SelfTest |
| Two side-by-side outlines | multiple-outlines | Student deletes unintended outline | Detection live; edit manual |
| Over-defined sketch | over-defined | Undo clears the conflicting relation | Live SelfTest |
| Fillet radius too big | feature error, plain radius message when code identifies it | Undo clears failed feature | Live SelfTest; fixture result reported honestly |
| Rollback bar above end | rollback | Roll to end restores one body | Live SelfTest |
| Sketch but no body | no-body | Student selects Features > Extruded Boss/Base; test extrusion creates one body | Live SelfTest |
| Never saved | unsaved | Silent test save clears diagnosis; student uses Ctrl+S | Live SelfTest |
| Assembly open | wrong-document | Part-only rescue refuses to change it | Live SelfTest |
| Two solid bodies | multiple-bodies | Student edits last Extrude; choose Merge result if shapes touch | Detection live; correction manual |
| Part zoomed away | Geometry unchanged; no invented off-screen diagnosis | Find my part restores useful view scale | Live SelfTest; framing visual |
| Front Plane sketch | In sketch, correct support name | Start sketch and Exit sketch change mode as expected | Live SelfTest |
| Copy for AI | Correct year, snapshot, causes request, screenshot sentence | Clipboard receives prompt when button is pressed | Live SelfTest and installed-pane UI check |
| Same diagnosis for 2 minutes | stuck | Fix error and stuck card clears | Deterministic clock test |
| Four undos in 1 minute | stuck | After old undos expire, stuck clears | Deterministic clock test; native event manual |
| Unknown codes | Raw value and Ask a TA | No empty text | Deterministic test |
| Automatic reads | No changed geometry, features, or edit mode | Five reads agree | Live SelfTest |
| Checklists | No completion from button presses alone | Dimensions, feature state, bodies, saved state provide evidence | Deterministic negative test and manual full lessons |

## Local help regression checks

- `--unit`: both requested student queries rank the expected entry first; all 49 entries load, all 79 related links and all 12 diagnosis mappings resolve; exact, prefix, whole-phrase and four typo operations have the specified scores; OR matching, normalization, repeated words, empty queries and the five-result cap behave correctly.
- `--addin`: the installed pane reports all 49 embedded entries, connects, polls a fixture without exceptions, and exports its teaching log.
- In the installed pane, enter `it wont let me extrud` and `buttons dissapeared`. Open the first result, verify bold fix / numbered steps / Why / related links, follow a related link, and use Back to search. Open a diagnosis's More help link. Leave the article open across polling and a state change; query and article must remain intact. No modal or network request should occur.

## Required classroom acceptance checks

1. **Second Windows user:** Install once as an administrator. Sign out. Sign into a different student Windows account. Wait for logon initialization, open SOLIDWORKS, and verify both add-in checkboxes and the pane. Repeat with an account that had never used SOLIDWORKS. Record whether school policy blocked the logon program.
2. **Restart:** Open the pane, close SOLIDWORKS normally, and reopen it twice. Confirm the pane loads without duplicate tabs and without an error in the log.
3. **Thirty minutes of normal modeling:** Draw, dimension, extrude, cut, fillet, save, change parts, Undo with Ctrl+Z, close documents, and reopen them. Include all five guided paths. Confirm there is no noticeable lag and no exception or startup_error in that session's JSONL. Do not substitute an idle timer test for this check.
4. **Uninstall:** Close SOLIDWORKS. Run uninstall twice. Verify the install directory, COM CLSID, SOLIDWORKS add-in entry, machine logon entry, and each tested user's startup entry are gone. Existing parts and log files should remain. Reopen SOLIDWORKS and confirm the helper is absent.
5. **SOLIDWORKS 2025:** On a Windows 10 lab PC, install the same release binaries. Run every live SelfTest case. Confirm correct task-pane hosting, keyboard Undo detection, and startup for the second Windows user. Record the exact service pack and PASS/FAIL counts.
6. **Pane width and DPI:** At normal Task Pane width, confirm there is no horizontal scroll and labels wrap. Repeat at 100%, 125%, and 150% Windows display scaling. Buttons should remain at least 36 pixels high.
7. **Nested outlines and crossing lines:** Draw an inner circle inside a rectangle, two circles side by side, a construction line, crossing lines, and a disconnected line. Check that the explanation does not claim valid holes are an error. Use SOLIDWORKS Check Sketch for Feature Usage with a TA when the contour result is ambiguous.
8. **Teacher export:** Ctrl-click the pane title, then Teacher export. Open the Desktop ZIP and check that it contains today's JSONL for the signed-in user.
9. **Units and Undo:** Check that the unit button does not rescale an existing part. Try Undo and verify its behavior for the installed SOLIDWORKS service pack. View and edit-mode changes are not promised to be undoable.

Record unperformed checks as NOT RUN, never PASS. A failed fixture is a test failure until it exercises the intended trap and verifies its recovery.

## Overnight additions

- `--traps`: active Line command; first sketch on Top Plane; one-sided first boss; a body backed by a sketch with no sizes; radial circle label; five-minute empty part using an injected clock; rebuild status; SketchXpert availability; hidden FeatureManager; selection filter flags. See docs/trap-coverage.md for the 25-entry detection audit and limits.
- `--learning`: follow all eight First 10 minutes steps through a real 1.000-inch circle and saved 0.500-inch Mid Plane boss; match three native Line start/cancel events. `--unit` also checks exact time/undo boundaries, unmatched cancellation rejection, default expanded lesson, and all eight hints.
- `--edges`: 20 sketches, 300 sketch features, non-English names, read-only file, drawing, no document, cut/fillet fixtures. Provide a reachable network file separately; it is skipped when unavailable.
- `--chaos`: install the current DLL first, close existing documents, run 500 operations, retain chaos.json, assert host health, nonblank cards and nonoverlapping polls.
- `--soak`: model for 45 minutes, retain soak.json, report median/p95/max poll time and start/end memory. Poll p95 must be <=50 ms. Investigate sustained memory growth; the script's 256 MiB warmed-run threshold is a finite leak screen.
- Manually repeat SOLIDWORKS shutdown during active polling ten times, then add-in unload/reload ten times. Record process exit/start, duplicate panes/handlers, event counts and exceptions after each. These lifecycle tests are not automated or passed yet.
- Run `tools/test-summary.ps1 -WorkFolder .\release\test-results\summary-check`, then summarize actual exported logs. Verify the HTML's print layout fits one landscape page. The script checks data and privacy separately from layout.
- Read the student wording with a teacher and students. Confirm the sixth-grade target and exact menu names on the school installation; see docs/wording.md.

## IDEA Armory card (2026-12)

Automated: `dotnet run --project tools/ArmoryCheck -c Release` (Linux or Windows) and SelfTest `--unit` run the same 22 logic cases (folder from settings, inside or outside the folder, the button for every state, the exact pipe line Armory accepts, plain words with no dashes). SelfTest `--unit` also drives the real pane (card shown only for a team file, one button by state, hidden under an open answer, clicks send the verb). PaneHarness draws the card in five states at every width and scale. None of these touch a real Armory or SOLIDWORKS.

On a real lab PC, with SOLIDWORKS 2025, IDEA Armory installed and signed in, and this IDEA Bridge build installed. Use a practice project, never a team's live file. Record each step as PASS, FAIL or NOT RUN.

1. **Outside the folder:** open a part saved on the Desktop. The IDEA Armory card must not show.
2. **Read-only team part:** in Armory, make sure the practice part is not checked out. Open it from `C:\IDEA\Armory` in SOLIDWORKS. The card says "Read-only. Check out to change it." with **Check out** and the **Show in Armory** link.
3. **Check out:** press **Check out**. Within a few seconds Armory answers (its window or a notification). The SOLIDWORKS title bar must lose "[Read-Only]" without closing the part, and within 2 s the card says "Checked out to you here. You can change it." with **Check in**. Note how long it took.
4. **Unsaved:** change a dimension and rebuild. The card must drop the button and say "Save first (Ctrl+S). Then you can check it in." Press Ctrl+S. **Check in** comes back within 2 s. (A 2025 file opened in 2026 may count as unsaved until it is saved once; note it if seen.)
5. **Check in:** press **Check in**. The pane says Armory checks it in when you close it. Close the part. In Armory, the file must be checked in, with the new version, and on disk it must be read-only again.
6. **Show in Armory:** with any team file open, press **Show in Armory**. Armory's window must come to the front on that file.
7. **Already open read-only, then checked out elsewhere:** open a team part read-only, then check it out from File Explorer (right-click > IDEA Armory > Check out). The card should say "Checked out, but SOLIDWORKS still has it read-only." with **Make it editable**. Press it; SOLIDWORKS must become editable.
8. **Someone else has it:** have a second student check out the practice part on another PC. Open it here. The card says read-only; **Check out** must end with Armory saying who has it, and nothing changes in SOLIDWORKS.
9. **Assembly and drawing:** repeat steps 2 and 3 with an assembly and a drawing from the folder. The card shows for both; the "Right now" card still says the helper works on parts.
10. **Armory not running:** quit Armory from its tray icon. Within 5 s the card adds "IDEA Armory is not running. A button here starts it." Press **Show in Armory**: Armory must start and show the file.
11. **Armory not installed:** on a PC without Armory, open a file saved in `C:\IDEA\Armory`. The card says "IDEA Armory is not on this computer, so it can't check this file in or out." and offers nothing.
12. **Changed folder:** in Armory's settings, move the Armory folder (only on a test account). Within 5 s, files in the new folder get the card and files in the old one do not.
13. **No freeze:** during steps 3 to 10, SOLIDWORKS must never stop responding. Check today's log (`%LOCALAPPDATA%\IDEA\Unstuck\log-*.jsonl`) for `armory_sent` lines with `delivered: true` and no `exception` lines naming armory.
14. **Two Windows users:** sign in as a second student on the same PC. Their card must use their own Armory (their own settings and their own pipe), never the first student's.

## Rename to IDEA Bridge (0.4.0)

On one lab PC that has IDEA Unstuck 0.3.1 (or 0.2) installed. Record each step as PASS, FAIL or NOT RUN. CI runs steps 1 to 3 on windows-latest with no SOLIDWORKS; steps 4 and 5 need SOLIDWORKS.

1. Close SOLIDWORKS. Run **Install IDEA Bridge.cmd** from the 0.4.0 drive. The PASS line says "Upgraded 0.3.1 to 0.4.0".
2. Settings > Apps > Installed apps, search **IDEA**: exactly one entry, **IDEA Bridge** 0.4.0. No **IDEA Unstuck** entry.
3. Start menu: an **IDEA Bridge** folder with **Check IDEA Bridge**; no **IDEA Unstuck** folder.
4. Open SOLIDWORKS. **Tools > Add-Ins**: exactly one row, **IDEA Bridge**, with its boxes as they were for Unstuck (a student who had turned it off stays off). The Task Pane tab opens a pane titled **IDEA Bridge**.
5. The text size the student chose under Unstuck (A, A+ or A++) is still chosen, and the welcome card stays dismissed if it was. Both live in the unchanged `HKCU\Software\IDEA\Unstuck`.
