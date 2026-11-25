# Repository Guidelines for AI Assistants & MCP Agents

This repository is a 2-person graduate course project (**BLM7037 Software Testing Engineering — Topic 21: Automated Functional and Performance Testing of Digital Games**) built on Unity 6.6 (`6000.6.7f1`) using `survivors-roguelike-kit`.

Any AI assistant or MCP-connected agent working in this repository MUST follow these rules strictly:

## 0. Onboarding & Step-by-Step Guidance (Start Here)
When a teammate starts a new session in this repository:
1. **Confirm role & branch:** Ask which role the user is working on (**Role A — Performance & Optimization** on `feat/perf-pooling-grid`, or **Role B — Functional Testing & Manual Baseline** on `feat/functional-tests`), unless already clear from their prompt or current git branch.
2. **Read the corresponding flexible guide:**
   - Role A → read `docs/PERFORMANCE_PLAN.md`
   - Role B → read `docs/FUNCTIONAL_TEST_PLAN.md`
3. **Collaborate, do not dictate:** Present the guide as a flexible starting proposal (not a rigid script), briefly check if the user wants to adjust, add, or replace any scenarios/ideas, and proceed step by step only after alignment.
4. **Verify every step:** After each implementation step, verify 0 console errors and run the relevant test assembly before moving to the next step.

## 1. Environment & Locked Shared Files
- **Unity Version:** Always use **`6000.6.7f1`**. Do not upgrade or downgrade `ProjectSettings/ProjectVersion.txt`.
- **Do NOT modify shared configuration without explicit team agreement:**
  - `survivors-roguelike-kit/Packages/manifest.json`
  - `survivors-roguelike-kit/Packages/packages-lock.json`
  - `survivors-roguelike-kit/ProjectSettings/*`
  - Existing `.asmdef` and `.asmref` files (`RGame.Runtime`, `RGame.Editor`, `DOTween.Modules`, `GameTests.EditMode`, `GameTests.PlayMode`, `GameTests.Performance`) — these are already configured, compiled with 0 errors, and verified on `main`.
- **Do NOT modify or save original game scenes:**
  - Never call save on `Initialization.unity`, `MainMenu.unity`, `Game.unity`, `GamePlay.unity`, or `PersistentManagers.unity`.
  - PlayMode tests should create temporary GameObjects/scenes in C# code or use a dedicated isolated test/benchmark scene.

## 2. Role & File Ownership Boundaries (Zero-Conflict Rule)
Respect the branch and file boundaries below so both teammates can merge cleanly via Pull Requests:

- **Role A — Performance & Optimization (`feat/perf-pooling-grid`):**
  - Detailed step-by-step plan: `docs/PERFORMANCE_PLAN.md`
  - Allowed existing game scripts: `PoolRuntimeSO.cs`, `EnemySystem.cs`
  - New files: `SpatialHashGrid.cs`, `survivors-roguelike-kit/Assets/Tests/Performance/*`, `scripts/*`, `analysis/*`, `results/*`
  - Do NOT edit `Assets/Tests/EditMode/*` or `Assets/Tests/PlayMode/*` functional test suites owned by Role B.
- **Role B — Functional Testing & Manual Baseline (`feat/functional-tests`):**
  - Detailed step-by-step plan: `docs/FUNCTIONAL_TEST_PLAN.md`
  - New files: `survivors-roguelike-kit/Assets/Tests/EditMode/*`, `survivors-roguelike-kit/Assets/Tests/PlayMode/*`
  - Controlled fault-injection flags (if implemented in code): `PlayerMovement.cs`, `PlayerHit.cs`, `LevelManager.cs`, `SaveGame.cs`
  - Do NOT edit `PoolRuntimeSO.cs`, `EnemySystem.cs`, or `Assets/Tests/Performance/*`.

## 3. Git & Workflow Rules
- **Never commit or push** (`git commit`, `git push`) unless the user explicitly asks you to do so.
- Never develop directly on `main`. Both feature branches **already exist on `origin`** — switch directly to the matching branch instead of creating a duplicate:
  - Role A: `git fetch origin && git checkout feat/perf-pooling-grid`
  - Role B: `git fetch origin && git checkout feat/functional-tests`
- Never commit ignored/local files (`BLM7037 Proje Yönergesi.pdf`, `Library/`, `Temp/`, `Logs/`, `.vscode/`).

## 4. Unity MCP & Testing Verification
- After editing C# scripts, verify 0 console errors via `read_console` and run the relevant Unity Test Framework assembly (`GameTests.EditMode`, `GameTests.PlayMode`, or `GameTests.Performance`) before reporting completion.
- Final performance benchmark CSVs for the report must be collected on a single fixed PC (plugged in, High Performance mode, VSync disabled in benchmark harness, fixed seeds).
