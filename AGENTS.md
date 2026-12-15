# Fineage — agent entry

Default workspace: **`/Users/nikitarakitin/Projects/Fineage`** (client) and **`/Users/nikitarakitin/Projects/Fineage-Backend`** (server). Work in these primary folders. Do not invent sibling worktrees unless the user explicitly asks for parallel agents.

Do not push to `main`/`dev` directly — land via PR into **`dev`** (client) / **`dev`** (backend; `main` is protected deploy). Doc triage: [`Docs/DOC_CANON.md`](Docs/DOC_CANON.md).

## READ FIRST: non-negotiable rules (every task, every PR)

1. **Fix the mechanism, not the symptom.** For any reported bug, find the system that produces the behavior, generalize it, and fix it in the shared architecture (extend or refactor the existing pipeline if needed). No per-case patches, no special-case `if`s for one race/class/item/NPC, no stubs, no hacks. If the right fix needs an architectural change, make it (or propose it in the PR) instead of papering over.
2. **No silent fallbacks.** Missing data/asset/table/id must log a concrete error naming what is missing. Never substitute a default, alias or placeholder quietly.
3. **Originals are the source of truth.** Gameplay rules from Mobius CT0 Interlude; client look from the original Interlude client. UI = original window layout + original textures, pixel-perfect, with an original-vs-Fineage screenshot in every UI PR (details below).
4. **Use the extracted reference catalog first** (`l2-unity/Docs/interlude-ref/`, `l2-unity/Docs/ui-original/` when present). Do not re-extract or guess what is already catalogued; if something is missing, add it to the catalog with the extraction script.
5. **Interlude only.** Nothing from later chronicles (data, animations, effects, skills).
6. Every PR description states the root cause and which shared mechanism was changed. PRs that patch a single case of a general problem will be rejected.
7. **Lossless extraction from originals.** When extracting anything from the original Interlude client or server data (xdat, .usk/.ukx/.utx, .dat, nwindow.dll, Mobius data), dump EVERY property of EVERY object into docs/interlude-ref (or the backend equivalent) as a full lossless dump. Never keep only the fields you currently need. Derived tables are views over the full dump. Every extraction also updates a gap report listing original fields and features Fineage doesn't use or support yet, with affected counts. Don't commit original binaries.

## Parity with originals (hard rule)

Fineage **server business logic**, **client behavior**, and **client look** must match the Interlude originals unless a ticket explicitly documents a deliberate divergence. Do not invent UI layouts, HUD chrome, or gameplay rules when the original exists.

| SoT | Local path (gitignored under `ref/`) |
|-----|--------------------------------------|
| L2J Mobius CT0 Interlude (server) | `Fineage/ref/mobius-ct0-interlude/` and `Fineage-Backend/ref/mobius-ct0-interlude/` |
| L2 Interlude client (UI / assets) | `Fineage/ref/l2-interlude-client/` |

Before changing HUD, MenuWnd, SystemMsgWnd, skillbar, chat, combat formulas, spawns, etc.: **open the matching original** (Interface / Mobius Java / datapack) and match it. That covers art, how it is drawn, and the business rule. If the local source does not have it or the draw path is unclear, search the web before inventing a screen or a formula. See [`ref/README.md`](ref/README.md), [`Docs/DOC_CANON.md`](Docs/DOC_CANON.md), and `.cursor/rules/interlude-sources-first.mdc`.

## UI: original layout, original textures, pixel-perfect (hard rule)

Every client UI element (lobby / char select, login, HUD, status, target, chat, radar/compass, world map, buffs, skillbar, menus, dialogs, tooltips) is built **only from the Interlude original**:

1. **Layout** comes from the original window definitions (Interface.u scripts + window XML/xdat, unpacked from `ref/l2-interlude-client/`): position, size, anchors, child order, fonts, font colors, text alignment, tab geometry. Copy the numbers; do not eyeball or "make it look similar".
2. **Art** is only the original textures (L2UI*.utx and friends, imported through the bake pipeline), with the original slicing/frame pieces. No hand-drawn, recolored, generated, or stand-in sprites, no CSS-like gradients replacing a texture.
3. **Pixel-perfect:** at the original reference resolution the Unity element must match an original-client screenshot pixel for pixel (same frame, same offsets, same text baseline/centering). Every UI PR attaches an original-vs-Fineage side-by-side screenshot of each touched window.
4. Do not add elements that do not exist in the original (e.g. no map inside the radar) and do not drop ones that do.
5. Missing layout data or texture → log a concrete error naming the window/control/texture and stop; never substitute a default look. If the agent cannot access the originals (cloud VM without `ref/`), use the committed extracted layout specs/screenshots; if those are missing, extract them first (on the Mac) instead of guessing.

Agents must use [`l2-unity/Docs/interlude-ref`](l2-unity/Docs/interlude-ref) before re-extracting anything from the official client.


## Model selection

| Work | Model |
|------|--------|
| Light (small UI tweaks, docs, merges, sync) | **Composer** (`composer-2.5`) |
| Medium-light (simple contained fixes, tests, CI fixes) | **DeepSeek V4.1 Flash** (`deepseek-v41-flash-1017`) |
| Medium (contained bugfixes, features inside existing architecture) | **Grok** (`grok-4.7`) |
| Hard (architecture, problems the above cannot solve) | **Kimi K3** (`kimi-k3`) or **Claude** (Opus/Sonnet, sparingly — expensive) |

**If a model is unavailable** (quota/outage), use the fallback: Kimi K3 → Grok; Claude → Grok; DeepSeek V4.1 Flash → Composer.

