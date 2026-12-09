# Playtest client releases

Windows, macOS, and Linux players for the one shared public dev server. The client defaults to the Cloudflare tunnel:

| Name | Host | Port |
| --- | --- | --- |
| Landing (HTTP) | `fineage.evpoint.by` | 443 |
| Login (TCP) | `login.fineage.evpoint.by` | 2106 |
| Game (TCP) | `game.fineage.evpoint.by` | 7777 |

`FINEAGE_PUBLIC_HOST` is the landing name. It does not replace the login or game hosts. Secrets and `workflow_dispatch` inputs override any of the three.

PR CI (`.github/workflows/build-and-test.yml`) does not run Unity. The release workflow is `.github/workflows/release-clients.yml`.

## Where the client connects

Login is the serialized `_serverIp` / `_serverPort` on `LoginClient` in `l2-unity/Assets/Resources/Prefab/Networking.prefab` (`login.fineage.evpoint.by:2106`). The game address is whatever the login server puts in ServerList (`ServerSelectWindow` copies that IP and port onto `GameClient`). `AsynchronousClient` then dials TCP.

`PlaytestEndpointRuntime` runs at the start of `Connect()`:

- Login dials `login.fineage.evpoint.by:2106` unless `loginHost` / `FINEAGE_LOGIN_HOST` overrides it.
- Game host replaces the ServerList address (`game.fineage.evpoint.by`), so a LAN IP in the server list does not win.
- Game port is **7777** unless `gamePort` / `FINEAGE_GAME_PORT` overrides it.

`FineageWireConfig.ZoneHost` is the resolved game host after ServerList (typically `game.fineage.evpoint.by`).

The socket accepts a DNS name, not only a dotted IP. IPv4 is preferred. The client opens a normal TCP connection to the login host on 2106 and the game host on 7777. `fineage.evpoint.by` is HTTP for the landing page and is not a game socket. Each TCP name has to resolve and accept TCP on that port. A tunnel route that only answers through `cloudflared access tcp` is not a socket this client can dial.

## Config file

```json
{
  "host": "fineage.evpoint.by",
  "loginHost": "login.fineage.evpoint.by",
  "gameHost": "game.fineage.evpoint.by",
  "loginPort": 2106,
  "gamePort": 7777
}
```

`host` is the landing hostname. `loginHost` and `gameHost` are what the sockets dial. The same JSON is committed in:

- `l2-unity/Assets/StreamingAssets/fineage-endpoint.json` (shipped, editable in the player)
- `l2-unity/Assets/Resources/FineagePlaytest.json` (baked fallback)

`scripts/bake-playtest-endpoint.py` rewrites both before a release build. Empty environment variables keep these defaults. A set variable replaces that one field. The bake refuses to write either file when a host contains `127.0.0.1` or `localhost`, when the login port is `9106`, or when the game port is `9777`. Those values are the local Fineage-Backend, not the public playtest.

## Override order

Highest priority first. An empty field does not clear a lower layer.

