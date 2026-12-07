# The IDEA Armory card: research and decisions (2026-12-07)

Mr. Pina asked (2026-10) for check in and check out from inside SOLIDWORKS for IDEA Armory. Armory
decided against its own add-in, because a per-user install cannot register one
(pina-hash/idea-armory, `docs/agent/SOLIDWORKS.md` section 1). IDEA Unstuck is already installed
machine-wide on the lab PCs and loaded in SOLIDWORKS, so the card lives in Unstuck's Task Pane and
asks the running Armory to do the work. Nothing new is installed.

Research was done with web search and page fetches in this session. Several help.solidworks.com
and help.autodesk.com pages render only with JavaScript and returned an empty shell to the fetch;
where that happened the row says so and relies only on what another page confirmed.

## What acclaimed tools do inside the CAD window

| Tool | How check in and out shows inside CAD | What we took | Score found | Sources |
| --- | --- | --- | --- | --- |
| SOLIDWORKS PDM | A PDM tab in the Task Pane with a file list. Default columns include Workflow State, Checked Out By and Version; columns can be added from PDM Options. Check out and Check in are also on a PDM toolbar and menu. | State in words where the student already looks (the Task Pane), and who has it. | G2 4.2 of 5, 80 reviews, ease of use 8.0 | [PDM Add-in Task Pane help](https://help.solidworks.com/2018/english/EnterprisePDM/FileExplorer/r_EPDM_Add_in_Task_Pane.htm) (page title only, body did not render), [Javelin on task pane columns](https://www.javelin-tech.com/blog/?p=17150), [G2](https://www.g2.com/products/solidworks-pdm/reviews) |
| Autodesk Vault (Inventor add-in) | A Vault browser with many status icons: lock (available, up to date), white tick (checked out to you), green check (checked out to you, changed), red marks (out of date), plus font styles in Vault Professional. Check in asks to save first: "Before checking files into the vault, save your changes." A file with no changes checked in is an Undo Check Out. | "Save first" before Check in. Fewer states than Vault's 15 or more icons. | G2 4.1 of 5, 54 reviews, ease of use 7.1 | [Vault status icon reference](https://www.autodesk.com/learn/ondemand/tutorial/autodesk-vault-status-icon-reference), [Check files in with the Inventor add-in](https://help.autodesk.com/cloudhelp/2025/ENU/Vault-Essentials/files/GUID-923C2002-1E44-4673-B479-40CEDCB48630.htm), [G2 compare](https://g2.com/compare/autodesk-vault-vs-solidworks-pdm) |
| Onshape | No check out at all. Every change is kept in history; a Version is a named, read-only snapshot, and branches let people work in parallel. | Not possible with files on disk, but the lesson holds: the less a student must remember, the better. One button, chosen for them. | none on G2 for PDM | [Onshape versions primer](https://cad.onshape.com/help/Content/Primer/versions.htm) |
| GrabCAD Workbench | A SOLIDWORKS add-in to upload, download and resolve conflicts; "Lock files for exclusive edit while letting the rest of the team know", and "Project owners can always override the lock". Shut down June 1, 2023. | A lock a mentor can override is right (Armory has Force check in for mentors; the card never offers it). | G2 4.4 of 5, 27 reviews, ease of use 8.5 (highest of the four) | [GrabCAD blog](https://blog.grabcad.com/?p=17298), [Onshape on the shutdown](https://www.onshape.com/en/blog/grabcad-workbench-alternative-professionals-students), [G2 compare](https://g2.com/compare/grabcad-workbench-vs-solidworks-pdm) |
| Solid Edge with Teamcenter Rapid Start | A preconfigured Teamcenter ("deploy ... in 2-3 weeks") with Active Workspace embedded in Solid Edge. The fetched pages did not describe the check in and out commands themselves. | Nothing specific; noted for completeness. | not found | [Siemens blog](https://blogs.sw.siemens.com/solidedge/solid-edge-data-management-takes-a-rapid-start/), [Teamcenter integration](https://solidedge.siemens.com/solutions/products/data-management/teamcenter-integration-for-solid-edge/) |

## What beginners trip on

| Trap | Source | What the card does |
| --- | --- | --- |
| A file is checked out but SOLIDWORKS still shows it read-only, because it was opened before the check out, or opened through a drawing or a reference. | [GoEngineer](https://www.goengineer.com/blog/solidworks-pdm-file-checked-out-still-read-only), [SOLIDWORKS tech blog](https://blogs.solidworks.com/tech/2021/07/six-solidworks-solutions-pdm-part-ii.html) | A separate state: "Checked out, but SOLIDWORKS still has it read-only." with **Make it editable**, which uses Armory's Check out and reopen. |
| Checking in without saving, so the work is not in the shared version. | [Autodesk Vault help](https://help.autodesk.com/cloudhelp/2025/ENU/Vault-Essentials/files/GUID-923C2002-1E44-4673-B479-40CEDCB48630.htm) | No Check in button while there are unsaved changes; the card says "Save first (Ctrl+S). Then you can check it in." |
| Keeping files checked out that nobody is working on, which blocks the team. | [Olin College PDM instructions](https://helpdesk.olin.edu/TDClient/314/Portal/KB/PrintArticle?ID=17801): "Never retain ownership of files you aren't working on." | Once saved, the main button is Check in, with "Done changing it? Check it in so your team gets your work." |
| Checking in from disk, away from the open model, picks the wrong file or project. | Same Olin page: "it is easier to upload incorrectly when the model is not open on screen." | The card acts only on the document that is open and active. It never asks for a path. |
| Not knowing why a file is read-only. | All of the above | The read-only headline says why in one line: "Read-only. Check out to change it." |

## Decisions

1. **The card lives in IDEA Unstuck's pane, below "Your part right now".** Unstuck is installed for
   every user by the lab's administrator install, so this needs no new install or registration.
   It works for parts, assemblies and drawings, since team files are all three.
2. **It shows only for a file inside the Armory folder.** The folder comes from Armory's own
   `%LOCALAPPDATA%\IDEA Armory\settings.json` (`vaultRoot`), read the way Armory reads it, and
   falls back to `C:\IDEA\Armory`.
3. **State comes from the file's read-only bit**, because Armory keeps every file read-only
   unless this computer has it checked out (Armory `docs/agent/ENGINE.md`, "The read-only rule").
   So writable means "checked out to you here", with no network and no question to Armory.
   SOLIDWORKS' own save flag and read-only state add "unsaved" and "still read-only in SOLIDWORKS".
4. **One main button, chosen by the state:** Check out (read-only), Make it editable (writable on
   disk, read-only in SOLIDWORKS), Check in (writable and saved), none (unsaved: "Save first").
   Undo check out and Force check in are left to Armory's window, where they ask first.
5. **Check out sends `checkoutopen`, never `checkout`.** For a file SOLIDWORKS has open, Armory's
   Check out and open makes it editable in place, or reopens it, keeping unsaved changes
   (Armory `docs/agent/SOLIDWORKS.md` section 7, C5). A plain check out would leave SOLIDWORKS
   read-only, the first trap above.
6. **Check in says when it finishes.** Armory keeps a file that is open in SOLIDWORKS checked out
   and checks it in as soon as it is closed (Armory `docs/agent/BRIDGE.md`, checkIn). The card
   says so: "Armory finishes the check in when you close the file."
7. **The line goes through `ArmoryShell.exe`, the same program File Explorer's right-click items
   run.** Its path is read from the command Armory itself registers for those items, then the two
   install folders (`%LOCALAPPDATA%\IDEAArmory\current`, `%LOCALAPPDATA%\Programs\IDEA Armory`).
   ArmoryShell starts Armory when it is not running and checks that the pipe's server is Armory.
   If it refuses (for example, the running Armory is another copy), the card writes the same line
   to the pipe itself, after the same server check.
8. **Armory answers the student itself**, in its window or a Windows notification. The card only
   says the request was sent, and its state updates on the next 1.5 second check.
9. **No new rules broken:** the card never changes the document, never calls SOLIDWORKS to act,
   and never blocks SOLIDWORKS' UI thread (the registry and pipe check and every send run on a
   thread-pool thread that never touches SOLIDWORKS). No network, no AI.