## Delivery

1. **Primary focus:** gameplay debug, graphics/import, Interlude parity. Stabilize A–C bar is **met** — do not block play/assets on LifetimeScope→`Fineage.Di`.
2. **#131 residual** is opportunistic only (when a concrete change hurts). Do not grind DAT/World seams as a finish-line before features.
3. **#129 Gremlin smoke** is fine when useful; do not dump large feature layers onto ACS when a thin seam clearly belongs first.
4. **PR → `dev`:** merge when **`pr-sanity`** is green (~1–2 min). **No Unity gate on PRs** while shared runners are backed up — `unity-editmode` runs on **push to `main`**, **nightly 01:00 UTC**, and **`workflow_dispatch`** only; fix compile/test breakages from nightly/main, not from PR blocks. **`build-and-test`** still runs on **push to `dev`/`main`**. Set branch protection on `dev` to require **`pr-sanity`** (drop `unity-editmode` / `build-and-test` as PR requirements). See [`Docs/CI_AND_TESTING.md`](Docs/CI_AND_TESTING.md).
5. **Small PRs.** Prefer narrow diffs; rebase onto `origin/dev` (client) before review.

## CI: red-proof and affected tests

`unity-editmode` on a **pull request** does not run the whole suite any more (push to `dev`/`main`, nightly and `workflow_dispatch` still run it in full). The choice is made by `scripts/ci-unity-test-selection.py` and printed in the job log (`Select EditMode tests`) and the job summary. The compile check is always full.

- **Red-proof PR** = head branch matches `*redproof*` **or** the PR has label `red-proof`. Put the tests to run in the PR **body**, as one line or a fenced block (full names, `Namespace.Fixture.Test`; a fixture or namespace name runs all its tests; separate with `;`):

  ```
  RedProofTests: Fineage.EditModeTests.FooTests.Bar_is_rejected; Fineage.EditModeTests.FooTests.Baz_throws
  ```

  or

  ````
  ```
  RedProofTests:
  - Fineage.EditModeTests.FooTests.Bar_is_rejected
  - Fineage.EditModeTests.FooTests.Baz_throws
  ```
  ````

  Only those tests run (`-testFilter`). A red-proof PR with no list, or with a name containing spaces/quotes/shell characters, **fails the job on purpose**; it never falls back to the full suite. Edit the PR body and re-run the job; the body is re-read on every run. Use the names from the test's own file (namespace + class + method), not a guess: a name that matches nothing makes Unity run zero tests. The list is **sliced by platform** (`unity-editmode` vs `unity-playmode`, by fixture location): each job runs only its slice, a name matching no fixture anywhere fails the selection loudly, and after the run each job verifies every name in its slice actually appears in the results — a slice whose filter matched zero named tests fails with the missing names.
- **PlayMode job** (`unity-playmode`, same workflow): same scope/selection/cache as EditMode (`--platform playmode`). A PR runs only the PlayMode assemblies that can see the change (or its red-proof slice); **push to `dev` runs the full PlayMode suite**. If no PlayMode assembly is affected, the job reports success without starting Unity (`mode=none`) — unlike EditMode it never falls back to a full run for provably-unaffected changes. Neither job is a required status check.
- **Normal PR**: changed paths → asmdef (or the predefined `Assembly-CSharp*`) → the EditMode test assemblies that can see it. Only those assemblies run (`-assemblyNames`). The mapping is derived from the `.asmdef`/`.asmref` references, nothing is hardcoded. Anything unmappable runs the **full** suite: `ProjectSettings/`, `Packages/`, `.asmdef`/`.asmref` edits, non-script assets (tests read project data), the workflow or the selection script itself, an unknown change set, or when every test assembly is affected anyway.
- Tests that read source text (`*.cs` scanners) are covered by the full run on push to `dev`; set `FINEAGE_SELECTION_KEEP_SOURCE_SCANNERS` to `true` in `.github/workflows/unity-compile.yml` to keep them on every PR that touches a `.cs`.
- Check a change locally: `python3 scripts/ci-unity-test-selection.py --self-check`; unit tests: `python3 scripts/test_ci_unity_test_selection.py` (both run in `ci-client-guards.sh`).

## Where to start

Read **“Agent start here”** in [`Docs/REFACTOR_PLAN_2026-11.md`](Docs/REFACTOR_PLAN_2026-11.md) and **Status Now** in [`l2-unity/docs/CLIENT_ARCHITECTURE_REVIEW.md`](l2-unity/docs/CLIENT_ARCHITECTURE_REVIEW.md). Primary: gameplay debug / graphics import. #131 LifetimeScope residual is background. Backend: [`Fineage-Backend/docs/ZONE_MODULARIZATION.md`](https://github.com/FioraSolutions/Fineage-Backend/blob/dev/docs/ZONE_MODULARIZATION.md) + epic [#353](https://github.com/FioraSolutions/Fineage-Backend/issues/353).

## GitHub Project

https://github.com/orgs/FioraSolutions/projects/7

Epics: [#131](https://github.com/FioraSolutions/Fineage/issues/131) (arch), [#129](https://github.com/FioraSolutions/Fineage/issues/129) (Gremlin smoke).

## Optional: parallel agents

Only if several agents run at once: use git worktrees so they do not share one dirty tree. See [`Docs/AGENT_BRANCH_PROTOCOL.md`](Docs/AGENT_BRANCH_PROTOCOL.md). Single-agent default is the primary checkout above.
