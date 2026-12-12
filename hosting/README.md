# Echo Heist hosting

The hosted game, API and operator dashboard share one Express process and one MariaDB database. The existing Unity project still supplies the Android, iOS and browser players. The server runs the game's C# verifier through WebAssembly. The older .NET and SQLite service can still run separately.

## Hosted 1.0.0 guest release

Keep account and social tests isolated until the documented release gates pass. Public hosts serve the offline campaign and deny account creation, sign-in, cloud play, sharing and events. An established session can still read and withdraw its sharing decisions, revoke other sessions or delete its account. Existing recovery codes can withdraw sharing at `/delete-account/withdraw` and delete at `/delete-account/`. Both forms require a same-origin confirmation. An expired code or lost session needs a verified support route before launch. Keep test account traffic on loopback or the isolated test harness. Do not enable `ECHO_ISOLATED_TEST` on any deployed host.

Public access stays restricted regardless of a claimed age or country, provider configuration or a dashboard edit. The service supports signed adult eligibility decisions. No provider has been contracted or approved for live use. Market choices and the adult-only online threshold are a request for review. They cannot activate stores, advertising or payments. The 13+ intended audience for guest play is separate from this threshold.

Authenticated synthetic clients read `GET /api/privacy` and submit both booleans, returned revision and notice via `PUT /api/privacy`. Rankings and friend sharing start off. Both players must agree to sharing before a friend link or challenge. Withdrawing removes invitations and relationships. `DELETE /api/privacy` withdraws both without removing progress. The server keeps a per-account version history until deletion. This does not constitute age verification, legal consent to process a minor's data, advertising consent, or a guardian service. In the Unity client, open Crew, Account, Privacy. The two switches are separate. Tap a player's name to report or block them. Opening Blocked Players lists four identifiers at a time. Unblocking never restores a relationship. Accessibility and real-device review remain open.

`DELETE /api/sessions/others` retains the calling session and cancels pending device links. This does not rotate a separate recovery code. Two saves based on one revision cannot both replace it. The player can compare stars, credits and clears before explicitly choosing which copy to keep. A downloaded profile preserves the local controls, settings and current checkpoint.

### Enabling a reviewed online market

**Player registration (Build 23).** A player aged 13 or over can register with a full name, a unique username and their self-declared age in years. Registered guests have a permanent player ID, a private device credential and a session limited to solo saves. The server accepts retries from the same device and enforces case-insensitive username uniqueness in MariaDB. Google uses the system browser, PKCE, a verified ID token and a single-use return ticket bound to a private device verifier. The web player returns to the configured game origin. Native apps accept the registered Echo Heist URL scheme. A verified Google email is required. Missing names and usernames are completed in the game. A guest upgrade retains its player ID and revokes former guest sessions. A conflicting Google identity leaves both profiles intact. Full names, ages and email are encrypted. Existing profiles from the previous date-of-birth flow remain readable.

Private QA uses a disposable MariaDB database and synthetic, signed Google identities. Run both the service regression suite and the compiled player journey with Chromium and WebKit. Public social, competition and commerce settings are independent of private solo registration.

An approved deployment requires `ECHO_PROFILE_REGISTRATION=reviewed`, `ECHO_PROFILE_KEY` (a private 32-byte key encoded as 64 hex digits), and the existing Google OAuth configuration for Google sign-in. The registration switch applies to the deployment's whole audience. CXSOURCE has not cleared the public audience for these fields. Leave collection off on the public hosting environment. Keep the encryption key in private hosting settings and a backed-up secret store. Preserve it across deployments and database restores. Changing it requires decrypting and re-encrypting the existing records. Public username reservations and the encrypted details are removed when a registered guest or Google account is deleted. Account eligibility, event participation and sharing use their separate existing controls.

**Guest play and Google backup.** Build 21 asks for the local age group before starting the game, including on an upgraded installation. Players aged 13 and older can play the complete solo campaign offline. The group is stored separately from player profiles and cloud saves. No Kai SDK, key or provider call is involved.