1. Command line: `-fineageHost` / `--fineage-host` (landing only), `-fineageLoginHost`, `-fineageGameHost`, `-fineageLoginPort`, `-fineageGamePort` (space or `=`).
2. `fineage-endpoint.json` in Unity's `persistentDataPath` (survives updates). For company `DefaultCompany` and product `L2-Unity`:
   - Windows: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\L2-Unity\fineage-endpoint.json`
   - macOS: `~/Library/Application Support/DefaultCompany/L2-Unity/fineage-endpoint.json`
   - Linux: `~/.config/unity3d/DefaultCompany/L2-Unity/fineage-endpoint.json`
3. `fineage-endpoint.json` next to the executable (Windows/Linux), or next to `Fineage.app` (macOS). Also checked in the folder that contains `Fineage_Data`.
4. Environment: `FINEAGE_PUBLIC_HOST`, `FINEAGE_LOGIN_HOST`, `FINEAGE_GAME_HOST`, `FINEAGE_LOGIN_PORT`, `FINEAGE_GAME_PORT`.
5. `StreamingAssets/fineage-endpoint.json` inside the build.
6. Resources asset `FineagePlaytest`.

Loopback / `localhost` hosts are ignored by the client (`GameManager` falls back to the public RP defaults). A release player has no local-backend mode: `FineageServerProfile.LocalOverridesAllowed` is false without `FINEAGE_LOCAL_CAPABLE`, so the remote tunnel always wins there. The local environment exists for the Editor and the dev Mac player (Fineage → Build Dev Mac; `FINEAGE_BACKEND=local`, see [NET_PROTOCOL.md](NET_PROTOCOL.md)).

A one-off public host:

```bash
FINEAGE_LOGIN_HOST=login.example FINEAGE_GAME_HOST=game.example python3 scripts/bake-playtest-endpoint.py
```

Revert a local bake with `git checkout -- l2-unity/Assets/StreamingAssets/fineage-endpoint.json l2-unity/Assets/Resources/FineagePlaytest.json`.

## GitHub Actions

| Trigger | Result |
| --- | --- |
| Push to `main` | Build Windows + macOS in parallel, then publish `playtest-<version>` from whatever built. A complete pair is `latest`; a missing platform makes it a prerelease, keeps it off `latest`, names the platform in the title, and fails the run so the gap stays visible. |
| Tag `v*` | Build Windows + macOS in parallel. Full release on that tag after both finish. `releases/latest` points here. |
| `workflow_dispatch` | Build the selected ref. Release is on unless `create_release` is false. `mode=r2-check` and `mode=r2-seed` do not build at all (see the R2 section). |

Stable tags `vX.Y.Z` use that version. Pushes to `main` mint the next `playtest-X.Y.Z` (patch++ from the newest clean playtest tag, or `0.1.0` if none). Junk `playtest-0.0.0-<sha>` tags are ignored. Unity's bundle version is the numeric `major.minor.patch` only. `version.json` keeps the full version, commit, host, ports, and asset names. `CHANGELOG.md` lists up to 100 commits since the previous tag.

Each zip has the player plus those two files at the top. The same two files are separate release assets. Workflow artifacts are kept for 90 days even if the GitHub Release step is skipped.

Both platforms build through `.github/workflows/release-client-platform.yml`, the single build body. Each has a runner retry that reruns the same body on a fresh machine, because the two failures seen in practice kill a job outright: macOS arm64 is occasionally never acquired (`The job was not acquired by Runner of type hosted`), and Ubuntu has lost communication with the server ~1 hour into a cold import. The macOS retry falls back to `macos-26-intel` (4 vCPU / 14 GB, separate pool), so a fallback player is x86_64 and needs Rosetta 2 on Apple Silicon.

Publishing still prefers a complete release. When one platform is missing, the run publishes the other zip instead of withholding everything: on 2026-12-03 Windows built twice while macOS never got a runner, and the all-or-nothing gate left playtest players on a 13-day-old client. `version.json` is narrowed to the attached zips, so the landing page never offers a download that does not exist. `mode=macos-only` repairs such a tag: it attaches the new zip and rewrites both `version.json` and the title from what the tag already carries.

Windows and macOS build in parallel (same Unity Personal account on two runners). The Windows player is Mono and is cross-compiled on Linux. Switching Standalone to IL2CPP means moving that job to `windows-latest`.

The build restores `l2-unity/Library` from the cache `unity-compile` maintains (Linux reuses its key as-is; macOS gets its own namespace because an imported Library is not portable across operating systems). Without that cache a release pays a cold import of the ~12 GB asset tree: hours of wall clock and the peak memory that took the Windows job down on 2026-12-03. The release job only restores; it never writes the cache, so it cannot evict `unity-compile`'s entry.

`Assets/` is about 12 GB on disk. The Windows job deletes preinstalled SDKs first. If a hosted runner still runs out of disk, change that job `runs-on` to a larger runner or a self-hosted machine with Unity **6000.3.27f1** (the version in `l2-unity/ProjectSettings/ProjectVersion.txt`). `unityVersion: auto` reads that file. game-ci must have published an editor image for it; a missing image fails the build job when the container is pulled.

A zip over 2 GiB cannot be a GitHub Release asset. The workflow artifact is still uploaded, `scripts/pack-client.py` prints a warning, and the release drops that platform — which is why `0.1.14` shipped with no client at all. The zips now go to R2 as well; see below.

## Self-hosted client downloads (R2)

GitHub Release assets stop at 2 GiB, and the client sits close to it: `0.1.15` fits by 24 MiB on Windows and 11 MiB on macOS. Anything that grows the player pushes it back over, and the release then has no download to give. So the zips are also published to an R2 bucket that the landing page reads from directly, which removes the ceiling instead of staying under it.

| Piece | Value |
| --- | --- |
| Bucket | `fineage-client` (R2, EEUR) |
| Public base | `https://dl.fineage.evpoint.by` |
| Manifest | `https://dl.fineage.evpoint.by/latest.json` |
| Zip for a tag | `https://dl.fineage.evpoint.by/<tag>/Fineage-<platform>.zip` |

