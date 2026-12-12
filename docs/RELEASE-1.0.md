# Echo Heist 1.0.0 release record

1.0.0 is the public release line following internal 1.6.0 builds. Preserve the application ID, storage keys and competitive rules independently of the marketing label. Advance platform build counters beyond Android 12 and iOS 11. Do not use a lexicographic version comparison to decide whether a save can load.

## Build 23 player registration

Eligible players enter their age once, then choose a guest profile or Google. A guest enters a full name and a unique game username. The service gives the player an ID and stores the age and full name encrypted. The guest device keeps a private credential for recovering an expired session. Returning registered players can play solo during an outage and sync later.

Google opens the account chooser in the browser. A one-time return ticket and a private device verifier complete sign-in. The Unity player opens Home for an existing profile and asks new players for a username and any missing name. Linking a registered guest keeps the existing ID, save, rewards and statistics. If Google already belongs to another player, the guest can choose a different Google account or return to the game with their progress. Private save access alone grants no social or competition permissions.

The rooftop loader stays visible while the game prepares and for five foreground seconds. Reduced motion uses a still courier. Full names, emails and birth dates are absent from public rankings. The full game username identifies a registered player on eligible shared screens.

This build is a private release candidate. Public collection of registration details still requires publisher clearance. Synthetic identities are used for the automated OAuth exchange, with real signature, nonce, callback and database checks.

The final packaged game passed the complete registration journey in Chromium and WebKit at phone sizes. Both engines registered a guest, earned a reward, linked Google, retained the guest ID and reward, completed a new Google profile and restored a returning player. The loader checks covered five visible seconds, background and foreground changes, animation and reduced motion. The MariaDB suite checked invalid input, simultaneous username reservations, denied consent, conflicting Google accounts, replayed return tickets, guest recovery, account deletion and save conflicts. All ten campaign replay checks passed.

Five previous web players, including Build 22, upgraded to Build 23 in each browser. Each test resumed the saved level at its checkpoint with the original score and lives, restarted offline and collected another crystal. A player whose previous installation recorded only an age band can supply their age in years when creating a profile.

