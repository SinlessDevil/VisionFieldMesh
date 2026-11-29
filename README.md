# 🧠 Vision Field System for Unity

**VisionFieldMesh** is a modular field-of-view (FOV) system for Unity. It combines a procedural vision mesh that is clipped by obstacles with a matching target detector that checks line of sight and raises events when a target enters or leaves the field.

It supports six vision shapes, is configured entirely in the Inspector, and previews in the Scene view outside Play Mode. Use it for enemies, turrets, NPCs, guards, and other AI perception.

<p align="center">
  <a href="https://www.youtube.com/watch?v=nCC7kpRZFMk" target="_blank">
    <img src="https://img.youtube.com/vi/nCC7kpRZFMk/0.jpg" alt="Watch the demo" />
  </a>
</p>

<p align="center">
  <a href="https://www.youtube.com/watch?v=nCC7kpRZFMk" target="_blank">
    <img src="https://img.shields.io/badge/Watch%20on-YouTube-FF0000?style=for-the-badge&logo=youtube&logoColor=white" alt="Watch on YouTube" />
  </a>
</p>

## 📽️ Demo Preview

| Shape | Mesh + Detector pair | Preview |
|---|---|---|
| **Circle / Sector** | `VisionCircleMesh` + `TargetCircleDetector` | ![](https://github.com/user-attachments/assets/1f34bb28-ebc9-4d96-980d-25c04aa4ec32) |
| **Arrow** | `VisionArrowMesh` + `TargetArrowDetector` | ![](https://github.com/user-attachments/assets/3d156c53-6247-4b12-964c-b37761eb8e22) |
| **Half Ellipse** | `VisionHalfEllipseMesh` + `TargetHalfEllipseDetector` | ![](https://github.com/user-attachments/assets/7428179c-7076-4655-a80b-7e3c62c0acfc) |
| **Offset Triangle** | `VisionOffsetTriangleMesh` + `TargetOffsetTriangleDetector` | ![](https://github.com/user-attachments/assets/14311f6b-3cf5-4a4b-8e3b-7f0ded496cf4) |
| **Square** | `VisionSquareMesh` + `TargetSquareDetector` | ![](https://github.com/user-attachments/assets/209ff446-9c2f-40d1-bcf4-e7555e82b437) |
| **Rhombus** | `VisionRhombusMesh` + `TargetRhombusDetector` | ![](https://github.com/user-attachments/assets/7a5720b7-c31b-47d9-b20e-e50b0fe9806c) |

## 📽️ Demo Videos

https://github.com/user-attachments/assets/c0864105-69f8-498b-9de5-39c403db2e54

https://github.com/user-attachments/assets/3f6d499e-c2e4-4b62-b511-3e272ae8206d

https://github.com/user-attachments/assets/8ce44c5d-a9ee-48d7-9dfa-58d729b61d30

## ⚙️ Features

- 🧩 **Procedural vision mesh** for six shapes, rebuilt only when its parameters or transform change.
- 🧱 **Obstacle clipping**: every edge ray is raycast against an obstacle mask, so the field stops at walls.
- 🌗 **`RaycastOffset`** pulls the clipped edge back from surfaces to avoid z-fighting and clipping.
- 🎯 **Target detection** with shape tests, height limits, and line-of-sight raycasts.
- 📣 **Events**: `OnTargetDetected` and `OnTargetLost` fire only when the visible target changes.
- 🧪 **Debug gizmos**: free rays in green, blocked rays in red, rays that hit targets in yellow, and detected targets in cyan.
- 🛠️ **Editor-time preview**: `[ExecuteAlways]` meshes with **Create Mesh** / **Delete Mesh** buttons.
- ♻️ **Extensible**: a new shape is one mesh class, one detector class, and a prefab.

## 🔍 How It Works

Each vision prefab carries two components that work independently:

```mermaid
flowchart LR
    subgraph Prefab["Vision prefab (Resources/VisionCone)"]
        Mesh["BaseVisionMesh subclass<br/>draws the field"]
        Detector["BaseTargetDetector subclass<br/>finds targets"]
    end
    Obstacles[("Obstacle layer")]
    Targets[("Target layer")]
    Mesh -- "edge raycasts" --> Obstacles
    Detector -- "OverlapSphere / shape test" --> Targets
    Detector -- "line-of-sight raycast" --> Obstacles
    Detector -- "OnTargetDetected / OnTargetLost" --> VisionAI
    VisionAI --> WeaponAI["WeaponAI<br/>aim → shoot → idle"]
```

- **`BaseVisionMesh`** owns the `MeshFilter` and `MeshRenderer`. Each subclass builds its outline from `_precision` / `_segments` directions, raycasts each one against `_obstacleMask`, and writes the vertices, triangles, normals and UVs into a dynamic mesh. Shadows, light probes and occlusion are turned off on the renderer.
- **`BaseTargetDetector`** calls `FindVisibleTarget()` in every `Update()`. Subclasses test whether a collider on `_targetMask` is inside their shape and within height limits, then raycast from `_body` against `_obstacleMask`. The base class compares the result with the previous frame and raises `OnTargetLost` and `OnTargetDetected`.

> The mesh and the detector have separate shape parameters (width, height, angle, and so on). Keep them in sync when you tune a prefab.

## 🚀 Quick Start (demo)

1. Open the project in **Unity 2022.3.21f1**.
2. Open `Assets/Scenes/Boot.unity` and enter Play Mode. The boot scene loads `Game.unity` automatically.
3. In the HUD, choose a vision shape from the dropdown, enter a movement value, and press **Start**.
4. The player follows the level path. When an enemy enters the field, the turret aims and fires, and the enemy disappears with a VFX.

## 🧰 Using the System in Your Scene

1. Create a GameObject and add a **vision mesh** component (for example `VisionCircleMesh`). Assign a `MeshFilter`, a `MeshRenderer` and a material (`Assets/Resources/VisionCone/Vision_mat.mat`).
2. Add the **matching detector** (for example `TargetCircleDetector`) and assign `Body` (the transform that looks forward), `Target Mask` and `Obstacle Mask`.
3. Set `Obstacle Mask` on the mesh as well, then press **Create Mesh** to preview it in the Scene view.
4. Enable **Is Show Debug** to see rays and hits as gizmos when the object is selected.
5. Subscribe to the detector events:

```csharp
_detector.OnTargetDetected += enemy => Debug.Log($"🎯 Seen: {enemy.name}");
_detector.OnTargetLost += enemy => Debug.Log($"👀 Lost: {enemy.name}");
```

Targets are found by component: a collider on the target layer must have an `Enemy` component (`Code.Enemy`).

Ready-made prefabs for all six shapes are in `Assets/Resources/VisionCone/`.

## 📐 Shape Parameters

Shared mesh settings (`BaseVisionMesh`): `Obstacle Mask`, `Cone Material`, `Sort Order`, `Precision`.
Shared detector settings (`BaseTargetDetector`): `Target Mask`, `Obstacle Mask`, `Body`, `Is Show Debug`, `Precision`.

| Shape | Main parameters |
|---|---|
| Circle / Sector | `Vision Angle` (up to 360°), `Vision Range`, `Raycast Offset`; detector also has `Height Above` / `Height Below` |
| Arrow | `Width`, `Height`, `Tilt Angle` (−45…45°), `Segments`, `Raycast Offset` |
| Half Ellipse | `Width`, `Height`, `Center Offset`, `Pre Length`, `Length`, `Segments`, `Raycast Offset` |
| Offset Triangle | `Width`, `Height`, `Center Offset`, `Segments`, `Raycast Offset` |
| Square | `Width`, `Height`, `Segments`, `Raycast Offset` |
| Rhombus | `Side Length`, `Angle Degrees` (10…170°), `Segments`, `Raycast Offset` |

## 🏗️ Project Architecture

### Tech stack

| Area | Choice |
|---|---|
| Engine | Unity **2022.3.21f1**, **URP 14.0.10** (Forward; depth/opaque textures and HDR off) |
| Dependency injection | **Zenject / Extenject** (`ProjectContext` + `SceneContext`) |
| Async | **UniTask** |
| Tweens | **DOTween** |
| Inspector & editor tools | **Odin Inspector** (attributes, `OdinEditorWindow`, serialization) |
| UI | **uGUI** + **TextMesh Pro**, View / Presenter split |
| Asset loading | `Resources` through `IInstantiator.InstantiatePrefabResource` |
| Saves | `PlayerPrefs` + Odin JSON serialization |

### Boot and game flow

```mermaid
sequenceDiagram
    participant Boot as Boot.unity
    participant PC as ProjectContext<br/>(BootstrapInstaller)
    participant Game as Game.unity<br/>(GameInstaller)
    participant GS as GameStarter
    participant HUD as LevelView / LevelPresenter
    participant LC as LevelController

    Boot->>PC: Zenject creates ProjectContext
    PC->>PC: bind factories, providers, services
    PC->>PC: StaticDataService.LoadData()
    PC->>Game: SceneManager.LoadScene("Game")
    Game->>GS: Initialize()
    GS->>GS: load or create PlayerData
    GS->>GS: UI root, camera, player, enemies
    GS->>HUD: create GameHud + LevelPresenter
    HUD->>LC: PlayLevel(visionType, value)
    LC->>LC: VisionConeFactory creates the prefab under the player
    LC->>LC: Player.SetBaseTargetDetector → VisionAI
    LC->>LC: PlayerMover.MoveAlongPath(path)
```

- **`BootstrapInstaller`** (on `Assets/Resources/ProjectContext.prefab`) is the app-wide composition root. It binds `PlayerFactory`, `EnemyFactory`, `VisionConeFactory`, `UIFactory`, the camera, player and enemy providers, `PrefsSaveLoadService`, `PersistenceProgressService`, `LevelController` and `StaticDataService`.
- **`GameInstaller`** (on `SceneContext_Game` in `Game.unity`) holds the scene references (player spawn point, enemy spawn points, `LevelPathMover`), binds `GameStarter` and `GameUpdater`, and forwards `Update()` to `GameUpdater`, which drives `CameraFollowing`.
- **`VisionConeFactory`** loads `Resources/VisionCone/<VisionType>`. The `VisionType` enum names must match the prefab names, and the enum order is the HUD dropdown order.
- **`VisionAI`** listens to the detector and drives **`WeaponAI`**, a small UniTask state sequence: idle (bobbing via DOTween) → aim and follow the target → shoot (VFX, `Enemy.SetDead()`) → idle.

### Folder structure

```text
Assets/
├── Code/                         # Game.asmdef (runtime), root namespace "Code"
│   ├── Cameras/                  # CameraFollowing, ICameraProvider
│   ├── Editors/                  # GameEditor.asmdef: path editor, hotkeys, prefab batch tool
│   ├── Enemies/                  # Enemy, EnemyFactory, EnemyProvider
│   ├── Infrastructure/
│   │   ├── BootstrapInstaller.cs # app-wide Zenject installer
│   │   ├── GameInstaller.cs      # Game scene installer
│   │   ├── Factory/              # base Factory, UIFactory
│   │   ├── Services/             # GameStarter, GameUpdater, SaveLoad, PersistenceProgress, StaticData
│   │   └── StaticData/           # ScriptableObject data types
│   ├── Levels/                   # LevelController, LevelPathMover
│   ├── Players/                  # Player, PlayerMover, PlayerFactory, PlayerProvider
│   ├── UI/                       # GameHud, LevelView, LevelPresenter
│   ├── Utilities/Extensions/     # extension methods
│   ├── VisionCone/               # ⭐ the vision system
│   │   ├── Visions/              # BaseVisionMesh + 6 shapes
│   │   ├── Detectors/            # BaseTargetDetector + 6 shapes
│   │   ├── Factory/              # VisionConeFactory, VisionType
│   │   ├── Provider/             # placeholder
│   │   └── VisionAI.cs           # detector → weapon bridge
│   └── Weapon/                   # Weapon (DOTween), WeaponAI (UniTask states)
├── Plugins/                      # Zenject, UniTask, DOTween, Odin Inspector, TextMesh Pro
├── Resources/                    # runtime-loaded prefabs and configs
│   ├── ProjectContext.prefab, SceneContext_*.prefab
│   ├── VisionCone/               # 6 vision prefabs + Vision_mat
│   ├── Player/, Enemies/, UI/    # spawned prefabs
│   ├── StaticData/               # ScriptableObject assets
│   └── URP/                      # URP asset and renderer
├── ResourcesStatic/              # art & VFX: Stickman, Hypercasual Action Props, Cartoon FX, Toony Colors Pro
└── Scenes/                       # Boot.unity, Game.unity
```

### Adding a new vision shape

1. Create `VisionMyShapeMesh : BaseVisionMesh` and implement `GenerateMesh()`. Override `ParamsChanged()` / `CacheParams()` for your parameters.
2. Create `TargetMyShapeDetector : BaseTargetDetector` and implement `FindVisibleTarget()` with the same shape math.
3. In the Editor, create a prefab with both components in `Assets/Resources/VisionCone/`.
4. Add a value to the end of `VisionType` whose name equals the prefab name. It appears in the HUD dropdown automatically.

## 🧑‍💻 Editor Tools

| Tool | Where | What it does |
|---|---|---|
| Level path editor | `LevelPathMover` inspector | Position handles for every path point; add or delete points with hotkeys |
| Level Path Hotkeys Settings | *Tools → Level Path Hotkeys Settings* | Configure the add/delete point keys (default `Q` / `E`) |
| Prefab Batch Editor Window | *Tools → Prefab Batch Editor Window* | Apply a material and renderer settings to a whole prefab hierarchy |
| Create / Delete Mesh | `BaseVisionMesh` inspector (Odin buttons) | Build or remove the vision mesh in Edit Mode |

## 🤖 AI-Assisted Development

The project includes the [AI Unity Pipeline](https://github.com/SinlessDevil/AI-UnityPipeline) setup for coding agents:

| File | Purpose |
|---|---|
| `CLAUDE.md` | Project rules for Claude Code: architecture, conventions, Git style, known issues |
| `AGENTS.md` | The same rules for OpenAI Codex |
| `.claude/skills/feature-cycle` | Implement a feature in a `feature/<name>` branch, verify it in Unity, and leave `Docs/Features/<name>/Status.md` |
| `.claude/skills/chat-notes` | Save a dated summary of a chat to `Docs/` |

The official Unity agent plugin and the Unity MCP connection require Unity 6+, so they are not set up for this Unity 2022.3 project.

## ⚠️ Known Limitations

- `LevelPathMover` calls `UnityEditor` APIs without `#if UNITY_EDITOR`, so player builds don't compile yet. The demo runs in the Editor.
- Pressing **Start** again spawns another vision prefab instead of replacing the current one.
- The HUD value is used as movement **speed**; `0` makes the player never finish the path.
- `LevelPathMover` points are local, but the player uses them as world positions, so keep the path object at the origin.
- A detector reports the first visible target it finds, not the nearest one.

## ✅ Requirements

- Unity **2022.3.21f1** (the pinned version) with **URP 14**
- Odin Inspector (vision components use its attributes and buttons)
- Zenject/Extenject, UniTask and DOTween for the demo game (included in `Assets/Plugins`)

## 📄 License

[MIT](License) © 2025 SinlessDevil
