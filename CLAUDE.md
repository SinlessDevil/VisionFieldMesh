# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

VisionFieldMesh is a Unity showcase of a modular field-of-view (FOV) system: procedural vision meshes clipped by obstacles, paired with target detectors that raise `OnTargetDetected` / `OnTargetLost`. The demo moves a player along an authored path; its vision field detects stickman enemies and a turret-style `WeaponAI` shoots them. `README.md` describes the architecture for humans — keep it in sync when the architecture changes.

Use Unity **6000.5.3f1**, pinned in `ProjectSettings/ProjectVersion.txt` (the project was upgraded from 2022.3.21f1). Do not upgrade the Editor further unless asked. The project uses **URP 17.5.0**, **uGUI 2.5.0** (TextMesh Pro ships inside it), **Zenject (Extenject)**, **UniTask**, **DOTween** and **Unity Test Framework 1.7.0**. **Unity Pipeline 1.0.1** (`com.unity.pipeline`) connects agents to the running Editor.

## Git workflow and commit messages

- `main` is the only branch and the integration branch; there is no `dev`. Check local and remote branches before branch operations. For feature work (including the feature-cycle workflow) branch from `main` as `feature/<short-name>`.
- Use a concise English commit title in the existing `<prefix>: <short description>` style with a lowercase prefix:

| Prefix | Meaning | Example from history |
|---|---|---|
| `feat:` | A new feature or capability | `feat: TargetRhombusDetector` |
| `add:` | Added content, assets, prefabs, animations | `add: animation detect enemy` |
| `edit:` | Changes to existing code, assets or docs, including refactoring | `edit: material and player` |
| `fix:` | Bug fixes | `fix: gizmos` |
| `upd:` | Version and package updates | `upd: version to 6.0 Unity` |

- `Update README.md` commits come from GitHub's web editor; do not imitate them for local commits.
- `UserSettings/` is local Editor state (for example `Layouts/default-6000.dwlt`); do not commit changes to it unless asked.

## Commands

There is no CI in this repo. Work goes through the open Unity Editor via the Unity CLI and its Pipeline bridge, or through `Unity.exe -batchmode` when the project is closed.

- **Run the demo:** open `Assets/Scenes/Boot.unity` and enter Play Mode. Build Settings contain `Boot` and `Game`; `BootstrapInstaller.Initialize()` loads `Game` by name. In the HUD pick a vision type in the dropdown, enter the movement speed and press Start; pressing Start again restarts the level.
- **Live Editor (Unity CLI):** `unity status` shows the connected Editor (state must be `ready`). `unity recompile --timeout 600` recompiles and lists compile errors. `unity command editor status` and `unity command console get --level error` read Editor state and the Console. `unity command <group>` lists commands (`scene`, `prefab`, `gameobject`, `settings.tags_layers`, `test`, …).
- **Tests in the open Editor:**
  - EditMode: `unity command test run --mode editor --filter Tests.EditMode --filter-type Assembly --timeout 900 --json`
  - PlayMode: `unity command test run --mode playmode --filter Tests.PlayMode --filter-type Assembly --async-tests true`, then poll `unity command test status --detail failures` until `status: completed`.
  - `unity test …` and `Unity.exe -runTests -batchmode -projectPath . -testPlatform EditMode -testResults results.xml` only work while the project is closed.
- **MCP:** a local-scope Claude Code MCP server `unity-editor` runs `unity mcp --project-path <this project>` (187 Editor tools). It needs the Editor open with the Pipeline package. The official `unity@unity-agent-plugin` plugin (skill `using-unity`) is installed for this project.
- **Editor tools (custom menu items):**
  - *Tools → Level Path Hotkeys Settings* — keys for adding/deleting `LevelPathMover` points in the Scene view (default `Q` / `E`, stored in `EditorPrefs`).
  - *Tools → Prefab Batch Editor Window* — batch-apply materials and renderer settings to a prefab hierarchy.
  - `LevelPathMover` custom inspector (`Assets/Code/Editors/LevelPathMoverEditor.cs`) — position handles for each path point.
  - **Rebuild** button on every `VisionFieldMesh` inspector (`Assets/VisionField/Editor/VisionFieldMeshEditor.cs`) for editor-time preview; `VisionShapeDrawer` draws the shape as a type dropdown plus its parameters; selecting a cone draws its outline (`VisionField`), clip rays (`VisionFieldMesh`) and current target (`VisionFieldDetector`) as gizmos.

