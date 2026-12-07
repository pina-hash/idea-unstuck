IDEA Bridge 0.4.0 - flash drive installer
=========================================

IDEA Bridge (called IDEA Unstuck until this version) adds a panel to
SOLIDWORKS 2025 and 2026: help for students new to SOLIDWORKS, and IDEA
Armory check in and check out for team files. It works offline. It needs
no account and no internet.


A. PUT IT ON THE FLASH DRIVE (once)
-----------------------------------
1. Copy IDEA-Bridge-USB-v0.4.0.zip onto the flash drive.
2. Right-click the ZIP on the flash drive. Click "Extract All...".
3. Click "Extract". A folder named IDEA-Bridge-USB-v0.4.0 appears.
   Open it. You should see:
      Install IDEA Bridge.cmd
      Uninstall IDEA Bridge.cmd
      Check IDEA Bridge.cmd
      README.txt
      files   (folder)
      logs    (folder)
   Do not run anything from inside the ZIP itself.


B. INSTALL ON ONE COMPUTER (about 30 seconds)
---------------------------------------------
1. Close SOLIDWORKS on that computer.
2. Plug in the flash drive. Open the IDEA-Bridge-USB-v0.4.0 folder.
3. Double-click "Install IDEA Bridge.cmd".
4. Windows asks "Do you want to allow this app to make changes?".
   Click Yes. (If it asks for a password, use an administrator account.)
5. Wait for a large green line that starts with PASS.
   Press any key to close the window.
   - A red line that starts with FAIL tells you why. Fix that one thing
     (for example, close SOLIDWORKS) and double-click Install again.
6. Nothing restarts. Every Windows user on this computer, including a
   student who has never signed in before, gets the help panel the next
   time they open SOLIDWORKS. No box to tick.

Running Install again is safe. It also upgrades IDEA Unstuck (0.2 and
later) in place: the old add-in is replaced, not kept beside the new one.


C. SEE IT IN SOLIDWORKS
-----------------------
1. Open SOLIDWORKS.
2. On the far right edge are small tab icons. Click the green magnifier
   with a small wrench. That is IDEA Bridge.
   (No tabs on the right? Click View > User Interface > Task Pane.)


D. COUNT THE COMPUTERS YOU HAVE DONE
------------------------------------
Open the "logs" folder on the flash drive. Each computer gets its own file,
named after the computer, with one line for every run and PASS or FAIL.


E. CHECK OR REMOVE
------------------
- "Check IDEA Bridge.cmd" shows the installed version and which
  SOLIDWORKS versions it covers. It changes nothing. No password needed.
- "Uninstall IDEA Bridge.cmd" removes it. Students' parts are kept.
  It can also be removed from Settings > Apps > IDEA Bridge.
