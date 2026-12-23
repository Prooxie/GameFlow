# Changelog

Use one `## X.Y.Z` heading for each release, newest first.
The heading must match the Git tag exactly.
Older releases retain their `v` prefix.
The release workflow uses the matching section as its release notes.

## 1.4.0

GameFlow 1.4.0 puts controller settings, output and shared play on the dashboard. The new Activity view helps you see what changed when a device connects or stops responding.

### Dashboard and setup

- Open **Configure** or **Shared play** for a specific controller from its dashboard row. Turning off **Enabled** stops output and disconnects that controller’s remote session.
- Check device connections and the last 30 events in **Activity**. The history stays in memory and you can clear it at any time.
- Hide the navigation panel on small screens and switch between the mapping overview and editor in **Profiles**.
- Follow setup progress and choose where to go after creating a controller. Setup prevents duplicate creation and tells you when all slots are full.
- Device and mapping labels previously shown in English now have translations in six more languages.

### OBS and controller fixes

- **Copy OBS link** confirms the copy beside the button and shows a selectable URL. If port 8080 is busy, GameFlow tries local ports 8081–8088. Copy the new URL into your OBS Browser source if the port changes. To restore phone access, free port 8080 and restart GameFlow.
- Hover highlights and clicks follow the visible edges of themed buttons and moving triggers, even after resizing or scrolling.

### Downloads and compatibility

The Windows x64, Linux x64 and macOS Intel and Apple silicon archives include .NET 11. On Windows, the portable executable loads managed assemblies directly from the bundle and extracts only native libraries. You can still put an optional `appsettings.json` beside `GameFlow.exe` to override defaults.

Physical controllers, driver feedback, real phones, live OBS capture and shared play in a game across two computers still need hardware verification. Unsigned macOS builds cannot create native virtual gamepads.

