# Core baseline and regression checks

Reviewed the implementation at `4a33af7` against the twelve contracts and eight lessons in AGENTS.md.
This change adds tests and diagnostics. The application sources have whitespace changes only.
The tables distinguish existing coverage from code findings and proposed tests. A reproduction recipe
is not a claim that the scenario was observed on hardware.

## Local evidence

Windows 10 22H2 build 19045, x64, .NET SDK 10.0.405, one 1920 × 1080 display at 100%.
The SDK used here is under `artifacts/dotnet`. The machine-wide dotnet host had no SDK.

| Run | Observed result |
| --- | --- |
| Release build before edits | 0 warnings, 0 errors. Warnings are errors. |
| Original unit suite | 149 passed, 0 failed, 0 skipped. |
| Original private desktop fixture | 5/5 successful runs, 59 checks per run. No intermittent failures observed. |
| Original formatting | 160 whitespace diagnostics. Added a compact initializer style and normalized remaining whitespace. |
| [First hosted run](https://github.com/masthierryi/hyprwin/actions/runs/52198379554) | Core, installer and 10/10 windows-latest jobs passed. All 5 still and 5 animated windows-2022 jobs failed only the check for reclaimed bar space after killing the manager. The failure upload also rejected logs on C: with the checkout on D:. Stage copies on the checkout drive and verify a single-root artifact with logs and screenshots. |
| [Second hosted run](https://github.com/masthierryi/hyprwin/actions/runs/52198851261) | The same 10 Server 2022 jobs failed the bar check at 65 seconds. Failure uploads succeeded. A downloaded archive included build, smoke, current and previous manager logs and two PNGs. One animated job also failed the reload check below. |
| **Medium, flaky test** [fixing it hides the banner](https://github.com/masthierryi/hyprwin/actions/runs/52198851261/job/161415706463) | 1/5 Server 2022 animation runs in the second batch. Float D with a rule, break the config, then fix it and retile D. The screenshot showed no banner and a B–D–A row with correct 10 px gaps. The helper excluded D and compared B with A across it. Supply all four tiles after retiling, only three while D floats, and require the same banner, tiling and gap checks. |
| New fixture during development | Still mode passed. Animated `IPC swaps real frames` and soak `swap 1 lands` failed once each. Both sampled startup motion before the two windows reached their initial targets. Waiting for actual frames to equal both IPC targets resolved the failures. |
| Local safety net | 151 unit cases including two 10,000-step sequences. Five runs each of the desktop and both IPC modes passed. The final 60.0 s soak recorded 193 swaps and 3,022 changed-position intervals. Median 13.34 ms, p95 13.67 ms, p99 14.04 ms, maximum 27.18 ms. |

Run `pwsh -File tools/local-test.ps1 -Repeats 5 -SoakSeconds 60` from the checkout.
`artifacts/local-test/report.md` links the current run's logs. Each run keeps its own directory and summary.
The two fixed seeds are 17763 (Dwindle) and 19045 (master). Failures identify the step, workspace,
operation and handle. Rerun with `dotnet test tests/HyprWin.Tests -c Release --filter FullyQualifiedName~WorkspacePropertyTests`.
The model checks independent handle ownership, layout leaves, arranged boxes, gapped frames, attached
outputs and remembered focus, including hidden workspaces. Only simultaneously visible workspaces
share a collision check. Core has no foreground API. The driver supplies open, close and focus events.

The [desktop fixture](../tests/HyprWin.DesktopTests/Program.cs) runs on a verified invisible desktop.
The [IPC tests](../tests/HyprWin.DesktopTests/ApplicationTests.cs) run the application entry point in a
separate process built with a test logger so recovery cannot read or replace the user's journal.
Every connection checks the server PID before writing. The outer job kills the fixture and its descendants
on timeout or parent exit. Timings come from changed `WM_WINDOWPOSCHANGED` rectangles on one window
within a swap. They exclude idle time and cannot establish compositor frame rate, tearing or cropping.

The [interactive suite](../tests/HyprWin.Smoke/Program.cs) sends global input and exercises the shell.
It and the installer/update/uninstall test are reserved for hosted CI. Neither ran on this PC.
The smoke focus helper already retries activation (PR #1). Record failed attempts independently,
even if a later run passes. No lock, power transition, Explorer restart, elevated app, game,
physical hotplug or mixed-DPI capture was attempted here.

## Contract audit

**High** means possible loss of control, window access or correct placement. **Medium** means a
visible interaction defect or unverified integration. **Low** means a cosmetic discrepancy.
**Covered** identifies a matching code path with a regression check. **Check** marks an unverified
case without an established defect. Run manual scenarios only in a disposable session with a timed
watchdog and test-owned windows. Use the emergency pause or quit chords from the README.

Window manager method names below refer to [events and tiling](../src/HyprWin/WindowManagement/WindowManager.cs),
[commands](../src/HyprWin/WindowManagement/WindowManager.Commands.cs), [pointer handling](../src/HyprWin/WindowManagement/WindowManager.Pointer.cs)
and [animation](../src/HyprWin/WindowManagement/WindowManager.Animation.cs).

| Contract | Evidence and severity | Reproduction | Test that establishes success |
| --- | --- | --- | --- |
| 1. Focused split | **Covered** for a focused tile. `Tile` passes `LastFocused` to [Dwindle](../src/HyprWin.Core/Layouts/DwindleLayout.cs). `Place` uses width ≥ height in Auto. A floating or suspended anchor falls back to the last available leaf. | Open A then B. Refocus the older leaf and open C. Repeat with a tall leaf. | `LayoutTests.Splits_alternate_and_shrink_towards_the_newest_window` covers orientation. Manual check that only the refocused leaf splits, horizontally across a wide tile and vertically down a tall one. |
| 2. Close and focus | **High**. `Remove` promotes the sibling. `Forget` updates history but never activates the previous window. It considers shown members even when they cannot receive focus. | Focus A, B, C in that order. Put a float above the tiles, close C, then repeat with B minimized. | Assert sibling fills the parent and `GetForegroundWindow()` becomes B, or A if B is unavailable. Closing a background client must leave focus alone. |
| 3. Bounds and gaps | **High** at extreme depths. `Place` rounds a child extent to zero. [ApplyGaps](../src/HyprWin.Core/Geometry.cs) then forces a one-pixel frame. Ordinary feasible trees are covered by `WorkspacePropertyTests`. | Use a 1920 px width, force Right splits and repeatedly open next to the newest leaf until a one-pixel parent splits again. Compare the final two frames. | A deep-tree test must keep all tiled boxes positive and disjoint, respect inner and outer gaps where feasible, and reflow or float an unplaceable leaf. Also check negative origins and 150% scaling. |
| 4. Minimum size | **High**. `OnLocationChange` retries three times. A successful asynchronous request need not mean the client accepted the size. There is no split negotiation. | Give a fixture a minimum width of 700 px in a 1000 px work area. Add a normal sibling, shrink the split and wait past all corrections. | A native minimum-size fixture must get ≥700 px with a nonoverlapping sibling, or float and release its slot. Count requests to exclude a correction loop. |
| 5. README keys | **Medium**. [DefaultKeybinds](../src/HyprWin.Core/Config.cs) advertises Super+L as right. [OnKey](../src/HyprWin/Input/InputHook.cs) explicitly passes it through. `LuaConfig.IsReserved` protects the emergency keys. | Compare `msg binds` with every README row, including both directions of cycling, 0 for 10, Shift/Alt variants, reload and the optional profile. Test lock separately on a disposable machine. | A table-driven binding test should compare actual key, modifiers, command and argument to the README. Check Win+Right moves focus, Win+L only locks, and shortcuts work after unlock. Test pause and quit with default binds disabled. |
| 6. Modifier drag | **Medium check**. `HandleMouse` pairs a consumed down/up and sends a dummy key. `TrackGesture`, `Drop` and [PointerDrag](../src/HyprWin.Core/Pointer.cs) implement movement and corner selection. Smoke checks geometry but does not count leaked clicks. | Drag a float from each quadrant, center-drop and edge-drop a tile, release Win first, then repeat with a reload or target loss mid-drag. | Extend `PointerTests` and the interactive drag checks with client button counters and foreground tracing. Require the expected frame, swap or split, zero app clicks, no Start activation and a normal next click. |
| 7. Restore exact slot | **High**. `ToggleFloating` calls `Untile` then re-adds at an anchor. The old path, order and split ratio are lost. Fullscreen normally retains the leaf. | Resize a three-leaf tree. Float the first leaf, focus another, then retile. Repeat with a resized master stack and with fullscreen on a tile and a float. | Compare every handle's frame and captured layout before and after, including a rapid double toggle. Existing desktop tests check that retiling occurs, not exact placement. |
| 8. Workspaces and scratchpad | **High**. `MoveToWorkspace` reassigns ownership and `ShowAndHide` journals before hiding. `FocusWorkspace` can choose a sticky client and `Focus` only warns on refusal. `Settle` can follow a late foreground activation. | Alternate 1/2 rapidly while moving a focused client silently, toggle the scratchpad, then let a departing client show itself without activation. Repeat with a disabled owner and modal child. | Extend smoke's rapid-switch and IPC transfer tests. After settling compare exact HWND sets in IPC and Win32, one owner per handle, foreground on the intended output, no stale opacity and no workspace switch for an unactivated show. |
| 9. Unplug and return | **High**. [Workspaces.Remove and FillNew](../src/HyprWin.Core/Workspaces.cs) remember nonempty workspaces. Return only considers hidden homes, so a displaced workspace selected on the surviving screen can stay there. See L2–L3. | Put a window on B, unplug B, select that workspace on A and reconnect B while it is still visible. | Extend `Unplugging_moves_workspaces_and_plugging_in_brings_them_back` without switching away first. Verify the original device, active and hidden assignments, reachability, and no duplicate visible workspace. |
| 10. Session and shell | **High**. [Program.OnMessage](../src/HyprWin/Program.cs) handles display changes and `TaskbarCreated`, with no session lock or suspend/resume reconciliation. | Lock/unlock, sleep/wake with a dock, restart Explorer, then use both input hooks and toggle fullscreen. | Run L1, L2 and L5 in sequence. The same manager PID must retain responsive gestures, correct outputs, taskbar and restored windows. |
| 11. Privilege, UAC, games | **High**. `Arrange` untile-on-refusal handles a failed move. `HideNow` only untiles a failed hide for grouped windows. `IsFullscreen` suppresses moves but can retain a slot. Passthrough is rule-driven. | On an authorized lab system use a higher-integrity client, interrupt a drag with a secure desktop, and enter/leave a native fullscreen game alongside two tiles. | Check no empty slot, repeated refusals, unhandled exceptions, captured game keys or stuck buttons. Verify ordinary gestures and emergency keys after return. Test explicit passthrough and the default separately. |
| 12. Pause, quit and death | **High**. `Release` clears hidden state after requesting show and `Restore` clears the original before checking success. [Session.Recover](../src/HyprWin/WindowManagement/Session.cs) treats accepted asynchronous placement as success. | Hide a client, stall its message pump, pause or quit, then unstall it. Repeat with forced termination during fade and during float return. | Extend the private recovery tests to verify durable pending records on refusal, eventual visibility, opacity, original placement and a successful subsequent manual move. Include L8. |

## Lessons from other window managers

**Medium, observed on Server 2022 build 20348**. For contract 12, enable a 30 px bar,
force-terminate the fixture manager and sample the work-area top. All ten runs restored
the hidden clients but missed the original 8 s deadline for reclaiming the strip. The
second run confirmed that waiting 65 s was insufficient. A [diagnostic run](https://github.com/masthierryi/hyprwin/actions/runs/52199494445)
failed the added live-bar control in 10/10 Server 2022 jobs. An unregistered appbar query
returned 0 even while the bar was present, so it was discarded. The stale work area remains
an open issue. Only on build 20348, retaining exactly the previous reserved area immediately
after a kill is a CI warning. All builds require the actual bar to disappear, each recovered
window to move into the former strip and back, one correctly sized bar at the original edge
on restart and the exact original work area on quit. Other builds also require the original
work area before restart. To close the issue, require the
original work-area top before relaunch on 20348 as well. Check the same sequence on Windows 10
before attributing the discrepancy to client Windows.

| Lesson | Evidence and severity | Reproduction | Test that establishes success |
| --- | --- | --- | --- |
| L1. Silent hook removal | **High**. `InputHook` installs once at startup. It queries targets, samples modifiers and sends input within callbacks. No independent missed-input detector or automatic reinstall exists. | In a test harness drop either hook while the manager runs, including during a held chord. Resume input after lock. | Use an independent input signal and observe one reinstall, cleared held state, one dispatch per chord and no duplicate hooks. Time the callback with a stalled client. |
| L2. False display events | **High**. `OnDisplayChange` immediately reconciles every snapshot. `UpdateOutputs` ignores empty enumerations but accepts partial ones. | Feed A+B, A, empty, B, A+B around suspend/resume. Then hold a real A-only topology. | A deterministic fake clock/topology test should preserve homes during churn and migrate once after a stable removal. Confirm with a dock wake. |
| L3. Monitor identity | **High**. `UpdateOutputs` and `Session.Displays` key on `MONITORINFO.Device`, a display name. No physical identity or second verification precedes migration. | Reconnect two devices in the opposite order with display names exchanged. Repeat with a reused monitor handle. | Test a topology provider with persistent IDs, new names and transient duplicate names. Each workspace must follow the correct physical device after verification and restart. |
| L4. Missing events | **High**. `Sync` checks liveness, but `Settle` is one-shot. An invisible live window is suspended indefinitely. No periodic sweep exists. | Suppress destroy/hide delivery after settling. Destroy one fixture, hide one to tray and minimize one. Leave another hidden by HyprWin. | With no further input the dead slot must disappear and the tray client's space must be reusable. Preserve minimized, cloaked and manager-hidden state. Restore without duplicate leaves. |
| L5. Stale shell COM | **Medium**. `TaskbarCreated` reopens bar and tray. [Taskbar.List](../src/HyprWin/Win32/Taskbar.cs) caches one lazy COM instance, including failed initialization. | Toggle fullscreen once, restart Explorer, then repeat five times with and without a bar. | Simulate a disconnected taskbar interface. Require a new initialized instance and successful marking. Manually verify fullscreen covers the taskbar and leaving restores it. |
| L6. Stale focus events | **Covered**. `OnWinEvent` compares the event HWND to `GetForegroundWindow()` before calling `OnForeground`. | Deliver a delayed foreground event for A after B becomes foreground. | Verify B keeps history, active border, input policy and IPC focus. A must not emit another focus event or change workspace. |
| L7. Popups | **Medium**. [WindowClassifier](../src/HyprWin.Core/WindowClassifier.cs) protects shell/tool/no-activate surfaces and floats owned dialogs. A titled, unowned, resizable popup can still tile. | Open an owned dialog, a tool palette, and an unowned titled `WS_POPUP | WS_THICKFRAME` transient above a normal tile. | Add the transient to `WindowClassifierTests.Classifies`. No transient may take a slot by default. Check ordinary resizable main windows and explicit safe rules separately. |
| L8. Restart repair | **High**. Startup and the child watchdog call `Session.Recover`. HWND, PID and class are checked, but the journal can be cleared before queued work completes. The float-return placement may exist only on `Motion`. | In a disposable fixture stop both processes with a hidden and a translucent client, then restart or use `--restore`. Include an unavailable client and a mismatched identity. | Test recovery twice. Matching clients must become visible, movable and opaque, mismatches must remain untouched, and unresolved work must survive until verified. Also kill only the manager to exercise the real recovery child. |

## Motion and responsiveness

The requested ghost animator is absent. [FrameClock](../src/HyprWin/Rendering/FrameClock.cs) posts ticks
to the manager and `StepMotion` moves real windows. The following checks describe the outstanding
design requirements. They are not product changes or claims of measured hardware behavior.

| Gap and severity | Reproduction | Proof required |
| --- | --- | --- |
| **Medium**. No per-monitor live thumbnail host or `NonRudeHWND` setup. | Animate concurrent swaps on two displays while clicking through the moving image. | Trace one layered, transparent, no-activate, tool, topmost host per monitor, property set before first show, real client hidden during motion and moved once. Confirm shell and input behavior. |
| **Medium**. [Borders](../src/HyprWin/Rendering/BorderWindow.cs) run on the manager thread. `OnFrame` copies the window collection and drag preview paths allocate. | Profile a warmed swap, resize and interrupted drag with borders enabled. | Trace thread IDs for all hosts and borders, no shared manager lock, and zero allocated bytes in the steady frame loop. |
| **Medium check**. Scaling and drag coverage. `TrackGesture` and `MoveToTarget` directly resize clients. | Record four marked corners at 100/125/150/200% DPI. Drag-resize a client that repaints slowly and cross the display boundary. | Inspect the recording frame by frame for clipping, stretching outside the intended bounds, uncovered stale regions and final alignment. |
| **High**. Landing, fallback and cleanup require independent verification. `StepFade` can wait for a pending layer without a deadline. | Stall one of two animating clients, refuse hiding or registration, destroy another mid-flight, then pause and quit. | Other motions finish on time. Each stalled motion times out, the real client is restored or moved directly, no closing animation runs, zero registered thumbnails and no stranded overlays remain at idle. |
| **Medium**. `StartMotion` resets time and carries no velocity. [Defaults](../src/HyprWin.Core/Config.cs) use 250 ms for windows and 160 ms from 94% for open. | Reverse a move and resize at several sampled times. Capture an open and the first frame after reversal. | Check position and velocity continuity against a spring with mass 1, stiffness 238.12 and damping 24.21. Opening starts centered at 87%. |
| **Low**. Workspace default is 200 ms with easeOutQuint and a tenth-width slide. Border color takes 250 ms. | Sample default workspace transitions, optional slide and focus changes. | Assert 194 ms fade with cubic Bézier (0.5, 0.5), (0.75, 1), optional full-width clipped slide, and 539 ms border color with (0.23, 1), (0.32, 1). |
| **High**. [Layered](../src/HyprWin/Win32/Layered.cs) uses potentially blocking style changes. Workers normally isolate them, but recovery calls removal directly and `Stop` waits up to two seconds. | Stall a layered test client during recovery and stop. Probe the other client and IPC. | Verify no cross-process wait on the state thread, bounded teardown and a retryable journal for the stalled client. |