For an audience approved for private Google sign-in and save storage, use the configured Google web OAuth client and set `ECHO_GOOGLE_PRIVATE_SAVES=1`. Leave it unset on a deployment awaiting that review. Keep the existing `/callback/Google` redirect registration. Build 23 returns the player to the initiating game automatically. Older clients support entering a single-use code. Players choose which save to keep when their local and cloud copies have independent changes. Private Google sessions allow account access and solo save backup. Public rankings, invitations and sharing require separate permissions. Game entry and registration use self-declared age. Adult status and region require separate verification where applicable.

The live default is guest play. Admin MFA grants staff access only. It grants no player eligibility. Leave the following variables absent on production until [market review](../docs/LAUNCH-MARKETS.md), provider contracts, retention rules, deletion and recovery drills, and a named security operator have been approved.

* Configure the verifier adapter with a bare HTTPS origin in `ECHO_AGE_ISSUER` and base64-encoded public PEM in `ECHO_AGE_PUBLIC_KEY_B64`. The RSA key must be at least 2048 bits. The signer keeps its private key outside Echo Heist. Set `ECHO_ELIGIBILITY_RELEASE` to `adults-v1` only for an approved rollout.
* Use comma-separated country codes in `ECHO_APPROVED_MARKETS`. Social and events have separate allowlists in `ECHO_SOCIAL_MARKETS` and `ECHO_EVENT_MARKETS`. Initial candidates are IN, US, GB, CA and AU. Add reviewed two-letter territories to `ECHO_EXTRA_MARKETS` before requesting them. An operator must then select markets and save a reason under Launch policy. The stricter global and country limits apply. A policy revision invalidates earlier grants. Ads and purchases remain locked.
* Crew checks eligibility only on request or for an existing session. The device generates a random verifier and opens `/access` with its SHA-256 challenge. The user chooses a market and accepts the notices. A ten-minute browser cookie and nonce bind the redirect to the verifier's `/verify` route. The adapter must independently confirm country, age and eligibility. A dropdown selection or date typed into the client is insufficient.
* The adapter posts a signed assertion to `/api/access/decision` using RS256, the configured issuer, API origin as audience, subject, unique JWT ID, issued time and expiration within two minutes. A verify decision includes nonce, country, minimum_age, verified and adult. A revoke decision invalidates grants and withdraws sharing. See the isolated signing fixture in `tests/access.mjs`. No birth date, ID image or reusable identity token belongs in a URL or game storage. The selected vendor will need an adapter and end-to-end review.
* On success the browser returns to `/access/return` and shows a single-use ticket for up to three minutes. Only the initiating device can redeem it. The grant lasts up to 30 days. The underlying session lasts up to 180 days for privacy actions. The service rechecks grants on protected requests and requires a current eligible grant for peers appearing in rankings, friends, challenges and replays.
* Email linking uses a stable independent 32-byte random value as 64 hex characters in `ECHO_EMAIL_SECRET`. Back it up privately. Changing it without migration breaks email matching. Each one-use, session-bound code expires in ten minutes. See [Google Workspace setup](#google-workspace-setup) for Gmail. Legacy installations with `ECHO_EMAIL_PROVIDER` unset or set to `hostinger` use TLS on smtp.hostinger.com port 465 with `ECHO_SMTP_USER=echoheist@cxsource.tech` and `ECHO_SMTP_PASSWORD` for that Hostinger mailbox only.
* To pause, disable accounts, sharing and events in Launch policy. To retire a market remove its environment approval and redeploy. Verify `/api/access/status`, privacy withdrawal and account deletion. Never clear the operator list to pause player services.

### Google Workspace setup

Use the authorized business account and an approved browser and device. Keep test credentials in the test environment and follow the Workspace administrator's access policy.

1. In Google Admin, open **Directory → Users**. Search for `echoheist@cxsource.tech` and check the primary address and alternate emails. If it is an alias, the owner must have it configured and verified as a Gmail sending address. A group needs a separately authorized sender. Check SPF for all legitimate sending services in a single record and check the actual DKIM selector in **Apps → Google Workspace → Gmail → Authenticate email**.
2. For player login, use Google Auth Platform in the game project. Configure an External test audience, the Echo Heist brand and an authorized test account. Under Clients create a **Web application**. Use the exact redirect `https://apiechoheist.cxsource.tech/callback/Google` for production. Register the corresponding test origin and path in a separate test client. Use `GOOGLE_CLIENT_ID` and `GOOGLE_CLIENT_SECRET`. This flow requests only `openid`.
3. For mail, create or select **Echo Heist Mail** and enable **Gmail API**. If the project picker shows only **No organization**, use that selection for the pilot. In Google Auth Platform choose **External**, keep the publishing status at **Testing**, and add only `echoheist@cxsource.tech` under **Audience → Test users**. An organization-owned project can use **Internal** when approved by its administrator. Under **Data Access**, add only `https://www.googleapis.com/auth/gmail.send`. Under **Clients**, create a **Desktop app** client named **Echo Heist Mail Sender**. Save its JSON privately outside this checkout. If Workspace denies consent, ask its administrator to review that specific client. Google's refresh token for an External app in Testing with Gmail send access expires after seven days. Complete the production OAuth setup before relying on email for player recovery. [Google audience settings](https://support.google.com/cloud/answer/15544987?hl=en) · [Refresh token expiration](https://developers.google.com/identity/protocols/oauth2#expiration)
4. On a private approved workstation, from the repository root, install the helper dependency with `python -m pip install --only-binary=:all: --target Builds/GmailSetup/lib google-auth-oauthlib==1.5.0`. Run `python -B tools/gmail_enroll.py`. This opens a local setup window. Only select first setup if no email secret exists. Select the sender JSON. Copy the private Google consent link from the helper into the approved browser on the same computer. Sign in as the authorized sender and approve only sending email. The helper does not start another browser or send a message. A loopback callback with PKCE receives the response. No live email is sent by the helper.
5. Keep the returned values private. Store `ECHO_EMAIL_PROVIDER=gmail`, `ECHO_GMAIL_CLIENT_ID`, `ECHO_GMAIL_CLIENT_SECRET`, `ECHO_GMAIL_REFRESH_TOKEN` and the stable `ECHO_EMAIL_SECRET` in the test server's secret settings. Never commit or share the JSON, tokens or screenshots. Close the helper. Keep private backups and avoid shared clipboard history. Gmail failures never trigger an SMTP fallback. The service rejects grants with additional scopes.
6. A security operator signed in with MFA can open **Overview → Gmail delivery test** and send a single reference from the configured mailbox to itself. The result survives refresh and redeployment. Gmail acceptance is recorded separately from inbox receipt. After a definite rejection, fix the settings and use the explicit retry. An uncertain send is never retried. This tool works while player access is closed.
7. Before activation, verify the actual From address, SPF/DKIM alignment, consent, failed delivery handling, single-use expiry, recovery and revocation with authorized test accounts. A successful simulation does not validate a real mailbox. Keep public admission paused until the separate eligibility and market checks pass.

Run `node --test hosting/tests/gmail.mjs` and `python -B tests/gmail_enroll_test.py` for offline checks. Run `python -B tests/release_gate.py --staging` for simulated provider callbacks, linked mail delivery, rejected-code cleanup and recovery using disposable MariaDB.

To test the actual Unity email screens, set `ECHO_PLAYER_ENGINES` to `chrome webkit` and run `python -B hosting/tests/linux.py --repo --email-player`. Each browser links an email, restores the same account and save on a second browser profile, and reopens the game. A disposable mailbox captures the sign-in code inside the test container. This requires the same Playwright environment as the player tests below.

### Isolated player tests

Use Docker Desktop and a Python environment with Playwright, Chrome and WebKit. Run these commands from the repository root one at a time. These commands build the committed hosting tree. Replace `--repo` with `--package <zip>` to test a matching prebuilt archive. The runner creates and discards its own Node and MariaDB containers and binds only to loopback. Leave ports 18772 and 18773 free.

```powershell
$env:ECHO_PLAYER_ENGINES = 'chrome webkit'
python -B hosting/tests/linux.py --repo --player-only
python -B hosting/tests/linux.py --repo --upgrade-db --contention-only
python -B tests/public_access_web.py
```

The first test drives Unity through private defaults, reporting, blocking, withdrawal, ghost racing and two save devices. The second creates a legacy player table with a different collation from the server, repeats initialization, races simultaneous updates and checks eight local clients. Its timing is a regression check on a local service. Measure the launch region and network separately.

## Staff access

For first-time owner enrollment on a private Windows desktop run `python -B tools/admin-enroll.py` from the repository root after installing the pinned QR library with the phone launcher. Scan the QR directly and verify the authenticator locally. Save the new key in a password manager and store the one-time recovery codes separately. A recovery code replaces the second factor once and closes the operator's other sessions. Re-enroll after losing the phone. Never share the QR or screenshot the setup window. The tool does not write credentials to disk.

Paste the complete private configuration into the Hostinger environment value for `ECHO_OPERATORS`. This includes an authentication secret. Keep it out of Git, logs and chat. Use a private computer without clipboard sync or shared clipboard history. This initial setup is for an installation with no named operators. Preserve existing entries when adding additional staff. Save, redeploy and sign in with the new key and a fresh authenticator code. Verify the owner roles and sign-in history. A malformed list disables admin access without taking down the game. Restore the preceding private configuration from hPanel if needed. On public hosts the old key no longer works, even if the named list is missing. GET /admin/data/login exposes only the required sign-in method. Keep release approval and eligibility settings separate from administrator enrollment.

Named operators are required in production. Set `ECHO_OPERATORS` privately as a JSON array with one object per person. Supply `id` (3–32 lowercase letters, digits, hyphen or underscore), `digest` (uppercase SHA-256 hex of an independent high-entropy key of at least 32 characters), `totpHex` (20 random bytes in hex) and `roles` (list). Enroll the corresponding raw seed through a private authenticator workflow. Use SHA-1 TOTP with 6 digits and a 30-second step. Never paste operator configuration into chat or Git. Apply changes by restarting the service. A changed credential, role list or removed account invalidates the previous session. Sessions expire after four hours and TOTP steps cannot be reused.

All staff can view aggregate overview and rankings. Support can read the player directory. Moderator can also review reports, change ranking visibility and read its activity log. Publisher can edit launch requests. Security can do both. Use the smallest role set. Operator IDs, reasons and timestamps are recorded. Historical visibility decisions without an operator are labelled Legacy. A privileged database user can still edit the database. Independent audit storage, dual approvals, operational training and a recovery drill remain release gates.

## On this Windows PC

Start Docker Desktop and double-click **Start Dashboard.cmd**. Open [the game](http://127.0.0.1:18770/) or [the dashboard](http://127.0.0.1:18770/admin/). The local access key is in `%LOCALAPPDATA%\EchoHeist\local-dashboard-key.txt`. Keep this file private. Sign out when finished. The figures come from the separate development database and include test players. The listener is restricted to this PC.

The local test environment provides APIs for guest accounts, recovery and device codes, one-time daily check-ins, cloud saves, optional linked identities, friends, ghost challenges and verified rankings. Only use the same origin when comparing sessions. Local browser storage, the old SQLite database, and the new MariaDB database are separate. A previously installed game does not automatically switch its server or upload its progress.

The admin view shows check-ins indirectly through last activity, recent record-setting players, a level breakdown, active challenges, friendships and the current daily and weekly choices. A record is a personal best in a category. It does not count every play attempt. Activity timestamps update at most every five minutes. A moderator can hide or restore rankings and ghosts by player ID. Each change requires a reason and creates an audit entry. Hiding a player preserves their saves and account. Avoid personal information in the reason.

## Echo Heist production addresses

The repository is [complexsource/echoheist](https://github.com/complexsource/echoheist). Hostinger builds the `hosting` directory from `main` with Node 24, `npm run build` and `server.js`. Both public names point to one app and one existing MySQL database. Keep the original tables, database credentials, admin keys and platform application ID. No database import is part of a hostname change.

| Purpose | URL |
| --- | --- |
| Game and public links | https://echoheist.cxsource.tech/ |
| Operator dashboard | https://echoheist.cxsource.tech/admin/ |
| API base | https://apiechoheist.cxsource.tech/api/ |
| Health | https://apiechoheist.cxsource.tech/health |
| Google callback | https://apiechoheist.cxsource.tech/callback/Google |
| Apple callback | https://apiechoheist.cxsource.tech/callback/Apple |

Set `ECHO_ORIGIN=https://echoheist.cxsource.tech` in the private hosting environment. Enable provider sign-in only after registering the callback URLs with the providers and validating credentials. The API accepts the game origin for player requests, including authorized saves with conditional writes. Admin access stays same-origin. Staging and local servers do not gain these public hosts.

Hostinger uses the game address as the primary domain and the API as a parked domain. The earlier hostname and its www variant have been retired. Keep the existing database and native account storage keys. On startup, new player references inherit the restored player ID collation. The dashboard separates verified records for the active rules from records saved under earlier rules. No scores are converted or removed by the upgrade. See [deployment and save continuity](../docs/DEPLOYMENT-MIGRATION.md).

Use `python -B hosting/tests/origins.py` for read-only checks of the game, API and allowed origins. To roll back a deployment, select the previous successful revision in Hostinger and keep DNS, certificates and the existing database in place. Use a revision that supports the current game and API addresses.

## GitHub deployment

Hostinger should import the existing `complexsource/echoheist` repository directly from GitHub. Select the `main` branch, the `hosting` project directory, Express, Node.js 24, npm, build command `npm run build`, and entry file `server.js`. Enable automatic deployments on push. This serves the game at the root of the new subdomain. Keep credentials in hPanel environment variables. Do not put credentials in Git or the Unity client.

Server code and dashboard changes take effect on a successful deployment. For changes to Unity gameplay, C# rules or the browser launcher, first export a fresh matching WebGL player, then run the following from the repository root. Commit the updated files in `hosting/release` alongside the source. The two ZIPs contain the player and server-side WebAssembly runtime only. Hostinger does not need a Unity license or .NET SDK. The build checks both SHA-256 values and, when the full repository is present, compares the C# rules sources too.

```powershell
python -B hosting/package.py --web Builds/Hosting17/Web --sync
npm --prefix hosting run build
```

The packager puts the same content key on the JavaScript and CSS URLs in each export. A change to HTML, controls, styles, manifest or worker produces a new key automatically. Keep the packaged player and launcher sources together. The build rejects mismatched shell files when the entire repository is available. The installation uses a new offline cache and never clears Unity saves. Players should reopen their home-screen shortcut while online to update. Do not ask them to clear Safari or Chrome storage.

Run `python -B tests/player_upgrade.py` with Playwright and the full Git history to upgrade saved games from three previous releases on a loopback server. Each game must resume at the same checkpoint offline. After the build and push, run `python -B hosting/tests/live.py --match-release --wait` from the same checkout. It allows up to twenty minutes for the host to roll out, compares server and browser fingerprints at `/release.json` on both hosts, then checks the live HTML and versioned assets. The runtime file list covers shipped server modules and the built dashboard.

If an export lands in another directory, pass its actual path to `--web`. Use `python -B hosting/tests/linux.py --repo` to verify a committed release on a clean Node 24 Linux container. Run this before pushing a release. Check the live app with `python -B hosting/tests/live.py` once DNS and TLS are active. Rolling back through the deployment panel leaves the database untouched.

## Rebuild a fallback deployment package

Use Node.js 24, the .NET 11 SDK, Python 3 and an exported Unity WebGL build. The package builder takes the game resources from the export and the web shell from `web/runner`. Keep the export and source on the same revision. Build from the repository root.

```powershell
npm --prefix hosting ci --ignore-scripts
python -B hosting/package.py --web Builds/Hosting17/Web
```

The builder compiles the React dashboard and shared C# verification code. It writes `Builds/Hosting17/EchoHeist-Hostinger.zip` with the production dependency lock. There are no credentials, local databases, tests, admin keys or development servers in this archive. Do not upload the project directory or the Builds directory.

## Hostinger deployment

See Hostinger's [Node.js app setup](https://www.hostinger.com/support/how-to-deploy-a-nodejs-website-in-hostinger/) and [environment variable guide](https://www.hostinger.com/support/how-to-add-environment-variables-during-node-js-application-deployment/). The app expects the hosting proxy to pass the original Host and X-Forwarded-Proto headers. Set up HTTPS before testing browser or native accounts.

1. Use a dedicated Node.js website on the existing plan for `echoheist.cxsource.tech`. Preserve the root domain and its files. Use a separate empty MySQL database and its own database user. Check the full prefixed names in hPanel. Keep database access local to the hosting account.
2. Prepare the private variables below outside the repository. For a new deployment follow Staff access above. Preserve the existing operator list during routine updates. Never put enrollment data in a ZIP, build or pull request.
3. Use the GitHub configuration above. If deploying a prebuilt ZIP for recovery, use the root of that archive, entry `server.js`, start command `npm start` and no build step. Import the private environment file into the **environment variables** panel. Keep that file outside the uploaded site and ZIP. Hostinger supplies PORT. Confirm the correct hostname, HTTPS and HTTP-to-HTTPS redirect before sign-in.
4. Verify `/health` reports Echo Heist 1.0.0 with rules 7. Check the guest campaign, restricted account screen, privacy forms and protected staff sign-in. Run cloud saves and replay submissions only in the disposable integration environment. Unauthenticated `/admin/data/overview` must return 401. Verify static paths cannot serve credentials. Confirm the platform supplies the client IP via a trusted reverse proxy before opening public registration.
5. Back up the database before updates. Test restoration on a separate database. Roll back code via the previous deployment if needed. A code rollback does not restore data. Use the hosting panel's database export and backup tools for that.

| Variable | Value |
|---|---|
| ECHO_ORIGIN | https://echoheist.cxsource.tech |
| NODE_ENV | production |
| DB_HOST | 127.0.0.1 for a local hosting database, or the hostname provided by hPanel |
| DB_PORT | 3306 unless hPanel specifies another port |
| DB_NAME, DB_USER, DB_PASSWORD | Dedicated database details from hPanel |
| ECHO_OPERATORS | Required for the public dashboard. Use the private enrollment tool above. |
| ADMIN_KEY_HASH | Accepted only on loopback or the isolated test origin. |
| PROXY_HOPS | Defaults to 1. Match the verified proxy chain. |
| DB_TLS | Set to 1 for a remote TLS database with a trusted certificate. |

Apple and Google sign-in stay locked on public hosts. Test credentials in isolation only. Use GOOGLE_CLIENT_ID and GOOGLE_CLIENT_SECRET with `https://apiechoheist.cxsource.tech/callback/Google`, or APPLE_CLIENT_ID and APPLE_CLIENT_SECRET with `https://apiechoheist.cxsource.tech/callback/Apple`. Register exact HTTPS redirect URLs at the provider. Rotate Apple's signed client secret before expiry. Test real account linking and recovery before enabling these providers for players. No third-party secrets are needed for guest play.

## Native builds

Set `$env:ECHO_HOSTED='1'` for the build process and run `./tools/build-echo.ps1 Android` or `./tools/build-echo.ps1 iOS`. These builds share links to https://echoheist.cxsource.tech and use https://apiechoheist.cxsource.tech for API requests. Clear the variable when finished. Ordinary builds retain their existing configuration. The WebGL client uses the same-origin hub marker and keeps the static offline fallback. The Android development APK uses debug signing. The iOS export still needs macOS/Xcode and signing before it can run on a phone. Do not distribute these candidates until the live server is reachable.

## Import and validation

For a **fresh private target only**, run `node --env-file="<private env file>" hosting/import.mjs "<path to echo.db>" --check`. This verifies integrity and row counts and rolls back inserted rows. It creates missing tables. Use `--apply` only with an authorized migration and a backup, with the old writer stopped. The import carries hashed sessions and codes, so protect it like production data. It refuses nonempty player databases. It does not transfer device-local browser or Unity saves.

Run the API suite only against a test instance. Set ECHO_TEST_URL to the local base URL with trailing slash and ECHO_TEST_TAPES to the directory with 1.tape through 10.tape. Run `python -B tests/hub_test.py`, `node hosting/tests/concurrency.mjs`, and `python -B hosting/tests/dashboard.py` with Playwright and its browsers available. The last two expect this PC's loopback configuration and Builds/Link16 fixture files. The Linux smoke test `python -B hosting/tests/linux.py` uses temporary containers, a fresh database and the exact upload ZIP. It does not contact Hostinger.
