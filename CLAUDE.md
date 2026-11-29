# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

VisionFieldMesh is a Unity showcase of a modular field-of-view (FOV) system: procedural vision meshes clipped by obstacles, paired with target detectors that raise `OnTargetDetected` / `OnTargetLost`. The demo moves a player along an authored path; its vision field detects stickman enemies and a turret-style `WeaponAI` shoots them. `README.md` describes the architecture for humans — keep it in sync when the architecture changes.

Use Unity **2022.3.21f1**, pinned in `ProjectSettings/ProjectVersion.txt`. Do not upgrade the Editor. The project uses **URP 14.0.10**, **Zenject (Extenject)**, **UniTask**, **DOTween**, **Odin Inspector**, **TextMesh Pro** and **uGUI**. The official Unity agent plugin and the Unity Pipeline/MCP connection require Unity 6+ and are **not applicable** to this project.

## Git workflow and commit messages

- `main` is the only branch and the integration branch; there is no `dev`. Check local and remote branches before branch operations. For feature work (including the feature-cycle workflow) branch from `main` as `feature/<short-name>`.
- Use a concise English commit title in the existing `<prefix>: <short description>` style with a lowercase prefix:

| Prefix | Meaning | Example from history |
|---|---|---|
| `feat:` | A new feature or capability | `feat: TargetRhombusDetector` |
| `add:` | Added content, assets, prefabs, animations | `add: animation detect enemy` |
| `edit:` | Changes to existing code, assets or docs, including refactoring | `edit: material and player` |
| `fix:` | Bug fixes | `fix: gizmos` |

- `Update README.md` commits come from GitHub's web editor; do not imitate them for local commits.
- `UserSettings/` is local Editor state (for example `Layouts/default-2022.dwlt`); do not commit changes to it unless asked.

## Commands

There is no CLI build/test wrapper and no CI in this repo. Everything runs through the Unity Editor or `Unity.exe -batchmode`.

- **Run the demo:** open `Assets/Scenes/Boot.unity` and enter Play Mode. Build Settings contain `Boot` and `Game`; `BootstrapInstaller.Initialize()` loads `Game` by name. In the HUD pick a vision type in the dropdown, enter the movement value and press Start.
- **Tests:** the project has no game tests yet (`com.unity.test-framework` 1.1.33 is installed; the only test asmdefs belong to Zenject/UniTask plugins). If tests are needed, create `Assets/Tests/{EditMode,PlayMode}` with their own asmdefs referencing `Game`. Batch mode: `Unity.exe -runTests -batchmode -projectPath . -testPlatform EditMode -testResults results.xml` (swap `PlayMode` for the other suite; add `-testFilter` to target a fixture or test). Use the 2022.3.21f1 Editor installed through Unity Hub.
- **Editor tools (custom menu items):**
  - *Tools → Level Path Hotkeys Settings* — keys for adding/deleting `LevelPathMover` points in the Scene view (default `Q` / `E`, stored in `EditorPrefs`).
  - *Tools → Prefab Batch Editor Window* — batch-apply materials and renderer settings to a prefab hierarchy.
  - `LevelPathMover` custom inspector (`Assets/Code/Editors/LevelPathMoverEditor.cs`) — position handles for each path point.
  - Odin buttons on every `BaseVisionMesh`: **Create Mesh** / **Delete Mesh** for editor-time mesh preview.

## Architecture (big picture)

Code namespace root is `Code`. All runtime code is in the `Game` asmdef (`Assets/Code/Game.asmdef`); editor code is in `GameEditor` (`Assets/Code/Editors/GameEditor.asmdef`).

**Composition roots (Zenject).**
- `BootstrapInstaller` (`Assets/Code/Infrastructure/BootstrapInstaller.cs`) is a `MonoInstaller` on `Assets/Resources/ProjectContext.prefab`, so its bindings live for the whole app. `Bind*` methods register factories (`PlayerFactory`, `EnemyFactory`, `VisionConeFactory`, `UIFactory`), providers (`CameraProvider`, `PlayerProvider`, `EnemyProvider`), `PrefsSaveLoadService`, `PersistenceProgressService`, `LevelController` and `StaticDataService`. `Initialize()` loads static data and calls `SceneManager.LoadScene("Game")`. New app-wide services go into the matching `Bind*` method here.
- `GameInstaller` (`Assets/Code/Infrastructure/GameInstaller.cs`) lives on `SceneContext_Game` in `Game.unity`. It holds the scene references (player spawn point, enemy spawn points, `LevelPathMover`), binds `GameStarter` and `GameUpdater`, and forwards Unity `Update()` to `IGameUpdater`.