`dl.fineage.evpoint.by` is an R2 custom domain, so bytes go R2 → Cloudflare edge → player and never through the home server. The `*.evpoint.by` universal certificate covers one level only, so this host has its own certificate; that is expected, not a misconfiguration.

Publishing writes the zips first and the manifest that names them last. A manifest published first would send players to a 404 for the length of the upload, and `latest.json` is served `no-store` because a cached copy would keep pointing at the previous release after a new one is live.

The landing page picks its source with one variable, so nothing about the GitHub path changes:

```text
FINEAGE_RELEASE_API_URL=https://dl.fineage.evpoint.by/latest.json
```

Unset, it reads `api.github.com`. When it points elsewhere the landing worker accepts asset URLs on any https host (`allowAnyHttps` in `shared/release.ts`), which is what lets the zips live on our own domain.

The published manifest is the GitHub releases shape, so the landing page did not need a second code path for it: `tag_name`, `published_at`, `prerelease`, `body`, `html_url`, and `assets[]` with `name`, `browser_download_url`, and `size`.

### Repository settings

Needed before the publish step runs. Without them the step is skipped, not failed, so an unconfigured bucket never holds up a release.

| Kind | Name | Value |
| --- | --- | --- |
| Secret | `R2_ACCESS_KEY_ID` | R2 API token access key |
| Secret | `R2_SECRET_ACCESS_KEY` | R2 API token secret |
| Variable | `R2_BUCKET` | `fineage-client` |
| Variable | `R2_ENDPOINT` | `https://<account-id>.r2.cloudflarestorage.com` |
| Variable | `R2_BASE_URL` | `https://dl.fineage.evpoint.by` |

The token is created in the Cloudflare dashboard (R2 → Manage API tokens) with **Object Read & Write**, scoped to `fineage-client` only. It cannot be created through the API by an OAuth connection, so that one step is manual.

### Dispatch modes that do not build

Both run in about a minute instead of waiting hours for Unity.

- `mode=r2-check` uploads a throwaway manifest under a probe key, fetches it back through the public domain, and stops. It writes no `latest.json`, so it cannot disturb what players see. Use it after rotating a token or changing the bucket.
- `mode=r2-seed` copies an existing release's zips into the bucket and writes the manifest. `release_tag` picks the release; empty takes the newest `playtest-*`. Use it to bootstrap the bucket or to roll the landing page back to an older build without rebuilding one.

Both write the same layout: `<tag>/<zip>` immutable for a year, `<tag>/release.json`, and `latest.json` uncached. The tag is in the path so a new release never overwrites a zip someone is still downloading.

## Secrets

Repository secrets (Settings → Secrets and variables → Actions). The prepare job exits before Unity starts when these are missing, and the log points at this file. Values are not printed.

