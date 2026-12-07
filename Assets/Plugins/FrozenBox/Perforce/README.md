# Perforce editor tools

Editor-only additions on top of Unity's built-in Perforce integration
(Project Settings > Version Control, Window > Version Control > External Provider,
Assets > Version Control). Pending changes, revert, diff, lock and resolve stay in Unity's
own UI; this module adds what it lacks: a workspace-wide view of incoming changes,
a safe Get Latest for the whole workspace, a status button on the main toolbar and P4V shortcuts.

## Assembly

- `FrozenBox.Perforce.Editor` (`Editor/`, Editor platform only), namespace `FrozenBox.Perforce.Editor`.
  No references besides Unity; all types are internal. Uses the `p4` command line client and P4V
  from `Program Files/Perforce`, otherwise from `PATH`.
- The window style is `Editor/Resources/PerforceWindow.uss`, loaded with `Resources.Load`, so the
  module works from any folder. In a project whose Version Control mode is not Perforce the
  connection fails with a message naming the mode; the status button shows the problem.

## Entry points

| UI | Code |
|---|---|
| Window > FrozenBox > Perforce | `PerforceWindow` |
| Main toolbar button `P4 ✓` / `P4 ↓N` / `P4 !` / `P4 …` (opens the window) | `PerforceToolbar` |
| Tools > FrozenBox > Perforce > Open P4V, Get Latest..., Check for Incoming Changes | `PerforceActions` |
| Assets > P4V > Show in P4V, History, Timelapse View | `PerforceActions` |
| Dialog before checking out files opened in other workspaces | `PerforceCheckoutGuard` |

## Connection

- Server, user, workspace and host come from Project Settings > Version Control
  (`EditorUserSettings` `vcPerforce*`); the mode must be Perforce. `.p4config` is not used.
- The password is never read or passed. p4 and P4V use the user's ticket; on
  "not logged in" the window asks to log in through P4V or `p4 login`.
- `P4Client.TryGetConnection` reads settings and must run on the main thread.
  `P4Client.Run` (p4 `-ztag -Mj`, one JSON object per line) is thread-safe and is called
  through `Task.Run`; results come back to the main thread through `await`.
- P4V dialogs go through `p4v -p4vc <command>` (the same as `p4vc.bat`).

## Status (`PerforceStatus`)

- Incoming = `p4 changes -l -s submitted //<workspace>/...#>have` (newest 200),
  files behind = `p4 sync -n //<workspace>/...`. Polls every N minutes (EditorPrefs,
  0 = off), on demand, and once after Get Latest (`RequestCheck`, survives a domain reload).
- The last result is kept in `SessionState`, so domain reloads do not re-query the server.
- Disabled in Multiplayer Play Mode virtual players (`Library/VP/`) and batch mode.
- Warning on Play is non-blocking (Console + Game view notification) on purpose:
  Play Mode is also started by tools and agents through the CLI, and a modal dialog would stall them.

## Get Latest (`PerforceGetLatest`)

Syncs the whole workspace (Assets, Packages, ProjectSettings), unlike Unity's
Assets > Version Control > Get Latest, which syncs the selection.

1. Refuses in Play Mode, while compiling or importing, and in virtual players.
2. Preview: number of files, and files opened in any pending changelist of this workspace
   (including changelists of other tools or agents) that have newer revisions. p4 does not
   overwrite them; they are scheduled for resolve.
3. Confirmation dialog, then saves modified scenes (with the user's choice) and dirty assets.
4. Runs `p4 sync` with `AssetDatabase.DisallowAutoRefresh` and
   `EditorApplication.LockReloadAssemblies`, so there is one import and one domain reload
   after the sync. Entering Play Mode is cancelled while the sync runs.
5. Reports updated files, files that need resolve (`p4 resolve -n`) and errors such as
   "can't clobber writable file"; offers to open Pending Changes in P4V.

Traps:
- The import and recompile after Get Latest interrupt anything else running in this
  Editor (validations, CLI tools, agents). The confirmation dialog says so.
- A `unity recompile` or other domain reload requested during the sync waits until it ends.
- Never force-syncs and never reverts or resolves files; resolve is left to P4V or Unity.

## Checkout guard (`PerforceCheckoutGuard`)

- Hooks `Provider.preCheckoutCallback` (chains the previous callback). Runs `p4 fstat` for the
  files (5 s timeout) and lists `otherOpen` / `otherLock` holders.
- Asks only when the Editor window is active; otherwise (tools, agents, batch mode) logs a
  warning and allows the checkout, so automation never hangs on a dialog.
- Any p4 failure allows the checkout. Toggle: Settings menu in the window toolbar
  (also holds the auto-check interval and the Play warning).

## How to check

- Compile: `unity recompile --project-path <project>`.
- Window: open Window > FrozenBox > Perforce, press Check Now, select an asset that is
  opened in a pending changelist; the window shows its revision and changelist.
- Incoming list and Get Latest need a changelist submitted from another workspace; with an
  up-to-date workspace Get Latest only reports "up to date".