### CLI pitfalls on this machine
- Git Bash rewrites arguments that start with `/` into Windows paths. Set `MSYS_NO_PATHCONV=1` before passing hierarchy paths such as `/Root/Child`, or use instance IDs.
- `unity command scene save` saves everything in the active scene, including temporary objects you created; delete them first.
- Don't overwrite an open scene file on disk (for example with `git checkout`). Unity shows a modal reload dialog that blocks the Pipeline bridge until someone answers it.
- Right after a recompile the Editor is briefly `unreachable` (domain reload); wait for `ready` before the next command.

## Architecture (big picture)

The repository holds two things. **The package** `Assets/VisionField` is the reusable vision system: assembly `SinlessDevil.Vision` (`Runtime/`, namespaces `SinlessDevil.Vision`, `.Shapes`, `.Occlusion`) and `SinlessDevil.Vision.Editor` (`Editor/`). It depends only on Unity and URP — never reference the demo, Zenject, UniTask or DOTween from it. It ships as a `.unitypackage` (export the `Assets/VisionField` folder) and carries its own `README.md`, `CHANGELOG.md` and `AGENTS.md` (integration guide for agents); keep them in sync with its API and bump the version in `CHANGELOG.md` for releases. **The demo** is everything else: namespace root `Code`, runtime asmdef `Game` (`Assets/Code/Game.asmdef`, references `SinlessDevil.Vision`), editor asmdef `GameEditor` (`Assets/Code/Editors/GameEditor.asmdef`).

**Composition roots (Zenject).**
- `BootstrapInstaller` (`Assets/Code/Infrastructure/BootstrapInstaller.cs`) is a `MonoInstaller` on `Assets/Resources/ProjectContext.prefab`, so its bindings live for the whole app. `Bind*` methods register factories (`PlayerFactory`, `EnemyFactory`, `VisionConeFactory`, `UIFactory`), providers (`CameraProvider`, `PlayerProvider`, `EnemyProvider`), and `LevelController`. `Initialize()` calls `SceneManager.LoadScene("Game")`. New app-wide services go into the matching `Bind*` method here.
- `GameInstaller` (`Assets/Code/Infrastructure/GameInstaller.cs`) lives on `SceneContext_Game` in `Game.unity`. It holds the scene references (player spawn point, enemy spawn points, `LevelPathMover`), binds `GameStarter` and `GameUpdater`, and forwards Unity `Update()` to `IGameUpdater`.

**Game flow.** There is no state machine. `GameStarter.Initialize()` runs a fixed sequence: create UI root → register the main camera → spawn player and enemies → hand the path to `LevelController` → create the HUD with a `LevelPresenter`. `GameUpdater` drives `CameraFollowing`. The HUD (`LevelView` → `LevelPresenter` → `ILevelController.PlayLevel(visionType, moveSpeed)`) creates the chosen vision prefab under `Player.ParentVisionMesh`, connects its detector to `VisionAI`, and starts `PlayerMover.MoveAlongPath`.