The [native onboarding tests](https://github.com/complexsource/echoheist/actions/runs/48996699754) ran the test-signed APK on an Android 15 emulator and the iOS player on an iPhone 17 Pro simulator. Both entered an age, chose guest, continued solo with registration unavailable, restarted at Home and entered the campaign. The iPhone test also exercised the native keyboard. The [iOS device build](https://github.com/complexsource/echoheist/actions/runs/48995841640) produced an unsigned ARM64 archive. Packaging verified the bundle ID, Build 23, the Google return URL scheme and both native executables. The hosting ZIP has SHA-256 `335afecaec8e9660b41952d36cbbdb66ab2f871d79d769032fb992f411feb316`. Physical-device play, real Google consent and store signing are separate release checks.

## Build 22 onboarding and private profiles

The loading screen follows the courier across the rooftops. The browser uses a still pose when reduced motion is enabled. A new installation asks for a whole age in years. The device remembers the eligibility band. Under 13 blocks entry before the account service is contacted. Existing age decisions and campaign saves survive the update.

Eligible players choose guest or Google. Offline guests can play the whole solo campaign. In a reviewed registration environment, guests can reserve a username and save their full name and birth date. Google supplies a verified email and name when available. The completion screen collects missing fields. The service stores private profile fields encrypted, enforces unique usernames and checks eligibility using the birth date the player enters. A guest credential stays on its device. Linking retains earned progress. When both devices have independently changed a save, the player chooses the copy to keep. Signed-in players see My Account on the home screen.

The Build 22 candidate was prepared for private testing on the publisher's instruction. Names, birth dates and Google email collection have no public rollout clearance. Game access from age 13 is a self-declaration. Online events, rankings and social features retain their separate eligibility and sharing controls. See [the hosting setup](../hosting/README.md) for the independent registration and Google settings.

Chrome and WebKit phone layouts passed fresh Google sign-in, guest registration and upgrade, returning sign-in, autofill, progress restoration and explicit conflict resolution using signed test identities and MariaDB. The backend checks invalid and leap-day birth dates, case-insensitive username collisions, missing Google claims, encryption and profile deletion. All ten historical replay streams matched. The isolated Hostinger package passed the campaign, admin MFA, account and data-safety suites.

Offline upgrades passed from four released players, including Build 21, in both browsers. Each test resumed a checkpoint and collected another crystal with the network disconnected. Android 15 ran the test-signed ARM64 APK through age entry, guest onboarding, a second launch and the first campaign tutorial. On an iPhone 17 Pro simulator, the native age field accepted a number, Done returned it to the game and Continue opened the guest and Google choices. The guest profile screen led to offline play, the home screen reopened after a restart, and the first campaign tutorial launched. Both native tests used simulators or emulators. Physical-phone play and consent against the real Google client are pending. [iPhone test](https://github.com/complexsource/echoheist/actions/runs/48981619682) and [Android test](https://github.com/complexsource/echoheist/actions/runs/48952234873). The iPhone asks for notification permission only when a player enables reminders in Settings.

## Build 21 first launch and Google saves

The Unity player asks for an age group on the first launch of an installation or browser profile. A confirmed answer under 13 blocks entry. The other two age groups can play all ten vaults as a guest and earn rewards offline. The device keeps the answer separately from campaign data. Clearing device storage removes it. No birth date or age-provider integration is required.

Google sign-in can attach a guest's earned progress to a private cloud save. A returning player can restore the backup. Two independently changed saves require an explicit choice before either copy is replaced. Control preferences and the current level checkpoint stay local. Google sign-in sends only the eligibility pass to the game server and grants no public competition or sharing permissions by itself. The publisher controls the private-save rollout separately from the regional social rollout.

An isolated Linux deployment with MariaDB and a signed Google test identity passed the complete sign-in, restore and conflict paths in Chrome and WebKit at phone sizes. Both engines passed repeat launches, the under-13 block and offline solo rewards. Saved runs from three prior releases resumed offline at the same checkpoint in both engines. The campaign and historical replay gate, email recovery, social safety and reconnect tests passed. The Android ARM64 APK is test-signed. Physical phone play and live Google consent are separate checks.

## Email sign-in and age verification follow-up

On 12 December 2026 the owner confirmed receipt of the hosted Gmail delivery test. In isolated staging, the Unity player linked an email address, recovered the same player and cloud save in a fresh browser profile, and retained the session after a reload. Chrome and WebKit used phone layouts and a synthetic mailbox. Backend tests rejected expired, replaced and reused codes. Production player sign-in still requires a reviewed market and a verified adult decision.

The publisher selected an on-device 13+ declaration for Build 21. The earlier Kai sandbox evaluation is closed for this player flow.

## Build 20 and the hosted access rollout

11 December 2026. The owner confirmed a successful live login and the MFA indicator after setting up the authenticator. The previous dashboard key was rejected. Treat all operator enrollment and recovery material as secrets. The hosted update requires named operators on public servers. If the private list disappears, the dashboard closes while guest gameplay stays available.

* The new public player can use the campaign offline. It does not register on launch. Crew offers an explicit status check and a route to the notices. The online release requires independent approvals and a signed adult check. Physical testing of this build, a real verifier, privacy and legal review, delivery credentials, real provider sign-ins, store signing and submissions remain open. Social play, online events, ads and purchases remain disabled in production.
* See [the access runbook](../hosting/README.md#enabling-a-reviewed-online-market) and [launch market review](LAUNCH-MARKETS.md). The public notices cover privacy, cookies, terms, community rules, support and appeals, deletion and withdrawal. Verify the publisher's legal identity, retention and region-specific text before publication in stores.
* An isolated restore applied the 25-table schema twice and passed table checks with unchanged checksums for the ten pre-upgrade tables. No production player rows were used for integration tests. Synthetic tests covered MFA and recovery reuse, permissions, deletion, regional restrictions, signed decisions, rejected minors and unsupported regions, device binding, expired peer visibility and consent withdrawal. The Apple and Google token issuers and Hostinger email delivery were simulated.
* The simulation passed 30 vault and difficulty combinations, all 110 daily combinations, ten historical input streams, alternate exits, weekly schedules, checkpoints, Echo actions and 180,000 randomized ticks. Chrome and WebKit both passed private play, reporting and blocking, a friend ghost race, offline reconnect, one-time device transfer and save conflict resolution. Browser results are from desktop engines at phone sizes. They do not qualify a physical iPhone or Android device.
* Native candidates use the Unity source from `21fbbbe`. The [hosted Mac archive](https://github.com/complexsource/echoheist/actions/runs/48766901972) compiled the ARM64 app and Unity framework. The later web changes replace synchronous prompts and defer external tabs until after the Unity frame. Native input still uses the phone keyboard and platform browser. Test packages stay outside source control.

| Build 20 artifact | Validation | SHA-256 |
| --- | --- | --- |
| Android APK | ARM64, API 36, test certificate and APK v2 signature | `cd0d33f6a7d523f6dfaa080784283cd3939eeb650f23f175e88897fe0cd4169e` |
| Android AAB | Debug certificate, manifest, bundletool, ARM64 and 16 KB alignment | `1d9763bd089d422e7c204ff4caa44afe509d9d1a2508a4b9103369ee8aae3453` |
| iPhone IPA | Unsigned, SDK 26.2, bundle ID, executable permissions and archive integrity | `3523052352a6950e2c83c692bb0716378c8ad84b6920b9d757caa0a3e8abf1f4` |

## Reference and recovery

Reference commit `cfdcc0c` has a matching Unity WebGL release and rules pack under `hosting/release`. The 6th input protocol runs at 60 Hz with a 14,400 tick limit. The 216-sample Echo, ten vault order, legacy campaign records and original 50 mastery marks form the compatibility baseline. Preserve `echo.profile.1`, `echo.run.1`, `echo.level.1`, `echo.tape.6` and the per-mode personal tapes. Do not renumber existing bits. A rules-breaking change needs a separate version and a migration test.

Run `python -B tests/release_gate.py` to build and execute the simulation through the .NET host. The SHA-256 fixtures cover all ten full Normal input streams. Add `--staging` on a committed candidate to exercise the exact Git hosting tree in temporary Linux containers on loopback, with random test credentials. This checks server replay, host boundaries, admin sessions and an actual dump and restore into a second schema. Requires the .NET 10 runtime and SDK support, Docker with Node 24 and MariaDB 11.4, and free loopback port 18772. No player database is used. The restored database is discarded with the test container.

Keep feature branches out of automatic production publishing. Only promote a matching player, API and verifier after both gates, native artifacts, physical play evidence and a deployment recovery check. Emergency recovery uses a reviewed revert on the release branch and a compatible data snapshot. Never overwrite live transactions with a test dump.

## Evidence register

- 11 Dec 2026. Reference simulation passed all 30 vault and mode combinations, 24 achievements, ten guide runs, 50 objectives, 4,800 layout edits and 180,000 randomized ticks with zero managed allocation in the measured loops.
- Isolated Node 24 and MariaDB passed all ten replay comparisons, tamper rejection, duplicate best prevention, proxy and session controls and a disposable database restore. This does not establish production backup access or disaster recovery time.
- Preserve offline play. Keep collection of new analytics, push, ads and payment offers off by default. Use opt-in, pseudonymous event records without input tapes, device IDs, email, player names or tokens. Before activation approve audience and countries, processor terms and retention.
- The matched exports are recorded below. Pending gates include a real iOS and Android device matrix, signing and store accounts, provider configuration, production recovery evidence, independent sensitive-change review and player validation. No public release is certified here.

## Reference candidate 13

Use `./tools/export-candidate.ps1 -Candidate Reference13 -BuildNumber 13` with a fresh name for each export. Set `ANDROID_SDK_ROOT` to the Unity SDK, then run `python -B tests/candidate.py Builds/Release100/Reference13 --build 13`. The revisioned folders protect previous package outputs. Build 13 matched version 1.0.0 across the WebGL player, debug-certificate ARM64 APK and unsigned Xcode export, including orientation and package ID checks. No physical installation or native iOS archive is implied. These reference artifacts predate the new gameplay and policy gates. Never publish them as a final release.

See [launch market review](LAUNCH-MARKETS.md). No SDK for advertising or payments is enabled.

## First Escape candidate 14

The Home route now starts a guest immediately, with the full instructions available in Settings. The first two floor markers teach the Echo using real recorded movement. This exercise cannot change score. Walk from the starting marker to the first crystal and cast while the second marker is occupied. The hint panel on Pause and Loss leads to the map, checkpoint practice and the recorded guide. Normal campaign offers one checkpoint continue after the third loss. It persists through restart, retains pickups and gives a clear-only star. It cannot submit to a board, earn extra challenge marks or set a personal best.

Client sessions outside loopback keep online features restricted. Previously linked devices retain the deletion path. The server-side controls must be promoted with the client before distribution. Keep build 13 internal. Real handset review, first-time-player comprehension, internationalization, all later roadmap phases and commercial review are outstanding.

Reproduce the Unity checks with a loopback HTTP server at the export root and `python -B tests/runner_web.py <url> chrome --recovery`. Also run two-thumbs, ascent, feedback, offline, route, practice, devices, lines and tune. The device emulation in these tests is distinct from physical validation.

### 11 December evidence

Build 14 passed Chromium checks for recovery, first escape, two thumbs, map and camera, feedback, offline restoration, ten practice rooms, eight layouts, transitions, control tuning and mirrored controls. WebKit passed recovery, transitions and ascent. The third-loss case uses real patrol contacts, switches into practice, returns to the pending choice, continues and reloads the saved attempt. A second loss permits only a restart. The matching verifier passed all ten historical scores and times and the Linux database restore drill.

One default-JIT benchmark measured 12,336 allocated bytes, above the unchanged 8,192-byte limit. An immediate repeat measured zero. Three further runs with tiered recompilation disabled measured zero. The repeatable measurement gate now disables tiering in its test process and prints PASS after checking the ceiling. This does not establish native allocation or power behavior. Retain physical profiling as a release gate.


### Build 14 packages and service qualification

The Android APK, Android test bundle, iOS device archive and web export use game version 1.0.0, build counter 14 on mobile, and the existing mobile application ID. Unity client source is unchanged from `216f2d6`. The subsequent safety branch adds server restrictions, dashboard work and QA. GitHub's [Mac archive job](https://github.com/complexsource/echoheist/actions/runs/48639693430) succeeded. The generated Xcode project was transferred in a collaborator-only draft. The job and its unsigned archive are accessible under the public repository's Actions policy. There was no store upload.

| Artifact | Verification | SHA-256 |
| --- | --- | --- |
| Android test APK | ARM64 IL2CPP, debug certificate, version and signature verified | `0613e7bdc5492a4a540ff7890f5e639f4bf971778aa796ed3778c1518e89c3e4` |
| Android test AAB | Unity bundletool validation, ARM64, manifest and JAR signature verified, debug certificate | `047ac513f729b66667a9e6a25611766b65574e4d4a44c798077bb721ac97fb30` |
| iOS test IPA | iPhoneOS 26.2, ARM64 app and Unity framework, executable permissions and plist verified, unsigned | `925f997f6144d361e8d1d545b8839b119e35406369880587e016761f80c57a82` |
| Fallback server ZIP | Local only. Includes the matched player, dashboard, API and verifier. Tested in an isolated Linux installation | `a885f74472f1ef91826b772748adb186ef47cb7a54013026893b1bd33e03004f` |

Recheck the saved exports with `python -B tests/candidate.py Builds/Release100/FirstEscape14 --build 14` using the Unity Android SDK as `ANDROID_SDK_ROOT`. To reproduce the test bundle on a fresh export, include AndroidBundle in the platforms passed to the candidate exporter. The checker inspects the bundle and unsigned IPA when present. A new export can have different checksums. Keep all test artifacts out of store distribution.

Run `python -B tests/release_gate.py --staging` on a committed tree for the Git deployment and `python -B tests/release_gate.py --package Builds/Release100/FirstEscape14/Hostinger-secured.zip` for the fallback. Both use ports 18772 and 18773 and must run sequentially. Set `ECHO_DASHBOARD_QA=1` with Playwright, installed Chrome and WebKit for the browser tests. No production tokens are used.

Both deployment forms passed replay parity and restore, negative access tests, operator MFA replay rejection, role restrictions, concurrent edit protection, consent withdrawal, blocking, reporting and deletion. The refreshed browser suite observed both operator decisions on Chrome and WebKit and exercised layouts at 1320, 390 and 320 CSS pixels. A prior run closed the browser with an unfinished audit request. The final checks wait for the decision rows and pending routes before teardown. The extended Git suite also passed the independent cloud-save conflict, private ghost, daily, weekly relay, check-in and recovery regression scenarios. These tests use synthetic users and a local proxy. They do not establish working provider sign-in or cross-device recovery in production.

No physical gameplay was recorded for build 14. Windows detected Bluetooth functions for an iPhone and no Android device through ADB. See [qualification and open gates](QUALIFICATION-1.0.md) and the [market review](LAUNCH-MARKETS.md). The live endpoint was still reporting the prior 1.6.0 deployment. Do not treat current-branch restrictions as production controls.

## Campaign candidate 16

11 December 2026. Build 16 supersedes the internal Build 15. Use Build 16 for the next play session. Both are on the 1.0.0 line. The public deployment and Build 14 test install are unchanged.

### Playing the new routes

Each of the ten vaults retains the original gate. Collect every crystal, operate the switches and complete any mandatory violet link. A hidden cache also lights a blue ladder with paired arrows on the other side of the vault. The player can choose either exit. The ordinary route works without a cache. The new route awards the same ascent points and requires the same roof relay. Ten additional ladders allow different rooftop approaches across vaults 2–10. Chrono Core has two. The cache itself remains a scoring objective.

In Skyline Relay, collect the cache near the right side of the middle balcony. Once the eight crystals are collected, return to the starting balcony. Climb the blue ladder and run to the roof beacon. In Molten Vault, clearing the left wing before boarding the lift leaves the player near the new ladder. In Shadow District, collect the leftmost crystal before completing the high link. This keeps the normal gate from activating first.

The palette changes by district. Skidding and braking follow speed and facing changes. Landing compression uses impact speed. Foot and rung cues follow travel. The lift has a moving counterweight and docking lamps. Presses, arcs, lasers, ice, tracker suspicion and previously rewarded patrols have distinct visual cues. The Reactor Depths contract now allows 84 seconds against a 104-second par. That target still needs player data.

### Progression and compatibility

- Today offers three rotating goals, one free swap and 40 credits once two goals are complete. Yesterday's layout and the current daily can be practiced without affecting rewards.
- The visit track counts visits on different UTC days. A missed day no longer removes progress. The Daily Heist prize track and the visit track are separate.
- Offline festival goals pay 40 credits each for three distinct escapes, one clean escape and Echo use in two different vaults in the week. Completing the set earns a style. Six distinct vaults in a four-week season unlock a rotating style. Local and connected claims share reward bits. Offline counts are local game progress, never evidence of a verified leaderboard result.
- The debrief explains clear, clean and time stars, chain length, hits, stuns, cache and point breakdown. Practice, guides and recovery are excluded from the appropriate awards.
- Rules 7 append route indices after existing IDs. Restored rules 6 attempts keep their original ladder access and remain ineligible for new competitive submissions. The original ten input hashes are still checked. The Unity worker cache key includes the loader, data, framework, game code and web shell revision. A changed level or assembly can now replace the cached game when the loader is identical.

### Qualification method

The initial complete shortcut runs uncovered two competing climbs only three units apart in Molten Vault. The revision separates five vaults' ambiguous ladder positions. A grounded grab reaches 63 units, so tests require at least 126 units between a new climb and any vertically overlapping one. Stacked ladders that meet at an end use opposite input directions.

Run `python -B tests/release_gate.py` to replay all ten main guides, difficulty fixtures, complete cache escapes, the 110-day challenge cycle and all ten three-leg weekly permutations. The alternate recordings in `tests/Runner.Tests/escape-routes.txt` go from a fresh spawn to the summit. They must use every new ladder in the vault, collect the cache, charge the relay where required and win cleanly with three stars. The daily recordings must earn the specified 500-point bonus relative to the same inputs in campaign play. A retry may unlock a separate badge but cannot advance the daily prize twice.

For browser upgrades, run `python -B tests/runner_web.py Builds/Release100/Campaign16/EchoWeb chrome --upgrade Builds/Release100/FirstEscape14/EchoWeb` with Playwright and the two exports. Repeat with `CampaignFinal15` as the source to cover an unchanged loader. The harness serves both builds on a disposable loopback origin, checks worker replacement, compares saved position, score, crystals and lives, disconnects, reloads and collects the next crystal. No device credentials are needed.

### Build 16 evidence

The Unity game and mobile exports were built from `dd9eae6`. The hosted browser shell, matching player and verifier archives, and extended replay tests are in `813b4e5`. The browser shell revision was applied to the exported index and static scripts after the Unity build. This keeps the generated engine files unchanged. Earlier Build 15 and Build 14 files are separate.

| Area | Evidence |
| --- | --- |
| Local simulation | All 30 vault and difficulty pairs, 50 mastery objectives, 24 badges, ten original input hashes, all ten full cache routes, 60 individual new ladder traversals across the modes, 110 three-star daily bonus runs and all 30 weekly legs passed. The 180,000-tick randomized loop reported zero managed bytes allocated inside the measured loops. |
| Unity in desktop WebKit | All ten guide scores, guide takeover, no guide reward, Today, practice isolation, visit rewards, hidden exit, receipt, eight landscape layouts and ten screen transitions passed. The blue stripe check found no full-width cyan sweep. |
| Unity in desktop Chrome | Hidden exit, Echo-operated bridge, simultaneous touch, jump release from ladders, Today, feedback and opacity, Web Audio mute, reduced motion, recovery and offline reload passed. Browser tests observe haptic calls only. |
| Web upgrade | Chrome and WebKit restored a saved Build 14 game on Build 16. Chrome also replaced Build 15 with Build 16 despite the identical Unity loader. All three resumed offline and collected the next crystal. |
| Server | Both `--staging` and `--package` passed in disposable Linux environments. Every cache escape returned identical points and milliseconds in C# and the server WebAssembly verifier. It rejected explicit rules 6 submissions. The suites also exercised traditional runs, daily and weekly scoring, replay limits, save conflicts, private ghosts, reporting, deletion, consent, access restrictions, staff roles, dashboard flows in Chrome and WebKit, and isolated database restoration. No live database was used. |

Three short Chrome samples on Windows Intel integrated graphics at 1688 × 780 gave the following drawn-frame intervals. The p95 targets were missed in two samples per mode. These runs are useful for regression comparisons. Measure the installed app on real devices before making any frame pacing, power, latency or thermal claims.

| Mode | Median each run | p95, runs 1 / 2 / 3 | Peak indexed draws per frame |
| --- | --- | --- | --- |
| Normal | 16.7 ms | 18.1 / 22.5 / 17.3 ms | 52 |
| Battery | 33.4 ms | 36.0 / 34.4 / 35.4 ms | 51 |

Use `python -B tests/candidate.py Builds/Release100/Campaign16 --build 16` with the Unity Android SDK in `ANDROID_SDK_ROOT`. Run the two service checks sequentially with `ECHO_DASHBOARD_QA=1` and the Playwright browsers. Use `python -B tests/release_gate.py --staging` and `python -B tests/release_gate.py --package Builds/Release100/Campaign16/Hostinger-16.zip`.

### Build 16 artifacts

The [hosted Mac build](https://github.com/complexsource/echoheist/actions/runs/48728492042) succeeded and the downloaded archive matched the GitHub SHA-256 digest. All three mobile files were checked against their hashes after copying. The Android packages use the debug certificate. The iPhone app requires valid signing before installation.

| File | Validation | SHA-256 |
| --- | --- | --- |
| Android APK | ARM64 IL2CPP, identity and debug signature | `f0f3d77fcdee5a8904e65a5342b2bcda1f8b47dd53c77621bcf95e4ee1ed0e38` |
| Android test bundle | ARM64, manifest, bundletool and debug signature | `43394cd894b46eb5c41a7e8c96489ef6f2731b9551bc097de4ece62a1ac81c74` |
| iPhone IPA | ARM64 executable and Unity framework, iphoneos26.2, unsigned | `e9119ac8711802944ea7f0ec16741adfa4469ff6c9fa90a8baaca64bfb608e84` |
| Server ZIP | Local matched player, verifier, API and dashboard | `3cb2dcd8ca5c71acae5e6174fa426bd6889c7417667f5a4c95691ca4f6263d69` |

No physical Build 16 session has been recorded here. The owner's Build 14 test is separate. The campaign remains on its development branch. No production deployment, account enablement, monetization, release signing, TestFlight submission or store upload was performed. Keep [the qualification gates](QUALIFICATION-1.0.md) open for installed upgrades, real input and haptics, device performance, player comprehension, release services and approvals.

## Performance and player safety candidate 17

11 December 2026. Internal release line 1.0.0. Build 16 remains available for the owner's iPhone session. The client, server and hosted player are at `d3c296a`, including renderer change `dcc57bd`. Later commits on this branch add test coverage and documentation. No changes to campaign rules, save keys, package identifiers or store access were needed.

### Changes for players

- Restarting a vault reuses its terrain. A fresh run still resets hazards, particles and movement. Crystal draws share a mesh and use separate poses. Solid scenery renders ahead of the painted backdrop, while replay characters retain blending.
- On an isolated server, Crew → Account → Privacy has separate choices for verified scores and friends. Both start off. A player can report a name, replay, unwanted contact or other conduct, block a player or reverse a block. Unblocking does not recreate a friendship.
- Signing out other devices cancels unused device links while preserving the current session. Withdrawing sharing hides rankings, removes invitations and links and retains the save. Existing sessions can still withdraw, sign out other devices and delete the account in restricted mode.
- Concurrent edits show a comparison of stars, credits and clears. Saving over another revision requires a new decision. A restored profile keeps local controls and the in-progress checkpoint. Account changes clear queued recordings from the previous player. A restricted sync keeps local progress.
- Real sign-in and social play remain closed to the public. The local integration bridge is test code. It is excluded from the deployment ZIP.

### Qualification

| Check | Result |
| --- | --- |
| Gameplay and replay | The committed hosting tree and exact deployment ZIP each passed the release gate. Ten historical input streams matched their reference hashes. All ten alternate escapes matched server scores and times. All 30 difficulty pairs, 50 goals, 24 achievements, 110 bonus clears and 30 weekly legs passed. The simulation reported zero managed bytes allocated across 180,000 randomized ticks. |
| Unity on mobile-sized browsers | Chrome and WebKit covered alternate routes, the Echo bridge, daily and weekly activities, recovery, the lobby and offline reload. WebKit covered eight layouts. Two-thumb input used Chromium touch events and synthetic canvas contacts in WebKit. Chrome also matched all ten guide scores and exercised audio, control opacity and haptic dispatch. |
| Build 16 upgrade | Chrome and WebKit updated the service worker, restored the checkpoint, reopened offline and collected the next crystal. Retain separate installed-app checks for iOS and Android. |
| Two devices | Chrome and WebKit each covered opt-in, friend invitation and acceptance, report, block and unblock, remote sign-out, withdrawal, save retention, verified ghost challenge, offline claim, reconnect, account linking, a second browser and conflicting saves. In both engines a second cloud edit during confirmation forced a fresh comparison. The subsequent explicit device choice sent the newer revision and retained the original device balance. |
| Server and operations | Isolated Node 24 and MariaDB, with a one-CPU, 1 GiB app container. The Git checkout and deployment ZIP passed HTTPS and host controls, session checks, replay rejection, deletion, review, staff role boundaries, MFA replay protection, restricted access, dashboard tests in Chrome and WebKit and a disposable database restore. The npm production dependency audit reported zero known vulnerabilities on the test date. |
| Contention | Two writers at the same save revision and two sharing edits each yielded one success and one conflict. One device redemption succeeded, four simultaneous check-ins counted once and seven blocks paged correctly. Across 128 local reads by eight clients, p50 was 30.9 ms, p95 51.9 ms and maximum 60.8 ms. This is a small local measurement. Production network, peak load, backup custody and regional recovery remain open. |

### Reproduction

Run the service checks sequentially with Docker Desktop, Playwright, Chrome, WebKit, the Unity Android SDK and the same test environment as Build 16. See [isolated player checks](../hosting/README.md#isolated-player-tests) for the additional client and contention suites.

```powershell
$env:ECHO_DASHBOARD_QA = '1'
$dir = 'Builds/Release100/Safety17'
python -B tests/release_gate.py --staging
python -B tests/release_gate.py --package "$dir/Hostinger-17.zip"
python -B tests/candidate.py $dir --build 17 --internal-set --deployment "$dir/Hostinger-17.zip"
```

The internal check requires the IPA and both Android artifacts. It compares certificate fingerprints, validates the package identities and checks the exact player and verifier packs against the deployment. The only permitted change to the exported WASM is a same-length editor path redaction. The negative test rejected the Build 16 export paired with the Build 17 deployment. This does not authorize store publication.

### Rendering and frame timing

The same desktop ran six benchmark passes sequentially in Chrome at 1688 × 780 with Intel graphics. The order was 16, 17, 17, 16, 16, 17. Each run included six actions per mode followed by a sound and mute check. Use `--bench` with each web export to repeat. Timings below measure the intervals between WebGL frames and counts cover indexed draws. They do not measure battery use, native GPU duration or real touch latency.

| Build and mode | Mean draws | Peak draws | Median frame | Three p95 results |
| --- | ---: | ---: | ---: | --- |
| 16 normal | 47.91 | 52 | 16.7 ms | 17.1 / 17.4 / 17.5 ms |
| 17 normal | 40.91 | 45 | 16.7 ms | 17.3 / 17.2 / 17.1 ms |
| 16 saver | 47.11 | 51 | 33.4 ms | 48.1 / 35.0 / 34.2 ms |
| 17 saver | 40.15 | 44 | 33.4 ms | 37.8 / 37.0 / 34.0 ms |

Mean submissions fell by 14.6% in normal mode and 14.8% in saver mode. The normal-mode p95 stayed below 18 ms. Saver missed 35 ms in two out of three runs. Other exploratory runs had variable timing as well. Do not sign off the battery target without real-device measurements. Record device thermals, sustained pacing and battery use on phones before release.

### Repeated vaults

Run `python -B tests/runner_web.py http://127.0.0.1:18787/ chrome --soak` with the new player served from that loopback address. The script opens and restarts all ten practice vaults three times. It measures the interval between tapping Restart and the game reporting an active run with reset state. Median was 66 ms and the maximum was 93 ms on the desktop.

The initial handle counts varied because the runtime released groups of resources after delays. A fixed-time comparison also saw handles left over. The final test follows the lifetime of individual WebGL buffers allocated during the middle rotation. Of the 368 still allocated at the end of that pass, 359 were deleted by the final check and all nine remaining buffers received new data after the pass. Texture, renderbuffer, framebuffer and program counts matched the first warm pass. This covers the measured WebGL resources only. Native memory, thermals and long sessions still need device evidence.

### Internal artifacts

[Hosted Mac run 48734797683](https://github.com/complexsource/echoheist/actions/runs/48734797683) compiled the device archive. The input digest, workflow revision and returned archive digest were checked. Local verification covered the ARM64 Unity framework and app, iOS SDK 26.2, Android ARM64 IL2CPP, bundletool validation, certificate match and release identity. The Desktop folder is separate from Build 16. The APK and AAB are debug-signed and the IPA requires signing before installation.

| File | SHA-256 |
| --- | --- |
| Android APK | `18fef9e5834a7f1a3b6ff61fe83e2524078d8c9eb8e94d4a95314796e15e517b` |
| Android test bundle | `f5e4565ac9779af0250e6afa4482c6844a992a26ef720b989066d9d45eec3283` |
| iPhone IPA | `add1145221e3356fd7e071c9efb11367988b423a40f266ab671c6e05fc0e44e5` |
| Server ZIP | `2f28e589d628456880785f5a2c7cc6f63fe417c3a958f74688ae0898e6f85bc5` |

There is no physical Build 17 result from this run. The owner is testing Build 16. No merge into main, public deployment, release signing, store upload or TestFlight submission was performed. The [qualification gates](QUALIFICATION-1.0.md) remain open. Before activating accounts, complete the age, guardian, provider, recovery and support work and approve the privacy review. Advertising and purchases stay disabled.