**Game flow.** There is no state machine. `GameStarter.Initialize()` runs a fixed sequence: load or create `PlayerData` → create UI root → register the main camera → spawn player and enemies → hand the path to `LevelController` → create the HUD with a `LevelPresenter`. `GameUpdater` drives `CameraFollowing`. The HUD (`LevelView` → `LevelPresenter` → `ILevelController.PlayLevel(visionType, value)`) creates the chosen vision prefab under `Player.ParentVisionMesh`, connects its detector to `VisionAI`, and starts `PlayerMover.MoveAlongPath`.

**Vision system (`Assets/Code/VisionCone`).** The core of the project.
- `Visions/BaseVisionMesh` (`[ExecuteAlways]`) owns the `MeshFilter`/`MeshRenderer`, regenerates the mesh only when shape parameters or the transform change, and casts rays against `_obstacleMask` to clip the shape (`_raycastOffset` pulls the edge back from surfaces). Shapes: `VisionCircleMesh`, `VisionArrowMesh`, `VisionHalfEllipseMesh`, `VisionOffsetTriangleMesh`, `VisionSquareMesh`, `VisionRhombusMesh`.
- `Detectors/BaseTargetDetector` runs `FindVisibleTarget()` every `Update()` and raises `OnTargetDetected` / `OnTargetLost` when the visible target changes. Each shape has a matching `Target*Detector` that tests the shape and does an obstacle line-of-sight raycast.
- Each prefab in `Assets/Resources/VisionCone/` carries one mesh **and** its matching detector. Their shape parameters are separate serialized fields — keep them in sync when tuning a prefab.
- `Factory/VisionConeFactory` loads `"VisionCone/" + VisionType`. **`VisionType` enum names must match prefab file names exactly** (including the existing `VisisonRhombus` spelling), and the enum's integer order is the HUD dropdown order. Renaming either side requires renaming the other through the Editor.
- `VisionAI` subscribes to a detector and drives `Weapon/WeaponAI` (UniTask states: idle → aim/follow → shoot → idle; `Weapon` animates idle bobbing with DOTween).
- `Provider/VisionConeProvider` is an empty placeholder and is not bound.

**Assets and loading.** No Addressables. Prefabs are loaded from `Assets/Resources` through `IInstantiator.InstantiatePrefabResource` in factories deriving from `Infrastructure/Factory/Factory`. Resources paths are inline `const string`s in each factory (`Player/Player`, `Enemies/Enemy`, `VisionCone/<VisionType>`, `UI/UiRoot`, `UI/GameHud`, `StaticData/Balance/Balance`). Third-party art and VFX live in `Assets/ResourcesStatic` (Stickman models, Hypercasual Action Props Pack, Cartoon FX Remaster, Toony Colors Pro 2) and are referenced directly by prefabs.

**Static data and saves.** `StaticDataService` loads `BalanceStaticData` (currently empty). `LevelBalanceData`, `WorldMapData` and the sample values in `PlayerData` are template sample data, not used by the demo. `PrefsSaveLoadService` serializes `PlayerData` with Odin `SerializationUtility` (JSON → Base64 → `PlayerPrefs`); the demo loads progress but never saves it.

## Development rules

These are the project's standing conventions — follow them for new code unless the user says otherwise.

### Stack
- Third-party plugins in use: **Zenject/Extenject** (DI), **UniTask** (async), **DOTween** (tweens), **Odin Inspector** (inspector attributes, `OdinEditorWindow` editor tools, serialization), **TextMesh Pro**. They live in `Assets/Plugins` and are trusted; do not audit or modify them.
- Unity **2022.3.21f1** — write code against this version and the existing architecture, not Unity 6 APIs.