**Vision system (`Assets/VisionField`).** The core of the project; paths below are relative to `Assets/VisionField/Runtime` unless stated.
- **One shape, three components.** Every vision prefab is one GameObject with `VisionField`, `VisionFieldMesh` and `VisionFieldDetector` (plus `MeshFilter`/`MeshRenderer`). The cone's own transform is the observer: local XZ, `x` right, `z` forward.
- `VisionField` holds the shape as `[SerializeReference] VisionShape` — the single source of truth for drawing, detection and GPU occlusion. Shapes live in `Shapes/VisionShape.cs` and carry `[MovedFrom]` attributes pointing at their old `Game`/`Code.VisionCone.Shapes` names so older serialized data still loads: `CircleShape` (range, angle up to 360), `RectangleShape`, `RhombusShape`, `ArrowShape` (triangle with its base through the origin, `TiltAngle`), `OffsetTriangleShape` and `HalfEllipseShape` (fan from `CenterOffset` to the far edge). Each defines `FanCenter`, `IsClosedLoop`, `ReachRadius`, `Contains(point)`, `GetOutlinePoint(t)` and `Segments` (rounded up to a multiple of the edge count so corners are sampled). `GetGeometryHash()` changes whenever a parameter changes. Pure formulas are in `Shapes/VisionShapeMath`; `HalfEllipseShape` tests a cached fan polygon.
- `VisionFieldMesh` (`[ExecuteAlways]`) builds a triangle fan from `FanCenter` to the outline. Triangles, normals and UVs (`uv.y` is 0 at the centre and 1 at the edge) are built once per shape hash. `_occlusionMode` picks how walls hide the field: `Gpu` (all prefabs) keeps the mesh static and lets the shader hide occluded pixels; `CpuRaycasts` (fallback) clips the vertices with one ray per outline point while the cone moves, only if an obstacle crosses a thin slab at the field's height within reach; `None` never occludes. `_raycastOffset` pulls the edge back from walls in both modes. In GPU mode the cone's atlas row is written to `TEXCOORD1.x`. The inspector's **Rebuild** button rebuilds it in the Editor.
- **GPU occlusion (`Occlusion/VisionOcclusion`, static).** Up to `MaxCones` (64) `Gpu`-mode meshes register for an atlas row. Once per rendered frame (`RenderPipelineManager.beginContextRendering`), one command buffer: (1) finds obstacle colliders around all cones (`OverlapBoxNonAlloc`, union of their obstacle masks, triggers ignored) and draws their **cross-section at the slice height** (the cones' average eye height) into a 1024² top-down R8 mask — `VisionOccluderSlice.shader` reads each collider mesh's triangles from raw GPU buffers and draws a thin quad wherever a triangle crosses the plane, so open and one-sided level meshes work and roofs or low boxes don't block; (2) `VisionPolarOcclusion.shader` marches that mask from every cone's fan centre in 512 world angles and writes the distance to the first wall into the polar atlas (512 × 64, RHalf); (3) `VisionCone.shader` (`VisionField/Cone`, material `VisionCone_mat`) reads its row and fades out what lies behind the wall (a distance at the reach means "unblocked": the full shape is drawn and `_raycastOffset` only applies at real walls), plus an outline glow and outward waves. `RenderImmediately()` runs the same work synchronously (tests). Box, sphere, capsule and mesh colliders are supported; walls block from both sides. 50 cones on the demo level cost about 0.9 ms CPU and 0.16 ms GPU per frame in the Editor (D3D11; `OcclusionPerformanceTests` logs `[OcclusionLoad] …`). The pass is wrapped in a GPU-enabled `CustomSampler` named `VisionOcclusion`. In batch mode no camera renders, so the per-frame hook never fires — tests call `RenderImmediately()` themselves.
- `VisionFieldDetector` detects **analytically** every `_detectionInterval` seconds (default 0.1, randomly staggered; 0 = every frame): one `OverlapSphereNonAlloc` over the shape's reach, then `Shape.Contains` for each candidate, then line-of-sight rays from `FanCenter` to the target's centre and both sides (a target counts if any sample is inside and unobstructed). The **nearest** visible enemy wins; `OnTargetDetected` / `OnTargetLost` fire when it changes. An optional height window (`_useHeightWindow`, used by the Circle prefab) filters targets by root height. 50 observers × 50 enemies take about 0.3 ms per detection pass in the Editor (`DetectionLoadTests`).
- **Targets:** the detector sees colliders on its target mask whose GameObject or a parent has a `VisionTarget`; events pass `VisionTarget`. The demo's `Enemy` derives from `VisionTarget`, and `VisionAI` casts to it.
- **Layers:** targets are on `Enemy` (6). Vision obstacle masks are value `55` (Default, TransparentFX, Ignore Raycast, Water, UI). The player's colliders are on `Player` (8) so the field never clips against its owner; keep new player colliders off obstacle layers.
- The vision prefabs live in `Assets/VisionField/Resources/VisionField/`. The demo's `Code/VisionCone/Factory/VisionConeFactory` loads `"VisionField/" + VisionType`. **`VisionType` enum names must match prefab file names exactly** (including the existing `VisisonRhombus` spelling), and the enum's integer order is the HUD dropdown order. Renaming either side requires renaming the other through the Editor.
- `Code/VisionCone/VisionAI` (demo) subscribes to a detector and drives `Weapon/WeaponAI`: idle → aim (0.15 s) → follow (0.5 s) → shoot → idle. Every transition goes through one state `CancellationToken` linked to `GetCancellationTokenOnDestroy()`, so a new state cancels the previous loop and nothing keeps running after the object is destroyed. Losing the target before the shot cancels it, so a target must stay visible for about 0.65 s to be killed. `Weapon` animates idle bobbing with DOTween and kills its tween on destroy.

**Assets and loading.** No Addressables. Prefabs are loaded from `Assets/Resources` through `IInstantiator.InstantiatePrefabResource` in factories deriving from `Infrastructure/Factory/Factory`. Resources paths are inline `const string`s in each factory (`Player/Player`, `Enemies/Enemy`, `VisionField/<VisionType>`, `UI/UiRoot`, `UI/GameHud`). Third-party art and VFX live in `Assets/ResourcesStatic` and are referenced directly by prefabs; only the files the demo uses are kept (Stickman materials, two props from the Hypercasual Action Props Pack, two Cartoon FX (legacy) effects); the Stickman materials use URP Simple Lit. Paid Asset Store packs (Odin Inspector, Toony Colors Pro 2) were removed so the repository can be shared; don't add paid assets back. There is no save system or static data: the demo has no progress to keep.

## Development rules

These are the project's standing conventions — follow them for new code unless the user says otherwise.

### Stack
- Third-party plugins in use: **Zenject/Extenject** (DI), **UniTask** (async), **DOTween** (tweens), **TextMesh Pro** (inside uGUI 2.5). They live in `Assets/Plugins` and are trusted; do not audit or refactor them.
- Unity **6000.5.3f1** — write code against this version: `FindObjectsByType<T>()` without a sort mode, `FindAnyObjectByType<T>()`, and no `GetInstanceID()` (it is a compile error in 6.5).
- **Local patches to third-party code for Unity 6.5** (re-apply or drop them when updating these packages): UniTask `Editor/UniTaskTrackerTreeView.cs` aliases `TreeView`/`TreeViewItem`/`TreeViewState` to their `<int>` generics; TMP examples `TMP_TextSelector_B.cs` and `VertexZoom.cs` use `Vector4[]` UVs; Zenject `ListPool<T>`, `HashSetPool<T>` and `DictionaryPool<TKey,TValue>` no longer carry `[RuntimeInitializeOnLoadMethod]` (Unity 6.5 rejects it in generic classes; it never ran there).

### Code style
- **Microsoft C# style.** Private fields are `_camelCase`; `readonly` wherever possible. Braces on their own lines (Allman). Prefer explicit types for locals, loop variables and `out` declarations; some existing code uses `var` — don't churn it, but don't add more. Use expression-bodied members (`=>`) for one-liners.
- **Member order inside a type:** constants/`static readonly` → serialized/private fields → properties → events/Actions → constructor → public methods → private methods. Mirror a neighbouring class.
- Inspector fields use `[SerializeField] private` grouped with Unity `[Header]` attributes, as in the vision meshes and detectors. **No Odin Inspector:** it was removed so the code needs no paid plugins; editor buttons go into small custom editors in `Assets/Code/Editors`.
- **No defensive null-checks.** Don't guard serialized/injected references just in case — a missing prefab, unassigned inspector field or forgotten binding should throw loudly. Check for null only when it is a real, expected state (for example "no target visible").
- **Extensions go in `Assets/Code/Utilities/Extensions`** as `*Extensions` classes (create the folder when the first one is needed).
- **Editor-only API in runtime code** must be wrapped in `#if UNITY_EDITOR` (see the gizmos in `VisionField`, `VisionFieldMesh` and `VisionFieldDetector`). Methods used at runtime must stay outside those blocks.

### Core patterns
- **Service-per-feature, interface-first:** `IFooService` + `FooService`, constructor-injected by Zenject and registered in `BootstrapInstaller` (app-wide) or `GameInstaller` (scene-level). No service locators or static singletons for runtime logic.
- **Factories** derive from `Code.Infrastructure.Factory.Factory`, take `IInstantiator`, load from `Resources` and return the component. **Providers** (`IPlayerProvider`, `IEnemyProvider`, `ICameraProvider`) hold runtime references created by `GameStarter` and are cleared in `Dispose()`.
- **New vision shape** = a `VisionShape` subclass (`[Serializable]`, an outline and a `Contains` that agree, `GetParameterHash`) + a prefab with `VisionField` (that shape), `VisionFieldMesh` and `VisionFieldDetector` in `Assets/VisionField/Resources/VisionField/` (created in the Editor) + a new `VisionType` value whose name equals the prefab name. Append new enum values at the end to keep the dropdown order stable. Add the shape to `VisionShapeTests.Shapes`, `VisionPrefabTests.ExpectedShapes` and `VisionMeshGeometryTests.ExpectedBoundsXZ`. Renaming a shape's serialized fields or classes breaks the prefabs' `SerializeReference` data — migrate them through the Editor.
- **Async = UniTask** for new code (not `Task` or coroutines). Tie long-running loops on MonoBehaviours to `GetCancellationTokenOnDestroy()`, as `WeaponAI` does.
- **Performance:** vision meshes only raycast when an obstacle is within reach (one ray per outline point); detectors run 10 times a second with at most three line-of-sight rays per candidate inside the shape. Keep per-frame paths allocation-free. Avoid per-frame allocations in these paths and keep ray counts configurable.

### UI
- Game UI is **uGUI + TextMesh Pro**, built from prefabs in `Assets/Resources/UI`. It follows a View/Presenter split: the view (`LevelView`) only reads inputs and displays; the presenter (`LevelPresenter`) converts inputs and calls services. Follow this for new UI.
- Editor tools use IMGUI: `EditorWindow`, custom editors and property drawers. There is no UI Toolkit in the project.

### Rendering
- **URP 17.5 Forward (Universal Renderer).** Pipeline asset: `Assets/Resources/URP/URP Asset.asset` (renderer `URP Asset_Renderer`). Depth texture, opaque texture and HDR are off; main light shadows are on. Don't turn on extra passes without asking.
- Project shaders live in `Assets/VisionField/Resources/VisionField/Shaders` (loaded by `Resources` as `VisionField/Shaders/<name>`, so they ship in builds): `VisionCone.shader`, `VisionOccluderSlice.shader`, `VisionPolarOcclusion.shader` and the shared `VisionOcclusionCommon.hlsl` (whose `VISION_MAX_CONES` must equal `VisionOcclusion.MaxCones`). The slice and polar passes need shader model 4.5 / 3.5 (raw buffers). The only other shader in `Assets/ResourcesStatic` is the Cartoon FX particle shader. New handwritten shaders should use the `"RenderPipeline" = "UniversalPipeline"` tag, `HLSLPROGRAM`, URP ShaderLibrary includes and `CBUFFER_START(UnityPerMaterial)`. No Shader Graph unless asked.
- The vision material is `Assets/VisionField/Materials/VisionCone_mat.mat` (`VisionField/Cone`); Vision renderers disable shadows, probes and occlusion on purpose.

### Platform
- No target platform is pinned in the repository (the active build target is local `Library` state). Ask before platform-specific optimisation work.

### Testing
- Tests live in `Assets/Tests/EditMode` (`Tests.EditMode`, 201 tests) and `Assets/Tests/PlayMode` (`Tests.PlayMode`, 21 tests); both reference `Game`, `SinlessDevil.Vision`, `Zenject`, `UniTask` and TMP with explicit `nunit.framework.dll` and DOTween precompiled references.
- EditMode covers prefab wiring, shape types and layer masks, shape formula vs. drawn outline agreement (`VisionShapeTests`), mesh geometry (valid and upward triangles, full shape, wall clipping, circle sector area), detector-vs-mesh agreement (inside seen, outside ignored, walls block, nearest wins, events), Resources/scenes integrity, Zenject bindings, HUD input parsing, GPU occlusion vs. physics raycasts in the sandbox and on the real Game level (`VisionOcclusionTests`, reads the atlas back with `AsyncGPUReadback`, logs `[Occlusion] …`), the final cone pixels rendered from above (`VisionConeShaderTests`: an unblocked field reaches its corners, tips and arc top), pure shape math (`VisionShapeMathTests`) and a 50-observer detection load test (`[Category("Performance")]`, logs `[Load] …`). Geometry and detector tests spawn objects around `(5000, 200, 5000)` in the open scene and destroy them afterwards.
- PlayMode covers Boot → Game, `PlayLevel` for every shape, restarting a level, the full demo path per shape (speed 6, time scale 4; logs `[Demo] <shape>: killed N/15`), `PlayerMover`, reloading Game while the weapon aims, and a 50-cone GPU occlusion cost test (`[Category("Performance")]`).
- Run the relevant suites after changes to vision, detection, weapon or level code. Unit tests for new features are per-task: ask whether they are wanted.

### Level lifecycle
- `LevelController.PlayLevel` is a restart: it cancels the running path, releases the previous detector (`Player.ClearTargetDetector` also resets `WeaponAI`), destroys the previous vision prefab, revives all enemies, then spawns the new vision and starts moving.
- The path is `LevelPathMover.GetWorldPoints()` in reverse order (the authored points are local to the mover). Don't mutate `Points` at runtime.
- The HUD number is the movement **speed**; `LevelPresenter` clamps it to at least `0.1` and `PlayerMover.MoveAlongPath` throws on non-positive speed.

### Working in this repo (agent constraints)
- **Edit code files directly** — `.cs`, `.asmdef`, and `.shader`/`.hlsl` you own. Read anything (`.meta`, `.asset`, `.prefab`, `.unity`, `.mat`) to understand the project, but change Unity-serialized assets (scenes, prefabs, materials, project settings) through the Editor — the Unity CLI/MCP commands or the user — not by hand-editing YAML, unless the user explicitly asks.
- **`.meta` / GUID hygiene.** Never hand-author `.meta` files or invent GUIDs. When moving, renaming or deleting a file, move/delete its `.meta` alongside it. A new `.cs` gets its `.meta` when Unity reimports it.
- **Verify in the Editor.** After code changes run `unity recompile` and the relevant test suites when the Editor is connected. If it isn't, say the change is written but unverified, and what the user should run.
- Saving in Unity 6.5 rewrites older assets with new fields (for example `m_MeshLodInfo`, quoted `propertyPath`s). That noise is expected; don't save scenes or prefabs you didn't need to change.
- Keep changes scoped to the task. Report which checks ran and what still needs Editor, device or visual verification.