Personal ([game-ci activation](https://game.ci/docs/github/activation)) can use `UNITY_EMAIL` + `UNITY_PASSWORD` alone. game-ci/unity-builder signs in and takes a floating Personal license. Unity blocks Personal offline activation on license.unity3d.com, so a `.ulf` is often unavailable. `UNITY_LICENSE` (base64 `.ulf`) stays optional and is preferred when you already have one.

| Secret | Value |
| --- | --- |
| `UNITY_EMAIL` | Unity account email. Required. |
| `UNITY_PASSWORD` | Unity account password. Required. game-ci has seen failures when the password contains special characters; use a mixed-case alphanumeric password. |
| `UNITY_LICENSE` | Optional, preferred when available. Base64 of a `.ulf`. `base64 -w 0 Unity_lic.ulf` on Linux, `base64 -i Unity_lic.ulf \| tr -d '\n'` on macOS. Personal accounts cannot download this file from license.unity3d.com. |

Pro/Plus can use `UNITY_SERIAL` + `UNITY_EMAIL` + `UNITY_PASSWORD` instead of a Personal login or `UNITY_LICENSE`. Do not commit the `.ulf`.

Playtest host secrets are optional. Unset means the Cloudflare defaults above. Leave them unset unless the public hosts change. Do not point a release at `127.0.0.1`, `localhost`, login port `9106`, or game port `9777`.

| Secret | Override for |
| --- | --- |
| `FINEAGE_PUBLIC_HOST` | Landing host. Default `fineage.evpoint.by`. Does not change login or game. |
| `FINEAGE_LOGIN_HOST` | Login TCP host. Default `login.fineage.evpoint.by`. |
| `FINEAGE_GAME_HOST` | Game TCP host. Default `game.fineage.evpoint.by`. |
| `FINEAGE_LOGIN_PORT` | Login port. Default 2106. |
| `FINEAGE_GAME_PORT` | Game port. Default 7777. |

`workflow_dispatch` inputs override the matching secrets for that run. The prepare job (`scripts/check-release-secrets.py`) fails before Unity starts when any of those hosts contains `127.0.0.1` or `localhost`, or when the ports are the local backend ports `9106` / `9777`. `scripts/release-notes.py` and `scripts/bake-playtest-endpoint.py` refuse to write `version.json` or the shipped endpoint JSON in the same cases. `FineagePlaytest.json` in git stays on the Cloudflare hosts.

The R2 secrets and variables are listed under [Self-hosted client downloads](#self-hosted-client-downloads-r2).

## Path from `dev`

1. Merge the workflow to `dev` (this PR). That does not build clients.
2. Merge `dev` → `main`. The push to `main` runs `release-clients`.
3. GitHub only lists `workflow_dispatch` after the workflow file exists on the default branch. After the first merge to `main`, Actions → release-clients → Run workflow can target `dev` and build that branch without another merge. Secrets are repository secrets, so every ref sees them.

Cutting a stable download later is a `v*` tag on the commit you want (`v0.2.0`). Pushes to `main` publish `playtest-<version>` as a normal release and replace `releases/latest`.

## How landing consumes the release

Asset names are stable:

| File | |
| --- | --- |
| `Fineage-Windows-x64.zip` | Windows |
| `Fineage-macOS.zip` | macOS |
| `CHANGELOG.md` | Notes, also the release body |
| `version.json` | Version, commit, host, ports, asset names — what the player reads |

Playtest from `main` and `v*` tags are both full releases. With `FINEAGE_RELEASE_API_URL` unset the landing page reads the latest one from GitHub:

```http
GET https://api.github.com/repos/FioraSolutions/Fineage/releases/latest
```

With it set (the current production setup) it reads our own manifest instead. Both answer in the same shape, so the page renders either one:

```http
GET https://dl.fineage.evpoint.by/latest.json
```

Playtest tags look like `playtest-<version>`. Download, from GitHub or from the bucket depending on which source is configured:

```text
https://github.com/FioraSolutions/Fineage/releases/download/<tag>/<file>
https://dl.fineage.evpoint.by/<tag>/<file>
```

The landing page is `https://fineage.evpoint.by`. It links the zips from whichever source is configured, and never proxies the game TCP ports.

`version.json` fields: `version`, `unityVersion`, `commit`, `ref`, `releaseTag`, `prerelease`, `host`, `landingUrl`, `loginHost`, `gameHost`, `loginPort`, `gamePort`, `gamePortMeaning` (`override` when the client forces the game port, which the default 7777 does), `assets[]` (`id`, `file`).

Read `version.json` before linking the zips so the page can show the build version, changelog, and which login and game hosts that client was baked for.
