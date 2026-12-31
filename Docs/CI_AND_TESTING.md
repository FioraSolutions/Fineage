# CI & Testing Guide

## GitHub Actions CI

### Workflow: `build-and-test`

**File:** `.github/workflows/build-and-test.yml`

**Triggers:**
- Pull request → `dev`
- Push to `feat/**`, `fix/**`, `chore/**` branches

**What it does:**
1. Checks out this repo **and** `FioraSolutions/Fineage-Backend` at `dev`
2. Frozen-path guards (`IncomingPacketActions`, Net domain maps, asmdef layout)
3. **Net contract sync:** `FINEAGE_REQUIRE_CONTRACT_SYNC=1 python3 scripts/sync-net-contract.py --check` against the checked-out Backend (fails on drift; does not skip when Backend is present)
4. Restores, builds, and tests `tools/Fineage.Tools.sln` (Release configuration)
5. Uploads test results as artifacts (`.trx` format, 14 day retention)

**Unity:** Workflow `unity-compile` runs fast EditMode (`!Slow`) on push to `dev`, and on pull requests into `dev` that touch `l2-unity/Assets/Editor/EditModeTests/`, `l2-unity/Assets/Scripts/Di/`, or `l2-unity/Assets/Scripts/Fineage.Di/`. Other pull requests do not start it (seat/backlog; see #1676). Push to `main`, nightly 01:00 UTC, and `workflow_dispatch` run the full EditMode suite. Requires `UNITY_EMAIL` and `UNITY_PASSWORD`. Player builds remain on `release-clients`.

**PlayMode (`unity-playmode`):** second job in `unity-compile.yml`, same scope/selection/Library-cache machinery with `testMode: playmode` (`scripts/ci-unity-test-selection.py --platform playmode`). PRs run only affected PlayMode assemblies (or their slice of `RedProofTests:`); push to `dev` runs the full PlayMode suite over `Fineage.PlayModeTests` (`l2-unity/Assets/Tests/PlayMode/`, all-platforms asmdef). Unaffected PRs report success without Unity (`mode=none`). Red-proof slices are verified against the runner results by name — zero matched named tests fails the job. Neither Unity job is a required status check.

**Required status check name:** `build-and-test`

### Workflow: `unity-compiles`

**File:** `.github/workflows/unity-compiles.yml`

**Triggers:** Pull request and push to `dev`, plus `workflow_dispatch`. No workflow-level `paths:` filter.

**Required status check name:** `unity-compiles` (final gate job).

**What it does:**

1. **scope** — same `ci_pr_changed_paths.py unity-scope` rules as `unity-compile` (including this workflow file).
2. **unity-compile-batch** — when Unity input changed: restores the shared `unity-library-*` cache, runs `game-ci/unity-builder` with `buildMethod: FineageUnityCompileGateCli.Run` (`-executeMethod`), which verifies `Fineage.EditModeTests` / `Fineage.PlayModeTests` are in the compilation graph, calls `PlayerBuildInterface.CompilePlayerScripts`, and writes `l2-unity/Temp/FineageUnityCompileGate.ok`. Missing `UNITY_EMAIL` / `UNITY_PASSWORD`, timeout, or a non-zero Unity exit fails the job; the marker step refuses a false green if Unity exited 0 without writing the file.
3. **unity-compiles** — `if: always()` gate: fails when `scope` did not succeed, or when Unity was required and `unity-compile-batch` did not succeed. Docs-only PRs pass without starting Unity (skipped batch job is not treated as success when Unity was required).

Does **not** run the EditMode / PlayMode test suites.

### Workflow: `pr-sanity`

**File:** `.github/workflows/pr-sanity.yml`

The `dev` gate. `pr-sanity` is the required status check on `dev`, so the workflow is **not** path-filtered — a required check that never starts leaves the PR permanently `BLOCKED`. It always runs on a PR into `dev` and classifies the change set inside the job:

- **docs-only** (every changed file matches `DOCS_ONLY_PATHS`: a `doc/`/`docs/` directory or any `*.md`): the guards and the .NET suite are skipped, the job still reports `pr-sanity` success.
- **anything else:** the full gate — Backend checkout, workflow YAML parse, client guards (`scripts/ci-client-guards.sh`, shared with push `build-and-test`), then restore/build/test `tools/Fineage.Tools.sln`.

History: `paths-ignore: **/*.md` on this workflow meant a docs-only PR never produced the required check and could not merge at all (#2044).

### Workflow: `format-check`

Optional formatting verification using `dotnet format --verify-no-changes`.
Not required for merge (advisory only).

### Workflow: `release-clients`

**File:** `.github/workflows/release-clients.yml`

Builds the Windows and macOS playtest clients, plus `version.json` and `CHANGELOG.md`. It does not run on pull requests. Setup, secrets, the `dev` → `main` path, and how a landing page reads the release assets are in [PLAYTEST_RELEASE.md](PLAYTEST_RELEASE.md).

Each platform is one call into `.github/workflows/release-client-platform.yml`, which holds the build body; a per-platform retry job calls it again on a fresh runner when the first attempt is lost to runner infrastructure (arm64 capacity, or `lost communication with the server` on Ubuntu). The build restores the same `l2-unity/Library` cache `unity-compile` maintains — a cold import of the asset tree is what runs for hours and peaks runner memory. Publish happens from whatever the platforms produced: a complete pair is `latest`, a missing platform is a prerelease that fails the run and is named in the title.

`build-and-test` also runs the playtest helper self-tests (`scripts/check-release-secrets.py`, `scripts/bake-playtest-endpoint.py`, `scripts/release-notes.py`, `scripts/pack-client.py`) and `tools/playtest-endpoint.Tests`. Those do not start Unity.

---

## Branch Protection Setup (Manual)

After this PR merges, enable branch protection on `dev` in GitHub:

1. Go to **Settings → Branches → Add branch protection rule**
2. Branch name pattern: `dev`
3. Enable:
   - ☑ Require status checks to pass before merging
   - ☑ Require branches to be up to date before merging
   - Status check: **`build-and-test`**
4. Optionally enable:
   - ☑ Require pull request reviews before merging
   - ☑ Do not allow bypassing the above settings

---

## Test Projects

### `tools/zone-server.Tests` (xUnit)

| Test class | Covers |
|------------|--------|
| `FrameIOTests` | V2 frame send/read round-trips over TCP, empty body, MessagePack payloads, disconnect handling, ordering |
| `WireMessagesTests` | MessagePack serialize/deserialize for all Wire message types, opcode enum values |
| `MessageRegistryTests` | Opcode→CLR type resolution, protocol version gating, overwrite semantics |
| `MemorySessionStoreTests` | Add/remove/lookup by ID and account, duplicate handling, case-insensitive account lookup |
| `MemoryCacheTests` | Get/set/remove, TTL expiry, overwrite, count tracking |
| `SingleCellAoiTests` | Enter/leave/move, self-exclusion from visibility, count |

### `tools/login-stub.Tests` (xUnit)

| Test class | Covers |
|------------|--------|
| `PacketBuilderTests` | Byte/Int16/Int32/Int64 LE encoding, UTF-16LE strings, raw bytes, chaining |
| `LoginCryptTests` | Blowfish encrypt/decrypt round-trip, XOR pass, checksum append/verify, padding, Init packet round-trip, modulus scramble |
| `FramedTests` | Interlude-style framed send/read round-trip, LE length header, disconnect handling |

### Running tests locally

```bash
# From repo root
dotnet test tools/Fineage.Tools.sln --verbosity normal

# Single project
dotnet test tools/zone-server.Tests/

# With coverage (requires coverlet)
dotnet test tools/Fineage.Tools.sln --collect:"XPlat Code Coverage"
```

---

## Unity EditMode / PR compile (#737)

Workflow: `.github/workflows/unity-compile.yml`. Push to `dev` is path-filtered to `l2-unity/**`. Pull requests into `dev` run only when the diff touches EditMode tests or DI wiring (`Assets/Editor/EditModeTests`, `Assets/Scripts/Di`, `Assets/Scripts/Fineage.Di`).

**Merge policy:** `unity-editmode` is **not** a required status check on `dev`. Required gate remains **`build-and-test`** only. Agents/humans may merge once `build-and-test` is green; do not block ~20–25 min on game-ci. Treat a later red Unity run as a follow-up fix, not a merge blocker.

- Uses [game-ci/unity-test-runner](https://game.ci/) **v4.4.0** + `cliVersion: v0.1.72` with the same Personal seat as `release-clients`: `UNITY_EMAIL` + `UNITY_PASSWORD` (optional `UNITY_SERIAL`). Do not set `coverageEnabled: false` — that maps to a CLI flag v0.1.72 rejects.
- Runs EditMode tests under `l2-unity/Assets/Tests/EditMode/` — opening the project compiles `Assets/Scripts`; script errors fail the job.
- Smoke test covers `PacketReader` in `Fineage.Networking` so the job is not an empty suite.
- Do **not** rely on a stale `UNITY_LICENSE` `.ulf` for this Personal path (same note as playtest builds).
- Networking must not reference `Fineage.Game` (cycle). Shared wire helpers (`VectorUtils` / `NumberUtils` / manor seed models / `ChatTypeData`) live in `Fineage.Domain`.

### Option 1: more EditMode tests locally

1. Add tests under `l2-unity/Assets/Tests/EditMode/`
2. Run via Unity Test Runner window

### Option 2: Extract pure C# to shared library

Extract Unity-independent logic (domain models, DTOs, pure computation) into a `netstandard2.1` class library:
- `Fineage.Domain/` — domain events, models
- Can be referenced by both Unity (as a DLL) and xUnit tests
- Builds and tests in CI without Unity

### What's testable without Unity right now

- All `tools/` code (zone-server, login-stub) — ✅ covered
- Wire protocol encoding/decoding — ✅ covered
- Crypto (Blowfish, XOR) — ✅ covered
- Domain DTOs (DomainMoveTo, DomainPlayerSpawned, etc.) — needs extraction from Unity project

### What requires Unity

- MonoBehaviour lifecycle (Awake, Update, etc.)
- Scene loading and DI scopes
- Rendering, animation, physics
- UI (UITK, UGUI)