### Code style
- **Microsoft C# style.** Private fields are `_camelCase`; `readonly` wherever possible. Braces on their own lines (Allman). Prefer explicit types for locals, loop variables and `out` declarations; some existing code uses `var` — don't churn it, but don't add more. Use expression-bodied members (`=>`) for one-liners.
- **Member order inside a type:** constants/`static readonly` → serialized/private fields → properties → events/Actions → constructor → public methods → private methods. Mirror a neighbouring class.
- Inspector fields use `[SerializeField] private` with Odin `[BoxGroup("<Class> Settings")]` grouping, as in the vision meshes and detectors.
- **No defensive null-checks.** Don't guard serialized/injected references just in case — a missing prefab, unassigned inspector field or forgotten binding should throw loudly. Check for null only when it is a real, expected state (for example "no target visible").
- **Extensions go in `Assets/Code/Utilities/Extensions`** as `*Extensions` classes.
- **Editor-only API in runtime code** must be wrapped in `#if UNITY_EDITOR` (see `BaseVisionMesh.CreateMesh` and the detectors' gizmos).

### Core patterns
- **Service-per-feature, interface-first:** `IFooService` + `FooService`, constructor-injected by Zenject and registered in `BootstrapInstaller` (app-wide) or `GameInstaller` (scene-level). No service locators or static singletons for runtime logic.
- **Factories** derive from `Code.Infrastructure.Factory.Factory`, take `IInstantiator`, load from `Resources` and return the component. **Providers** (`IPlayerProvider`, `IEnemyProvider`, `ICameraProvider`) hold runtime references created by `GameStarter` and are cleared in `Dispose()`.
- **New vision shape** = a `BaseVisionMesh` subclass + a `BaseTargetDetector` subclass with matching parameters + a prefab with both components in `Assets/Resources/VisionCone/` (created in the Editor) + a new `VisionType` value whose name equals the prefab name. Append new enum values at the end to keep the dropdown order stable.
- **Async = UniTask** for new code (not `Task` or coroutines). Pass `CancellationToken`s for cancellable sequences, as in `WeaponAI`.
- **Performance:** vision meshes cast `_precision` rays (300 by default) whenever the transform moves, and detectors run `Physics.OverlapSphere` every frame. Avoid per-frame allocations in these paths and keep ray counts configurable.

### UI
- Game UI is **uGUI + TextMesh Pro**, built from prefabs in `Assets/Resources/UI`. It follows a View/Presenter split: the view (`LevelView`) only reads inputs and displays; the presenter (`LevelPresenter`) converts inputs and calls services. Follow this for new UI.
- Editor tools use **Odin** (`OdinEditorWindow`, attributes) or IMGUI custom editors. There is no UI Toolkit in the project.

### Rendering
- **URP 14 Forward.** Pipeline asset: `Assets/Resources/URP/URP Asset.asset` (renderer `URP Asset_Renderer`). Depth texture, opaque texture and HDR are off; main light shadows are on. Don't turn on extra passes without asking.
- There are no project-owned shaders; shaders in `Assets/ResourcesStatic` belong to third-party packs. New handwritten shaders should use the `"RenderPipeline" = "UniversalPipeline"` tag, `HLSLPROGRAM`, URP ShaderLibrary includes and `CBUFFER_START(UnityPerMaterial)`. No Shader Graph unless asked.
- The vision material is `Assets/Resources/VisionCone/Vision_mat.mat`; vision renderers disable shadows, probes and occlusion on purpose.

### Platform
- No target platform is pinned in the repository (the active build target is local `Library` state). Ask before platform-specific optimisation work.

### Testing
- Unit tests are optional and per-task. After finishing a feature, ask whether tests are wanted. Shape math in the detectors is a good EditMode candidate; detection events and `WeaponAI` need PlayMode.

### Known issues (don't be surprised; fix only when asked)
- `Assets/Code/Levels/LevelPathMover.cs` uses `UnityEditor.Undo`/`EditorUtility` in the runtime `Game` assembly without `#if UNITY_EDITOR`, so player builds fail to compile.
- `LevelController.GetPath()` reverses `LevelPathMover.Points` in place, and the points are local to the mover but used as world positions.
- `PlayLevel` can be triggered repeatedly: it spawns another vision prefab and re-initializes `VisionAI` without disposing the previous detector.
- The HUD value labelled as time is passed to `MoveAlongPath` as speed; `0` makes the movement never finish.

### Working in this repo via the filesystem (agent constraints)
- **Edit code files by default** — `.cs`, `.asmdef`, and `.shader`/`.hlsl` you own. Read anything (`.meta`, `.asset`, `.prefab`, `.unity`, `.mat`) to understand the project, but don't hand-edit Unity-serialized assets unless the user explicitly asks; use the Editor for scenes, prefabs, materials and settings.
- **`.meta` / GUID hygiene.** Never hand-author `.meta` files or invent GUIDs. When moving, renaming or deleting a file, move/delete its `.meta` alongside it. A new `.cs` has no `.meta` until Unity reimports it.
- **No local compile/test loop by default.** Code is compiled and run in the Unity Editor. Write carefully, then tell the user to recompile and check the Console or Test Runner. Don't claim a change "works" — say it is written and needs in-Editor verification, unless you actually ran the Editor (for example in batch mode).
- Keep changes scoped to the task. Report which checks ran and what still needs Editor, device or visual verification.