[Full changes since 1.3.1](https://github.com/Prooxie/GameFlow/compare/1.3.1...1.4.0)

## 1.3.1

GameFlow 1.3.1 improves controller recovery, remote play and startup. It ships on .NET 10 with Avalonia 12.2.2 and SDL 3.4.20.

### Controllers and shared play

- Release a stalled guest’s controls after 300 ms. Rejoin to resume play. Queued input from a stale connection can no longer bring back an old button press.
- Retry failed connections without retyping the host address. Restart hosting on the same port with a fresh invitation.
- Show a standard layout for shared controllers without hardware IDs and recognize Xbox Wireless Controller before generic wireless names.
- Prevent duplicate device assignments from adding votes. Load valid slots even if another record is malformed, and save a recovery copy before overwriting a damaged file.

### Responsiveness and updates

- Move theme installation and host certificate generation off the UI thread. Reduce allocations during polling, voting and dashboard refresh.
- Add accessible connection labels and translate OBS status messages in all eight languages.
- Replace the deprecated SDL native package with platform-specific packages and refresh managed dependencies.

### Verification limits

Automated tests cover SDL virtual hot-plug, input, rumble callbacks, network stalls and independent seats. Physical controllers, driver interactions, sleep and resume, and a live game across two computers still need hardware verification. macOS native output requires Apple-approved signing. Unsigned builds cannot create native gamepads.

[Setup guide](https://github.com/Prooxie/GameFlow/blob/1.3.1/README.md#share-a-controller-or-play-remotely)

## 1.3.0

### Shared play and remote controllers

- Open Devices → Virtual controllers → Shared play to combine gamepads locally or invite a remote player. Host separate slots on different TCP ports for independent players.
- Keep the existing Anarchy behavior or choose Democracy. Resolve ties by voting again or picking a stable random winner per control.
- Connect GameFlow peers over TLS with a private session code. Stale input expires and disconnected players leave the vote. Only invite trusted players because host mappings apply.
- Fix a shutdown issue where mapping labels could retain a disposed translation service.
- Refresh the screenshots, setup guide, website and eight UI translations. Remove unused tab labels and an obsolete preview.

### Before you play

Both computers need GameFlow 1.3.0 and a reachable TCP connection. A private VPN works across networks. Share the game screen separately. This feature sends controller input to one host and does not tunnel LAN game traffic.

[Setup and troubleshooting](https://github.com/Prooxie/GameFlow/blob/1.3.0/README.md#share-a-controller-or-play-remotely)

Automated tests cover voting and loopback connections. Internet latency, physical controllers and in-game output across two machines were not verified. macOS virtual gamepad output remains experimental and requires Apple-approved signing.

## 1.2.0

GameFlow 1.2.0 ships Windows as one portable executable, adds optional HidHide installation, moves to the HIDMaestro 2.1.0 SDK, and makes rules edited on a virtual controller take effect.

### Portable Windows executable

- Publish Windows as a single `GameFlow.exe` with every managed and native library, the translations, the bundled themes and `appsettings.json` inside it.
- Extract the bundle once per version to the .NET bundle cache and run from there.
- Embed debug symbols in the assemblies and leave XML API documentation and native symbol files out of the package.
- Look for `HIDMaestro.Core.dll` next to `GameFlow.exe` and in its `HIDMaestro` subfolder before the extraction folder.
- Read an `appsettings.json` placed next to `GameFlow.exe` over the bundled copy.

### HidHide

- Add an Options switch that hides physical controllers from games with HidHide.
- Install HidHide 1.5.230 when the switch is on and HidHide is missing, from Options or from the startup requirements dialog.
- Run the downloaded installer only when its Authenticode signature is valid and signed by Nefarius.
- Add `GameFlow.exe` to HidHide's allowed applications after installation.
- Show the new option and buttons in all eight interface languages.

### HIDMaestro

- Build against the HIDMaestro 2.1.0 SDK. GameFlow still accepts any 2.x release from 2.0.1.

### Mapping

- Run the active profile on a virtual controller that has no profiles of its own, so rules added by clicking the virtual controller reach its output and its preview.

### Verification limits

- The HidHide installer opens its own window; it has no documented silent mode. A restart may be needed before it hides devices.
- HidHide installation and allow-listing were not run against a real HidHide install for this release.

## 1.1.0

GameFlow 1.1.0 adds native standard-gamepad output backends for Linux and macOS.
It also removes extra dashboard polling delay while retaining the independent OBS rendering path.

### Native controller output

- Add Linux virtual gamepads through the kernel uinput interface.
- Add an experimental macOS IOKit virtual HID backend.
- Emit two sticks, two triggers, a directional pad, and nineteen mapped buttons.
- Migrate saved output providers to the current platform backend.
- Show native output requirements in all eight interface languages.
- Exclude native virtual outputs from physical input discovery and assignment.
- Preserve physical devices that share custom vendor and product identifiers.
- Coalesce unchanged reports and release controls when a device closes or fails.
- Report missing permissions without stopping dashboard and OBS previews.
- Include a group-based Linux udev rule in release archives.

### Dashboard response

- Refresh current snapshots on display frames, subject to the user refresh limit.
- Deliver visual-state changes directly to controller art.
- Remove the second controller-art polling timer.
- Remove refresh-rate reductions caused by a single delayed UI tick.
- Refresh device inventory twice per second instead of on every visual tick.
- Cache automatic display-rate detection outside the frame path.
- Add a rendering regression that fails with the previous polling path.

### Packaging and deployment

- Prepare Windows x64, Linux x64, macOS Intel, and macOS Apple Silicon archives.
- Package both Mac targets as application bundles.
- Add optional Developer ID signing, provisioning checks, notarization, and Gatekeeper checks to CI.
- Check public native type sizes, macOS runtime exports, and Linux virtual-device state in hosted CI.
- Update the project page and setup documentation. Preserve screenshots, branding, and support links.

### Requirements and verification limits

Linux output requires write access to `/dev/uinput` and a suitable kernel module.
macOS output requires an Apple-approved virtual HID entitlement and a matching Developer ID signature.
Local Mac archives are unsigned. Without configured signing secrets, hosted Mac archives are also unsigned.
Those unsigned builds retain input, mapping, OBS, and dashboard previews, but cannot create native gamepads.
Native output uses a fixed generic layout. Virtual rumble, custom shapes, and Sony-specific reports remain Windows features.
Games must accept generic HID or evdev controllers, or use an appropriate Steam Input mapping.
Compatibility with macOS GameController-framework games is not guaranteed.
The new platform round-trip checks run after the maintainer pushes this version.
Positive macOS game testing and physical display-latency measurements remain open.

## 1.0.9

GameFlow 1.0.9 expands device mapping, phone controls, and controller feedback.
It also fixes wireless DualSense discovery and Sony USB battery reports.

### Controller fixes

- Keep a physical Bluetooth DualSense visible when a virtual DualSense uses the same vendor and product identifiers.
- Restore a physical controller when SDL supplies its Bluetooth path after initial discovery.
- Send complete USB input reports for DualSense, DualSense Edge, and supported DualShock 4 profiles.
- Convert battery percentages to the SDK capacity scale. A source with no battery reports full capacity.
- Preserve the SDK catalog and the Bluetooth report handshake.

### Mapping and device controls

- Add per-device keyboard and mouse maps, extra key capture, and independent mouse preview buffers.
- Improve phone model choices, saved phone seats, quick taps, link revocation, and disconnect cleanup.
- Add capability-based controller lighting and trigger feedback with an authenticated external lighting API.
- Preserve profile migrations, nullable axis inversion, and existing rule types during editing.
- Correct controller theme geometry and add schematic layouts for additional device families.
- Import 216 prompt vectors and 27 icon vectors with source hashes and cached UI images.
- Validate all 28 bundled theme manifests and every imported raster resource.
- Complete status, editor, calibration, and settings translations across all eight supported languages.
- Extend translation checks to fallback keys and C# status assignments.
- Remove the unused reflection bridge that prevented compilation.
- Remove temporary collection allocations from idle effects updates.
- Add application screenshots, maintained release documentation, and a Pages deployment workflow.
- Support numeric release tags and portable local packages for all four release targets.
- Add guarded SDK maintenance tools and isolated maintenance checks.
- Protect the SDK cache on Windows, Linux, and macOS.
- Include only public documentation, screenshots, and dependency notices in release archives.

### Install or upgrade

1. Download the archive for Windows x64, Linux x64, macOS ARM64, or macOS x64.
2. Check its SHA-256 file and extract the complete archive into a new folder.
3. Close the previous GameFlow process before starting the new executable.
4. Keep the existing user-data folder to retain profiles and settings.

The archives include .NET 10 and SDL3.
Windows virtual gamepad output requires Administrator access and a separate HIDMaestro SDK version 2.0.1 or later in the 2.x series.
The SDK is not included. See [the setup guide](README.md#requirements).
Linux and macOS provide Preview gamepad output. The macOS archives are unsigned and are not notarized.

### Validation and limits

The .NET suite contains 1,575 passing checks. Browser coverage includes 12 phone, overlay, and project-page checks.
CI checks Windows, Linux, macOS, Chromium, and Firefox.
A live Bluetooth DualSense supplied fresh input snapshots, motion capability, and a 25% battery reading during local verification.
Physical game output, feedback, Steam's battery display, real phone browsers, OBS, and macOS hardware still need device checks.
The [README](README.md) describes platform permissions and other limitations.

## v1.0.8

GameFlow 1.0.8 updates the Windows HIDMaestro integration, improves profile
and settings reliability, and hardens scripting, network sharing and update
downloads. It also fixes navigation, localization and update-dialog behavior.
See the downloads and requirements below before upgrading from 1.0.6.

### Stability and security

- Settings, profiles, slots and device stores are written through temporary
  files and atomically replaced, reducing damage from interrupted saves.
  Damaged profile JSON is preserved as `.json.damaged` and startup uses a
  default profile. Settings changes use one writer, and an edit cannot be
  saved into a profile selected after the edit began.
- Concurrent device-tuning saves cannot let an older snapshot overwrite a
  newer one. Recovering a missing active profile preserves an existing
  customized default and repairs the saved profile selection.
- Unexpected provider disposal no longer terminates input processing.
  Unhandled and unobserved exceptions are logged for diagnosis.
- Lua initialization and tick functions have a 100,000-instruction budget.
  A script that exceeds it is disabled until edited and its output for the
  current tick is discarded. Scripts are limited to 64 KiB of source. Import
  scripts only from trusted authors; this is not process or memory isolation.
- Profile IDs must be portable filenames. An embedded profile ID cannot
  redirect subsequent writes. Explicit null values in required JSON fields
  are rejected. Theme images stay inside the themes directory, including
  checks against symlinks and junctions.
- Phone sharing is off by default. Remote browsers need the private connection
  link; stopping sharing closes remote sessions, and **Reset private link**
  revokes old links. Local OBS sources remain available. DSU starts on loopback
  unless remote emulators are explicitly allowed. HTTP and DSU are unencrypted;
  use trusted networks. Origin checks, bounded connections and route validation
  provide additional protection.
- Update metadata requires HTTPS and safe filenames. Each download uses its
  own temporary directory, a 15-minute deadline including the response body,
  and a 1 GiB size limit. Archives must match the SHA-256 digest in GitHub's
  release metadata before being saved. A release without a digest requires
  manual download. Archive selection ignores checksum files.
- Profiles are limited to 2 MiB and checked for required nested values, valid
  enums, finite numbers and unique rule IDs. Imported Lua scripts start disabled
  for review. Failed saves leave the running profile unchanged, and profile
  save/switch/delete operations are serialized.
- Failed input reads attempt to release previously held virtual controls and
  show an error on the affected controller. A failed output write cannot be
  guaranteed to release a disconnected or unresponsive device.
- The self-contained runtime is updated to .NET 10.0.13. Dependencies include
  Avalonia 12.1.4 and Microsoft.Extensions 10.0.13.

### Performance and reliability

- Lua reuses its coroutine stack between ticks while preserving instruction
  limits and script state. A local simple-script check dropped allocation from
  about 2 MiB to 8 KiB per tick; actual device latency was not measured.
- Mapping durations use monotonic elapsed time, so changing the system clock
  does not extend autofire phases or pause the runtime loop.
- Linux keyboard/mouse capture detects hot-plugged devices, clears held input
  on reader failure/unplug and uses bounded polling for shutdown.
- Cached theme paths avoid repeated filesystem checks while drawing.
  A theme refresh now also clears compiled OBS layouts, so changed artwork
  and expressions appear after refresh.
- Removed per-read device-status updates that churned the device catalog.
- A missing HIDMaestro SDK produces one actionable warning per slot retry,
  without an extra warning from the initial probe.
- HIDMaestro SDK searches and controller retries use monotonic cooldowns,
  so changing the system clock cannot skip a delay or postpone recovery.
- A failing rumble subscriber no longer interrupts controller reconfiguration
  or shutdown; other subscribers still receive the final motor-stop signal.
- A DSU loop ending cancels its sibling loops so the server can shut down
  or retry instead of waiting indefinitely.

### HIDMaestro integration

- GameFlow now talks to HIDMaestro through a typed adapter built against
  HIDMaestro 2.0.1. It needs HIDMaestro 2.0.1 or a later 2.x release.
  A 1.x DLL or any other version is refused with a status message that names
  the version found and the range needed. It is never loaded.
- HIDMaestro installs or upgrades its driver when GameFlow first creates a
  virtual controller while running as Administrator. If another running
  program still uses the 1.x driver, HIDMaestro installs its driver beside the
  old one. The log reports the driver install outcome.
- All slots share one SDK backend and session. Driver initialization runs at
  most once; a failed installation is remembered until GameFlow restarts,
  preventing repeated installation sweeps while other slots are active.
- The DLL is still not shipped. Place `HIDMaestro.Core.dll` next to
  `GameFlow.App.exe`, in a `HIDMaestro` subfolder beside it, or in the folder
  named by the `GAMEFLOW_HIDMAESTRO_DIR` environment variable.
- The profile picker lists only gamepad and arcade-stick profiles. Wheels,
  flight gear, pedals, mice and keyboards are hidden. Mice and keyboards used
  to appear.
- Fixed the VID/PID used to hide GameFlow's own virtual pad from the input
  list before it activates. It was wrong for DualShock 4 and Xbox One, and now
  comes from the HIDMaestro catalog.
- Fixed trigger axes for profiles that declare no sticks or triggers, such as
  the Switch 2 Pro.
- The generic DirectInput controller is limited to 32 buttons. The template
  editor clamps to 32.
- Removed a hiding path that claimed the virtual pad by device instance ID.
  It never worked.
- Source builds download the pinned HIDMaestro release once to compile the
  adapter, so the first build needs network access.
- SDK searches and output retries keep their cooldowns across system-clock
  changes. Rumble teardown isolates failing subscribers and still delivers
  the final stop to other listeners before removing the virtual controller.

### Build and release quality

- Fixed 44 xUnit cancellation-token warnings without disabling the analyzer.
- Added regression coverage for clock changes and rumble teardown failures.
- CI builds with warnings treated as errors. Releases include four platform
  archives and their SHA-256 files; publishing checks every checksum and
  rejects missing or unexpected assets before creating the GitHub release.

### Interface fixes

- Main navigation keeps a selected page. Hiding tab headers no longer clears
  selection and leaves the main content blank.
- Resource lookup uses the installation directory, so launching from a shortcut
  or another working directory still finds translations.
- **Download update** shows progress, cancellation, retry and completion. It
  clearly explains that the archive must be extracted and installed manually.
- Settings distinguish immediate changes from pending edits. **Save and close**
  validates polling rates and keeps errors readable. Window and polling controls
  are available again, and the input-rate override now reaches the live runtime.
- Dialog sizes fit the owner's monitor. Virtual-controller tuning can be opened
  with Enter/Space and has a visible keyboard focus indicator. Missing-theme
  instructions show the actual data path on every platform.

### Downloads and requirements

| Archive suffix | Platform | Virtual gamepad output |
| --- | --- | --- |
| `win-x64.zip` | Windows x64 | HIDMaestro 2.0.1 or a later 2.x release, obtained separately; Administrator required |
| `linux-x64.tar.gz` | Linux x64 with glibc and a graphical desktop | Preview only |
| `osx-arm64.tar.gz` | Apple Silicon macOS | Preview only |
| `osx-x64.tar.gz` | Intel macOS | Preview only |

Extract the complete archive, keeping `themes/`, `Localization/` and
`appsettings.json` beside the executable. .NET and SDL3 are included; no .NET
SDK is required to run a release. Source builds require .NET SDK 10.0.401 or
later within the .NET 10 line. Use an OS supported by
[.NET 10](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)
and Avalonia; Linux also needs the desktop's native graphics libraries.

Linux keyboard/mouse capture requires access to `/dev/input`; mouse output
requires `/dev/uinput` access. macOS capture requires Input Monitoring and
mouse output may require Accessibility permission. macOS binaries are unsigned
and not notarized. HIDMaestro is not bundled or modified by this release.

Before upgrading, close GameFlow and back up the `GAMEFLOW` user-data folder
(Windows: `%LOCALAPPDATA%/GAMEFLOW`, Linux: `~/.local/share/GAMEFLOW`,
macOS: `~/Library/Application Support/GAMEFLOW`). Extract into a new folder
and retain any separately installed HIDMaestro SDK. Profiles keep schema
version 6. Older profiles continue through the existing migration path.

Archives now include release documentation, dependency metadata and available
upstream notices. Compare the archive's SHA-256 against its `.sha256` file
before extracting. Checksums detect corruption; the archives are not signed,
and are not proof of publisher identity. The in-app downloader verifies the
SHA-256 digest supplied by GitHub's release API.

### Known limitations

- Linux and macOS virtual gamepad output remains Preview only.
- HTTP private links are bearer secrets over unencrypted transport. DSU remote
  mode has no authentication or encryption. Never expose these ports to the
  internet or use them on untrusted networks.
- Lua instruction budgets do not bound native library calls or total memory.
- Real controller, Bluetooth, rumble, OBS and HIDMaestro compatibility still
  require hardware validation for the release candidate.

## v1.0.6

### Added

- **Axis inversion per profile.** A new Axis inversion card on the profile
  page inverts the left stick X and Y, the right stick X and Y, and L2 and
  R2 for one game. The game gets the inversion. The on-screen controller
  shows it only when "Show the inversion on the on-screen controller" is
  on, so pushing up still draws as up. Profiles move to version 6. A
  profile from an older version loads with nothing inverted.
- **New brand.** A new brand mark in the title bar and on the splash
  screen, a new app icon, and new splash art.

### Fixed

- **Phones and the OBS PC reach the web controller with no manual firewall
  rule.** The rule that GameFlow made named `GameFlow.App.exe`, but the web
  server runs on HTTP.sys, which accepts connections in the Windows System
  process. That rule never matched, and the Options page still said the
  port was open. The rule now has no program filter, covers every network
  profile, and accepts only local-subnet and private addresses. An elevated
  GameFlow writes it, and the URL reservation, when the server starts. The
  status check reads the rule fields and calls an old rule stale.
- **Touchpad fingers show in the OBS overlay.** Most skins have no
  `trailpad` node, so the overlay drew no fingers. It now draws them on the
  skin's touchpad the same way as the dashboard.
- **The OBS overlay follows skin and type changes.** The overlay loaded its
  layout once and ignored the skin picked on the dashboard. It now shows the
  skin of the slot's dashboard panel, and the server sends a new layout
  within 250 ms when the skin or the output type changes. OBS needs no refresh.

### Changed

- **Touchpad fingers draw as smoke.** The dashboard and the OBS overlay drew
  each finger as an ember trail, sparks and a bright dot. Each finger is now
  a soft glow that leaves smoke puffs. A puff starts in the finger's colour,
  rises, grows, turns grey and fades.

### Removed

- The "Allow on public networks" and "Open network settings" buttons. The
  one firewall rule now covers every network profile, for LAN addresses only.
- The `RELEASE-1.0.x.md` files. This changelog is the one source of
  release notes.

## v1.0.5

### Added

- **Sticks and triggers can be calibrated, not just buttons.** Per-device
  calibration only ever covered buttons and hats, and an axis is not a
  button — so a pad whose analog controls arrive on the wrong axes could
  not be corrected at all. Reported from a PS2 pad behind a PS2-to-PS3
  converter: the converter presents a DualShock 3's VID/PID, SDL applies
  the DualShock 3 mapping, and the converter's right stick lands on the
  axes that mapping calls the triggers. The stick read dead while moving
  it pulled L2/R2.

  Six move-to-detect prompts, two per stick and one per trigger. Two per
  stick because a stick is two independent axes on the wire and a
  scrambled axis order rarely moves X and Y together. Every prompt asks
  for the positive direction — right, up, or fully pulled — so the
  direction pushed decides the orientation and there is no separate
  "inverted?" question. Travel shape (centred, half, or resting at an
  extreme) is inferred from where the axis sits at rest, which is the
  only thing that can tell a unipolar trigger from a stick half-axis.

  This could not be worked around at the profile level: a trigger source
  is clamped to 0..1, so a stick arriving on one lost its entire negative
  half before any mapping rule could see it.

- **On/off triggers for pads whose L2/R2 are switches.** Answering a
  trigger prompt with a button binds it as a digital trigger — full value
  pressed, zero released — so a game reading the analog axis gets a real
  value instead of nothing. Most PS2 converters have no trigger axis to
  bind. An analog trigger also closes a digital button early in its pull,
  so a button press is held back briefly to see whether an axis follows;
  the axis wins if it does, rather than a pressure-sensitive trigger
  being quietly reduced to a switch.

- **Silencing an orphaned axis.** Moving a stick onto the trigger axes
  does not stop SDL reporting that same motion as L2/R2. A target can now
  be forced to zero, which is distinct from leaving it unbound — unbound
  keeps whatever SDL produced.

- **Both calibration passes are offered inside the setup guide**, not
  only on the Devices page. A pad whose stick lands on the wrong axis is
  exactly the pad being set up for the first time, and the guide's own
  preview shows it as a dead stick that pulls a trigger.

### Fixed

- **A DualShock 3 drew no controller at all.** GameFlow ships no
  PlayStation 3 theme pack, and a style with no pack rendered an empty
  panel — as did the legacy generic Xbox style that older persisted
  preferences still carry. Both now draw with the closest family member
  that does have one (DualShock 4 and Xbox One respectively), restricted
  to controllers whose button complement is a superset so nothing goes
  undrawn. Substitution happens only when the alternative is drawing
  nothing: a style with its own themes never reaches a stand-in, so
  removing every DualShock 4 skin still surfaces the "install a theme"
  message rather than quietly showing a DualSense. The skin picker keeps
  matching exactly, and each substitution is logged once, since it is
  otherwise invisible on screen.

- **The setup guide's device list silently stopped updating.** Catalog
  changes arrive on the SDL worker thread and the guide mutated UI-bound
  state directly from it, so the dispatcher access check threw and the
  worker's keep-the-loop-alive handler swallowed it as a bare "SDL worker
  tick failed; continuing." Every pad connected or disconnected while the
  guide was open went unnoticed. The guide's "Next" button also only
  re-evaluated whether calibration was running when the device catalog
  happened to change, so its enabled state trailed the wizard.

### Changed

- **Per-device maps carry axis bindings alongside button and hat
  bindings.** `device-button-maps.json` written by earlier builds loads
  unchanged; the new field is absent and reads as empty. The two
  calibration passes merge into one map rather than overwriting each
  other, so re-running one does not drop the other's work.

## v1.0.4

### Added

- **The setup guide now performs the whole setup, not just the creation.**
  Three steps were added around the existing ones.
  - **Check the buttons line up.** The chosen pad's live layout, with the
    Devices page's own calibration wizard driven from inside the guide
    rather than described as somewhere to go afterwards. A mis-mapped pad
    is invisible until something built on top of it behaves oddly, by
    which point the guide is long finished; pressing the buttons against a
    picture is the cheapest check there is.
  - **Name it.** With more than one virtual controller the name is the
    only thing telling them apart, and the guide previously left it as
    whatever the registry generated.
  - **See both layouts.** The physical pad and the emitted controller side
    by side, live, so the mapping can be confirmed by pressing something
    and watching both move — with a pointer to where to change it.
- The detection step now **picks** a controller rather than the creation
  silently taking whichever gamepad the catalog listed first. With two
  pads connected that was a coin toss, and nothing said which had been
  chosen — so the layout check, the name and the review could all describe
  a controller the user was not holding.

### Fixed

- **The dashboard's physical panel took far longer to draw than the
  virtual one beside it.** The virtual side has always known its own kind
  — it is whatever the slot was created to emit — so it drew immediately,
  while the physical side was left on Auto, which reads vendor and product
  off an incoming frame and so could resolve nothing until the runtime
  produced one. The visible result was a finished controller on the right
  and "no controller theme installed for this style" on the left. The
  catalog knows what the pad is the moment it is assigned, so the art is
  taken from there; Auto still applies for hardware the catalog does not
  recognise.

- **The setup guide's review step showed a motionless pad and no theme
  for the controller it had just created.** Both halves read from the new
  slot's snapshot pair, and a slot created a second earlier has not
  produced one: its rebuild is debounced, so the physical half was empty
  exactly where the user is asked to press something and watch it move,
  and the virtual half had no vendor/product for the art to be inferred
  from — reporting no theme beside a controller that had been created
  successfully. The physical half now stays on the pinned feed, which is
  already live from the previous step and owes nothing to slot startup,
  and the emitted controller's art comes from the output kind that was
  chosen rather than from frames that do not exist yet.

- **A pinned controller panel only animated while some other controller
  had an enabled slot.** The per-tick publish that feeds pinned physical
  panels sat below the coordinator's "no enabled slots, nothing to do"
  early return, so with none — a fresh install, every slot disabled, or
  the setup guide's layout check, which runs before the slot it is about
  to create exists — the panel drew the right controller and then never
  moved. Pinned panels do not belong to a slot, so they are now fed
  before that exit rather than after it.
- **The controller surface clipped its own title.** It declares a 260 px
  minimum and a fixed 30 px title row, and a shorter container does not
  shrink it — it clips it, top first, taking the title with it. The setup
  guide's boxes were shorter than that minimum.

- **The setup guide's layout check showed "No controller theme
  installed" over a blank panel.** Two causes, both invisible from the
  outside. The runtime publishes physical snapshots only for PINNED
  devices, and the guide pinned nothing — so it read back an empty
  placeholder whose vendor and product are zero and whose name is the
  catalog id. The controller art is then resolved from that frame, finds
  no match, and reports no theme. The guide now pins the pad it is
  showing (and unpins it on the way out, unless the user had pinned it
  themselves), resolves the art from the catalog's vendor/product rather
  than from the frame, and stamps that identity onto the placeholder so
  the right controller is drawn from the first tick rather than after the
  first frame arrives.

- **A controller could come back offline after a restart, showing its raw
  id and refusing to be configured, until its virtual controller was
  killed.** A device's stable id is a hash of vendor, product and name,
  and a virtual pad impersonates the real one down to exactly those — so
  both hashed to the same id and were separated only by an ordinal
  suffix handed out in enumeration order. That order is not stable across
  restarts. When the virtual pad enumerated first it took the bare id and
  the real controller became "-2", so every slot referencing the bare id
  resolved to a device that is deliberately hidden from the catalog:
  offline, nameless, unconfigurable. Killing the virtual controller freed
  the id and the real one reclaimed it, which is why that appeared to be
  the fix. Virtual pads now hash in their own signature space, so they
  cannot collide with the hardware they imitate. Ids for real hardware
  are unchanged, so no saved assignment needs migrating.

- **Adaptive triggers were encoded in the wrong parameter layout, and
  the vibration modes produced complete silence.** Effects `0x21`, `0x25`
  and `0x26` are the DualSense firmware's EXTENDED trigger set, and they
  do not take a start byte and a strength byte: they take a ten-bit mask
  of which zones along the pull are engaged, followed by three bits of
  amplitude per zone packed across four bytes. GameFlow wrote simple
  parameters into that layout. Nothing failed — the effect id was right,
  the enable bit was right, the write was accepted — so an arbitrary
  handful of zones got engaged at arbitrary strengths, which is why the
  resistance modes felt roughly plausible and hid the problem.
  Vibration did not survive it: frequency is the ninth parameter and was
  being written as the third, landing inside the amplitude mask and
  leaving the frequency byte at zero. A buzz with no rate to buzz at is
  silence, and only a change to the effect produced the momentary tick
  that gave it away. Positions now travel as zones, strengths as the
  firmware's eight levels, and a request with no frequency or no strength
  is reported as "off" rather than arming a trigger that cannot act —
  which also fixes a zero strength wrapping to seven, i.e. full.

- **Choosing a distinct adaptive-trigger mode gave a different effect.**
  `AdaptiveTriggerMode` has seven values and the effect kind it was
  narrowed onto had four, so the Mode -> Effect -> Mode round trip in the
  middle of the pipeline was lossy: Multiple-position feedback and Slope
  feedback both reached the pad as plain Constant resistance, and
  Multiple-position vibration as plain Vibration. The UI went on showing
  the mode that had been picked and nothing was logged, so the pad was
  running a different effect from the one on screen. The DualSense
  encoder already writes distinct effect ids for all seven, so the detail
  was discarded for nothing. The effect kinds now mirror the mode set
  one-to-one.

- **The battery a virtual pad reported was a tenth of the real charge.**
  The SDK documents the underlying report field as "0..10 (Sony firmware
  convention)", and that wording was taken to describe the SDK's own
  property as well. It does not — the property takes a percentage and the
  codec down-scales into the Sony field itself, so scaling here divided
  the charge a second time. Measured on a live pad: a source at 25% was
  submitted as 3 and read back as 3%, one at 65% as 7 and read back as
  about 7%. Both match the raw number rather than a tenth of it, which
  the 0..10 reading cannot account for. Charge now travels as a
  percentage.
- **The first hover of a control flashed the wrong highlight shape.**
  Theme bitmaps decode in the background and the first request for one
  returns nothing, so the click and active overlays — which an idle
  render never draws, and whose first request is therefore the user's
  first hover — had no silhouette for that frame and fell back to a
  rectangle before correcting themselves. Every image a theme references
  is now decoded when the theme is set, at a moment when nothing is
  waiting on it.
- **Startup contention set the dashboard's refresh rate for the whole
  session.** Warm-up ends after four seconds, but a multi-slot dashboard
  is still faulting in the better part of three hundred theme bitmaps
  well past that, and every completed decode posts a repaint. The
  adaptive rate read that as a verdict on the hardware and stepped 165 Hz
  down to its 10 Hz floor in a second and a half. Measurement shows the
  refresh itself costs 0.2 ms against a 115 ms gap, so it was never the
  work being timed. No throttling decision is now taken while theme art
  is still decoding, and a ceiling relaxes after ten quiet seconds rather
  than thirty.

- **The dashboard pinned itself at 10 Hz for the rest of the session.**
  The adaptive tick rate remembers a rate the machine failed to hold and
  keeps recovery below it, which is right; testing the proposed step
  against that ceiling was not. Recovery halves the interval, and halving
  overshoots the ceiling in one jump every time — from the 10 Hz floor
  the step is to 20 Hz, past any ceiling below that — so every recovery
  step that could ever be proposed was rejected and the rate could only
  travel downwards. A single stall while themes were still decoding at
  startup therefore fixed the refresh rate at its floor for the whole
  session, which is the permanent choppiness the recovery path exists
  to prevent. Recovery now approaches a failed rate asymptotically
  instead of being refused, so it still cannot oscillate into one, and a
  ceiling is relaxed after thirty seconds without an overrun — startup
  contention no longer decides how the dashboard runs an hour later.

- **Hover and press highlighted the wrong shape on half the controls.**
  L1, R1, the touchpad, Options/Share and the PS button drew a plain
  rounded rectangle (or, for the PS button, a stretched ellipse) instead
  of the control's own silhouette, while the D-pad, face buttons, sticks
  and triggers were correct. The split was not arbitrary: theme bitmaps
  decode on a background thread, so the first request for any image
  returns nothing and schedules a repaint for when it lands — and the
  highlight cache stored that nothing permanently. Art the ordinary
  render already draws was decoded long before anyone could hover it, so
  it silhouetted correctly. The click/active overlays are drawn only
  while a control is held, so a hover was always the very first request
  for them, always got nothing back, and cached that for the rest of the
  session. A not-yet-decoded mask is no longer cached, so the highlight
  picks it up on the repaint the decode already posts.

- **The PS / Guide button could not be hovered, clicked or mapped.**
  Theme bindings are almost all `group:member` — `quad_right:s`,
  `bumpers:l` — and the hit-tester's variable extractor required that
  colon before it would report a binding at all. Every Sony pack names
  the PS button plainly `home`, which has no colon, so it returned
  nothing and the button produced no hit result: no highlight, no
  click-to-map, no mapping. The mapper's own `"home" => "Guide"` case
  had been present and unreachable the entire time. Any variable name is
  now accepted; deciding what is mappable belongs to the mapper, which
  already returns nothing for names it does not recognise.

- **Virtual controllers appeared as real hardware before disappearing
  again.** GameFlow recognises its own emitted pads by three signals, and
  a live capture showed the pads matching none of them: HIDMaestro
  enumerates them under `HID\HIDCLASS\...`, which carries neither the
  `hidmaestro` name nor the `ROOT` enumerator the other two look for. So
  every poll classified them as physical hardware, and they were only
  withdrawn later by the slower vendor/product filter — the visible
  "appears as a real controller, then vanishes" sequence. A HID device
  parented by the HID stack rather than by a bus is now recognised
  directly: real pads always name their bus in that path position
  (`HID\VID_054C&PID_0CE6&...` over USB, `HID\{00001124-...}_VID&...`
  over Bluetooth), so nothing physical matches. Two consequences beyond
  the flicker: the pad is no longer offered back as an input source, and
  GameFlow stops battery-polling a device it created itself.
- **The window in which a new virtual pad was unclaimed.** The owning
  slot published its vendor/product signature only *after* the device had
  been created, leaving a gap in which the device existed in Windows —
  and could therefore be enumerated — with nothing yet claiming it. The
  signature is now reserved before the creation call and released if it
  fails, so there is no moment at which the device is visible and
  unowned. A real pad of the same model that was already connected is
  still unaffected, because the catalog compares against when each device
  was *first* seen.
- **The touchpad click never reached a virtual DualSense or DualShock 4.**
  The sink submitted it as HIDMaestro's `Share` button, and every Sony
  profile marks `Share` with the SDK's explicit "this pad does not carry
  this button" sentinel — so the press was dropped on the floor rather than
  landing on the touchpad. It is now submitted as `Touchpad`, which those
  profiles map to the real descriptor button.
- **Paddles and the mic-mute button reached nothing.** `Paddle 1-4` and
  `Misc1` were absent from the submit list entirely, so mapping a paddle
  onto a virtual controller did nothing at all. They now pair by side with
  HIDMaestro's own paddle buttons, matching how the SDL reader fills them.
- **Virtual controllers reported no motion and no touch.** The DualSense and
  DualShock 4 report layouts declare gyro, accelerometer and two touch
  fingers, and the sink never wrote any of them — so every frame went out
  with those fields zeroed, which a game reads as a controller held
  perfectly still with nothing on its touch surface. This is the same shape
  as the battery bug fixed in 1.0.3: an unwritten field is not an absent
  one. Motion is now converted from the snapshot's SDL units (rad/s, m/s²)
  into the SDK's (deg/s, g) and touch from normalized coordinates into the
  Sony surface range. A source with no gyro still reports *no motion*
  rather than zeroes, so "held still" and "no sensor here" stay
  distinguishable.
- **The first virtual controller could end up mis-named in a multi-slot
  session.** Creating a second controller re-triggers Windows PnP
  driver-bind activity that overwrites the first one's friendly name. The
  SDK exposes a settling call for exactly this race and GameFlow never made
  it; it now runs once per rebuild, after every slot's device exists.
- **A missing HIDMaestro DLL flooded the log at the polling rate.** Every
  path that marks the output backend unavailable is supposed to latch the
  verdict and arm a retry cooldown, but the two most likely ones — the DLL
  not being found, and running on a non-Windows platform — latched without
  arming. The cooldown is the gate, so every tick fell straight through it,
  re-probed and warned again: roughly a thousand identical lines a second
  per slot, to the console and the rolling file sink, with that file I/O
  landing on the runtime tick thread. The verdict is now held for 45
  seconds, so dropping `HIDMaestro.Core.dll` in beside a running app still
  recovers on its own, quietly.
- **Per-device tuning was saved outside the application data folder.** It
  resolved `%LocalAppData%\AutofireNext` directly while everything else had
  moved to `%LocalAppData%\GAMEFLOW`, so slider settings, rumble, lighting
  and adaptive-trigger configuration were the only state left behind by the
  rename's migration — invisible to a folder override and to anyone backing
  up their data folder. It now goes through the same path resolver as
  profiles, slots and settings, which also means the one-time copy from the
  legacy folder picks it up.
- **The exit watchdog killed the process before shutdown could finish.** It
  fired after four seconds while the graceful stop was given five, so a host
  that took between four and five seconds to release native handles — the
  case the five seconds exists for — was hard-killed mid-teardown instead.
  The watchdog now waits out the full graceful budget and only acts on a
  genuine hang.
- **`StartRuntimeOnLaunch` did nothing.** The setting has been documented
  since the options type was introduced, but nothing read it: setting it to
  `false` started the runtime anyway. It is now honoured — no input source,
  output sink or slot pipeline is created, which is the diagnostic mode it
  always described.
- **Two view models leaked their localization subscriptions.** The touchpad
  and output-template editors subscribed to the culture service with
  anonymous handlers that could never be detached, so they and everything
  they held stayed alive for the life of the process and kept reacting to
  language changes after their panel was gone.

### Known limitations

- **Battery, motion and touch cannot pass through a USB Sony output
  profile.** They travel in a Sony report's extended section, and
  HIDMaestro runs that section's codec on the input direction only for a
  profile that arms it. Checked against the shipped catalogue:
  `dualshock-4-v1-full` and `dualsense` set neither `armOn` nor
  `alwaysArmed`, while `dualsense-bt` arms on a feature read. So the
  battery byte is never written and whatever GameFlow submits goes
  nowhere — the submit succeeds, the SDK accepts the field, and the value
  simply does not reach the wire. Diagnosed by changing the submitted
  charge from 3 to 25 and watching the reported value not move. GameFlow
  now warns when such a profile is deployed and names the Bluetooth
  alternative; it cannot work around it.

### Changed

- **Preview, Devices & profiles and Mappings are one page.** Three
  sibling tabs all described the same controller, and the split forced a
  round trip to do anything useful — the mappings tab opened by telling
  you to "return to Preview and click the control you want", which is a
  tab admitting it is in the wrong place. Setting a controller up now
  reads top to bottom: see it, say what drives it, map it.
- **Tuning moved in with the virtual controller it tunes.** It was a
  sibling tab with a slot picker of its own, restating a choice already
  made one tab over — and the two could disagree, so the tuning panel
  could be editing a different controller from the one on screen. It is
  now a tab of the selected controller and follows that selection.

- **Adaptive-trigger writes are logged once, like rumble.** A trigger
  mode that "does not work" can fail at the encoder, in the plan, or at
  the pad, and from outside the three are indistinguishable. The line
  names the effect asked for, its parameters, and whether the pad
  accepted it.

- **Dashboard tick telemetry is aggregated rather than sampled.** The
  old line reported one overrun per five seconds, which cannot tell "one
  hitch every few seconds" from "every tick is late" — and those need
  different fixes. It now reports tick count, mean and worst gap, overrun
  count, and the time spent inside the refresh itself, so the share lost
  elsewhere on the dispatcher is visible rather than inferred.

- **The hover/press highlight says once per element which path it took**
  — the element's own silhouette art, or the fallback shape — together
  with the art path, whether the mask actually loaded, and the bounds. A
  highlight that comes out as a plain rectangle has two causes that look
  identical on screen, and nothing in the log told them apart.

- **An XInput output packet in an unrecognised shape no longer reports
  itself as broken rumble.** XUSB carries more than vibration on that
  channel — Windows sends an LED/index packet the moment it binds a pad,
  before any game is running — and the warning claimed "rumble will not
  reach the pad", which is not what an unknown shape means and is not
  what was happening. It is now an informational line that says the
  packet was ignored, notes that recognised packets are still decoded and
  delivered, and is emitted once per distinct payload length rather than
  once per pad, so a shape that only shows up during actual vibration
  stays visible against the startup chatter.
- **Battery submission is logged once per virtual pad**, with the source
  pad's charge and the value written side by side. A pad reading "5%" has
  two indistinguishable causes — the source reporting no charge at all,
  so the no-battery fallback is what gets written, or the value being
  read back on a different scale — and the existing logs could not tell
  them apart.
- **The runtime tick no longer allocates on its steady path.** Several
  per-frame costs that scaled with the polling rate were removed: the slot
  registry deep-cloned every slot on every read (once per tick, plus once
  per frame from the effects producer and the DSU server); the coordinator
  rebuilt and re-sorted its virtual-output filter every tick to hand the
  device catalog a list that had not changed; the mapping pipeline allocated
  a diagnostics list and a two-entry dictionary per frame and re-formatted
  the same remap notes thousands of times a second; and the HIDMaestro sink
  built a fresh button list, boxed a button mask and re-parsed the D-pad
  direction from a string on every submit. Behaviour is unchanged — this is
  garbage-collection pressure removed from the path whose pauses are felt as
  input lag.
- **Button state is a bit mask rather than a dictionary.** Every controller
  snapshot carried a 24-entry `Dictionary<ButtonId, bool>`, and the mapping
  pipeline cloned it on every frame of every slot — roughly ten megabytes a
  second of short-lived garbage at full polling rate across sixteen slots,
  to hold twenty-four booleans, on the path whose collection pauses are felt
  as input lag. It is now four bytes with no allocation, and the whole-map
  operations (merging several devices into one slot, deciding whether a
  repaint is owed, detecting which buttons changed this tick) became single
  instructions. Behaviour is unchanged, with one exception that is a fix:
  a source reporting a sparse button map could previously leave the shift-
  layer resolver holding a stale "still pressed" for a button it had
  stopped reporting.
- **Environment overrides accept a `GAMEFLOW_` prefix** — for example
  `GAMEFLOW_Runtime__DashboardRefreshHz=120`. The pre-rename `AUTOFIRE_`
  prefix is still read, and `GAMEFLOW_` wins when both are set.

### Removed

- **The legacy localhost overlay server.** Disabled by default and
  superseded by the OBS browser overlay, it still started a hosted service
  and carried its own copy of an overlay page on every launch. The OBS
  overlay under **Settings → Stream overlay** is unaffected.
- Dead scaffolding with no remaining callers: the placeholder output-sink
  base class that had no subclasses, and the button-prompt asset loader
  (whose asset folder never contained any assets).
- **The compile-time HIDMaestro tier.** A second copy of the output sink
  lived behind `#if HIDMAESTRO_SDK`, but nothing defined the symbol and no
  project referenced the SDK assembly, so it could not be built — or
  compiler-checked — without editing the build first. It duplicated the
  runtime bridge and had already drifted from it. The bridge, which loads
  `HIDMaestro.Core.dll` from beside the executable with no rebuild, is
  unchanged and remains the only path.

## v1.0.3

### Fixed

- **Phones could not reach the web controller even with a firewall rule.**
  A Windows Firewall rule names the network categories it covers, and a
  machine with several adapters up is on several categories at once. A
  rule covering Private looked like it applied while a home Ethernet
  filed as Public — the network a phone actually connects over — stayed
  blocked. GameFlow now checks that the rule covers *every* active
  category, names the one it misses, and offers both fixes: re-categorise
  the network in Windows (safer) or widen the rule to Public.
- **Virtual controllers always reported ~10% battery.** The battery
  fields on the emitted HID report were never written, and unwritten is
  not the same as absent — a DualSense or DualShock 4 report always
  carries a battery, so zero decoded as nearly flat, forever, whatever
  was driving the slot. Charge now travels from the source pad through to
  the virtual one; a source with no battery reports full, which is what a
  wired controller says about itself.
- **Holding AltGr registered Control as well.** On every layout with an
  AltGr key — Czech, German, Polish and most other non-US layouts —
  Windows injects a phantom Left Control press ahead of Right Alt. It was
  lighting up the on-screen keyboard and firing any mapping bound to
  Control whenever the user typed a character needing AltGr. The injected
  press is now identified and suppressed for as long as AltGr is held.
- **The dashboard was unusable for the first ten seconds after launch.**
  It ticked at the display's full refresh rate straight into startup
  contention, then read that contention as a slow machine and throttled
  itself to 10 Hz, taking a further eight seconds to recover. Startup now
  runs at a fixed modest rate and no throttling decisions are taken from
  measurements made during it.
- **Adding a controller opened the Tuning tab** instead of Virtual
  controllers, after Tuning was inserted between them.
- **Tab headers ran into each other** in the tuning editor and every
  other ordinary tab strip.
- **VIRTUAL and LIVE overlapped** on each dashboard panel.
- **The bottom of the Options dialog could not be scrolled to**, leaving
  the last control permanently behind the button bar.
- Tuning sliders had no track to travel along, and its numeric fields
  stretched the full width of the window.
- Mapping summaries and rule cards were clipped through the middle of a
  line of text rather than ellipsised.

### Added

- **A setup walkthrough.** Four steps that *perform* the setup rather
  than describing it: it explains what a virtual controller is, waits
  live for a pad to be connected, asks what games should see, and creates
  and assigns the slot. Shows once on first run, and is available any
  time from **Setup guide** in the sidebar.
- **Phone and OBS on the dashboard.** "Use a phone" opens a sheet with
  the address, an Open button and the reachability diagnosis; "Copy OBS
  layout" puts the browser-source URL straight on the clipboard. Both
  previously existed only inside Options.
- **Open / Preview buttons** beside the Copy buttons for the phone
  controller and stream overlay.
- **Plain-language help throughout controller tuning**: an orientation
  line per tab, a named preset row, and a tooltip on every term of art
  written in terms of what you would observe rather than what the number
  does to the signal.
- A translation-catalogue test that fails the build when a language is
  missing a key, carries a stale one, or leaves a translation empty.

### Changed

- Every stock control — combo popups, scroll bars, check boxes, sliders,
  progress bars, tool tips — now follows the selected GameFlow theme.
  Several of the rules meant to do this had been silently matching
  nothing since the move to Avalonia 12.
- Disabled buttons now look disabled.
- The window's minimum size no longer exceeds a 1366x768 laptop panel in
  both axes, which used to open the shell partly off-screen with no way
  to drag it back.
- Filled in eight keys the code asked for that no language defined, and
  six keys missing from German, Spanish, French, Italian, Polish and
  Russian. These translations are unreviewed by native speakers.

### Known limitations

- The battery fix is verified against the HIDMaestro SDK's state surface
  but has not been confirmed against a game reading the emitted value.
- The firewall rule is registered for the executable's current path, so a
  build that moves needs the rule re-created from Options.
