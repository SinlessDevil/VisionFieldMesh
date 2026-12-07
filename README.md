# 🧠 Vision Field System for Unity

**VisionFieldMesh** is a modular field-of-view (FOV) system for Unity. It combines a procedural vision mesh that is hidden behind obstacles with a matching target detector that checks line of sight and raises events when a target enters or leaves the field.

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

| Shape | Class | Preview |
|---|---|---|
| **Circle / Sector** | `CircleShape` | ![](https://github.com/user-attachments/assets/1f34bb28-ebc9-4d96-980d-25c04aa4ec32) |
| **Arrow** | `ArrowShape` | ![](https://github.com/user-attachments/assets/3d156c53-6247-4b12-964c-b37761eb8e22) |
| **Half Ellipse** | `HalfEllipseShape` | ![](https://github.com/user-attachments/assets/7428179c-7076-4655-a80b-7e3c62c0acfc) |
| **Offset Triangle** | `OffsetTriangleShape` | ![](https://github.com/user-attachments/assets/14311f6b-3cf5-4a4b-8e3b-7f0ded496cf4) |
| **Square** | `RectangleShape` | ![](https://github.com/user-attachments/assets/209ff446-9c2f-40d1-bcf4-e7555e82b437) |
| **Rhombus** | `RhombusShape` | ![](https://github.com/user-attachments/assets/7a5720b7-c31b-47d9-b20e-e50b0fe9806c) |

## ⚙️ Features

- **One shape, drawn and detected the same way**: six shapes, each described once and shared by the mesh, the detector and the GPU pass.
- **Cheap detection**: shape formula plus up to three line-of-sight rays, 10 times a second; the nearest visible target wins; optional height limits.
- **GPU occlusion**: walls hide the field per pixel; the mesh never changes, and 50 cones cost about 0.9 ms CPU and 0.16 ms GPU per frame in the Editor.
- **Shader effects**: soft edges at walls, an outline glow and waves travelling outwards from the observer.
- **Events**: `OnTargetDetected` and `OnTargetLost` fire only when the visible target changes.
- **Editor preview and gizmos**: the mesh updates as you edit the shape; gizmos show the outline, clip rays and the current target.
- **Extensible**: a new shape is one `VisionShape` class and a prefab.

## 🔄 What's New

Compared with the first version of the project:

| Area | Before | Now |
|---|---|---|
| Engine | Unity 2022.3 | Unity **6000.5.3f1**, URP 17.5 |
| Shapes | A mesh class and a detector class per shape, each with its own math | One `VisionShape` per prefab, shared by the mesh, the detector and the GPU pass |
| Walls | Mesh vertices clipped by raycasts every frame | Static mesh; walls hidden per pixel on the GPU (raycast clipping kept as a fallback) |
| Detection | Separate per-shape checks | Shape formula + up to 3 line-of-sight rays, 10 times a second, nearest target wins |
| Look | Toony Colors material | `VisionField/Cone` shader: soft wall edges, outline glow, waves |
| Tests | None | 222 EditMode and PlayMode tests, including GPU-vs-physics and rendered-pixel checks |
| Tooling | — | AI Unity Pipeline rules and skills, Unity CLI and MCP |
| Dependencies | Paid assets (Odin Inspector, Toony Colors Pro) and unused template code | No paid assets; unused template code and art removed (about 190 MB smaller) |

Bugs fixed along the way: level restart and path handling, HUD speed parsing (`1.5` and `1,5`), weapon states that kept running after the target was lost or the object was destroyed, shapes cut short at their corners and arc tops, and Unity 6.5 console errors in third-party plugins.

## 🔍 How It Works

Each vision prefab carries one shape and two components that read it:

```mermaid
flowchart LR
    subgraph Prefab["Vision prefab (VisionField package)"]
        Field["VisionField<br/>the shape"]
        Mesh["VisionFieldMesh<br/>draws the field"]
        Detector["VisionFieldDetector<br/>finds targets"]
        Field --> Mesh
        Field --> Detector
    end
    Obstacles[("Obstacle layer")]
    Targets[("Target layer")]
    Occlusion["VisionOcclusion<br/>(GPU, all cones)"]
    Occlusion -- "wall cross-section at eye height" --> Obstacles
    Occlusion -- "polar distance atlas" --> Mesh
    Detector -- "OverlapSphere + shape formula" --> Targets
    Detector -- "line-of-sight raycast" --> Obstacles
    Detector -- "OnTargetDetected / OnTargetLost" --> VisionAI
    VisionAI --> WeaponAI["WeaponAI<br/>aim → shoot → idle"]
```

- **`VisionField`** holds the shape: its outline, its reach and a `Contains(point)` formula. Tests check that the formula and the drawn outline agree.
- **`VisionFieldMesh`** draws a static triangle fan from the shape's centre to its outline with the `VisionField/Cone` shader. `Gpu` mode (default) hides walls per pixel; `CpuRaycasts` is a fallback that clips the vertices.
- **`VisionFieldDetector`** finds candidates with one overlap query, keeps those inside the shape and casts line-of-sight rays only for them. 50 observers watching 50 enemies cost about 0.3 ms per pass.
- **`VisionOcclusion`** does the GPU work once per frame for up to 64 cones. Low boxes below eye height and roofs above it don't block, exactly like a horizontal raycast:

```mermaid
flowchart LR
    Colliders[("Obstacle colliders<br/>around the cones")]
    Slice["1. Slice pass<br/>wall cross-section at eye height<br/>→ 1024² top-down mask"]
    Polar["2. Polar pass<br/>distance to the first wall<br/>→ 512 angles × 64 cones atlas"]
    Cone["3. Cone shader<br/>hides pixels behind walls,<br/>edge glow and waves"]
    Colliders --> Slice --> Polar --> Cone
```

**Limits.** One cross-section is shared by all cones (at their average eye height), so cones on very different floors share it. The mask covers up to 256 m; more spread-out cones get a coarser mask. Up to 64 cones are occluded; more are drawn without occlusion and a warning is logged. Trigger colliders are ignored. The passes need shader model 4.5: DX11/12, Vulkan, Metal, GLES 3.1+.

## 📦 Installation

Download `vision-field-mesh-v1.1.0.unitypackage` from [Releases](https://github.com/SinlessDevil/VisionFieldMesh/releases) and import it (*Assets → Import Package → Custom Package*). It adds one folder, `Assets/VisionField`, with no dependencies besides Unity 6 and URP. `Assets/VisionField/README.md` is a quick start; `Assets/VisionField/AGENTS.md` is a guide an AI coding agent can read to integrate the system into your project.

## 🚀 Quick Start (demo)

1. Open the project in **Unity 6000.5.3f1**.
2. Open `Assets/Scenes/Boot.unity` and enter Play Mode. The boot scene loads `Game.unity` automatically.
3. In the HUD, choose a vision shape, enter a movement speed (units per second) and press **Start**. Pressing it again restarts the level with the selected shape.
4. The player follows the level path. When an enemy enters the field, the turret aims and fires.

## 🧰 Using the System in Your Scene

1. Create a GameObject (it looks along its forward axis) and add **`VisionFieldMesh`** — it adds `VisionField`, `MeshFilter` and `MeshRenderer`. Pick the shape in `VisionField` and assign `VisionField/Materials/VisionCone_mat.mat`.
2. Add **`VisionFieldDetector`** and set `Target Mask` and `Obstacle Mask`; set the same `Obstacle Mask` on the mesh.
3. Enable **Is Show Debug** to see the gizmos when the object is selected.
4. Subscribe to the detector events:

```csharp
_detector.OnTargetDetected += target => Debug.Log($"Seen: {target.name}");
_detector.OnTargetLost += target => Debug.Log($"Lost: {target.name}");
```

A target is any object with a **`VisionTarget`** component whose collider (on it or a child) is on the target layer; derive from `VisionTarget` to attach your own data. Keep the owner's own colliders off the obstacle layers. Ready-made prefabs for all six shapes are in `Assets/VisionField/Resources/VisionField/`.

## 📐 Shape Parameters

| Shape | Parameters |
|---|---|
| Circle / Sector (`CircleShape`) | `Range`, `Angle` (up to 360°) |
| Arrow (`ArrowShape`) | `Width`, `Height`, `Tilt Angle` (−45…45°) |
| Half Ellipse (`HalfEllipseShape`) | `Width`, `Height`, `Pre Length`, `Length`, `Center Offset` |
| Offset Triangle (`OffsetTriangleShape`) | `Width`, `Height`, `Center Offset` |
| Square (`RectangleShape`) | `Width`, `Height` |
| Rhombus (`RhombusShape`) | `Side Length`, `Angle Degrees` (10…170°) |

Every shape also has `Segments` (outline resolution).

- **Mesh** (`VisionFieldMesh`): `Occlusion Mode` (`Gpu`, `CpuRaycasts`, `None`), `Obstacle Mask`, `Raycast Offset` (keeps the edge slightly in front of walls), `Sort Order`.
- **Detector** (`VisionFieldDetector`): `Target Mask`, `Obstacle Mask`, `Detection Interval` (default 0.1 s), optional `Height Below` / `Height Above`.
- **Material** (`VisionField/Cone`): base, edge and wave colours, edge width, occlusion softness, centre fade, wave spacing, speed and width.

## 🏗️ Project Architecture

| Area | Choice |
|---|---|
| Engine | Unity **6000.5.3f1**, **URP 17.5** (Forward) |
| Dependency injection | **Zenject / Extenject** (`ProjectContext` + `SceneContext`) |
| Async and tweens | **UniTask**, **DOTween** |
| Editor tools | Plain Unity IMGUI (no paid plugins) |
| UI | **uGUI 2.5** + **TextMesh Pro**, View / Presenter split |
| Asset loading | `Resources` via Zenject factories |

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
    PC->>Game: SceneManager.LoadScene("Game")
    Game->>GS: Initialize()
    GS->>GS: player data, UI root, camera, player, enemies
    GS->>HUD: create GameHud + LevelPresenter
    HUD->>LC: PlayLevel(visionType, moveSpeed)
    LC->>LC: VisionConeFactory creates the prefab under the player
    LC->>LC: Player.SetTargetDetector → VisionAI
    LC->>LC: PlayerMover.MoveAlongPath(path)
```

`VisionConeFactory` loads `Resources/VisionField/<VisionType>` from the package: the `VisionType` enum names must match the prefab names, and the enum order is the HUD dropdown order. `VisionAI` drives `WeaponAI`, a UniTask state sequence (idle → aim → shoot → idle) where each transition cancels the previous one.

```text
Assets/
├── VisionField/            # THE PACKAGE (what the .unitypackage contains)
│   ├── Runtime/            # SinlessDevil.Vision.asmdef
│   │   ├── VisionField.cs, VisionFieldMesh.cs, VisionFieldDetector.cs, VisionTarget.cs
│   │   ├── Shapes/         # VisionShape + 6 shapes, VisionShapeMath
│   │   └── Occlusion/      # VisionOcclusion: GPU slice mask + polar atlas
│   ├── Editor/             # shape dropdown, Rebuild button
│   ├── Resources/VisionField/  # 6 prefabs + Shaders/
│   ├── Materials/          # VisionCone_mat
│   └── README.md, AGENTS.md, CHANGELOG.md
├── Code/                   # the demo game (Game.asmdef), namespace "Code"
│   ├── VisionCone/         # VisionConeFactory, VisionType, VisionAI (detector → weapon)
│   ├── Infrastructure/     # Zenject installers, factories, services
│   ├── Levels/, Players/, Enemies/, Weapon/, Cameras/, UI/
│   └── Editors/            # demo editor tools (GameEditor.asmdef)
├── Resources/              # demo prefabs, URP asset
├── ResourcesStatic/        # third-party art and VFX
├── Scenes/                 # Boot.unity, Game.unity
└── Tests/                  # EditMode + PlayMode
```

### Adding a new vision shape

1. Create `MyShape : VisionShape` (`[Serializable]`) with its parameters, `ReachRadius`, `Contains(point)`, `GetOutlinePoint(t)` and `GetParameterHash()`. The formula and the outline must describe the same area.
2. In the Editor, create a prefab with `VisionField` (your shape), `VisionFieldMesh` and `VisionFieldDetector` in `Assets/VisionField/Resources/VisionField/`.
3. Add a value to the end of `VisionType` whose name equals the prefab name; it appears in the HUD dropdown.
4. Add the shape to `VisionShapeTests`, `VisionPrefabTests` and `VisionMeshGeometryTests`, then run the tests.

## 🧑‍💻 Editor Tools

| Tool | Where | What it does |
|---|---|---|
| Level path editor | `LevelPathMover` inspector | Handles for every path point; add or delete points with hotkeys |
| Level Path Hotkeys Settings | *Tools → Level Path Hotkeys Settings* | The add/delete keys (default `Q` / `E`) |
| Prefab Batch Editor Window | *Tools → Prefab Batch Editor Window* | Apply a material and renderer settings to a prefab hierarchy |
| Rebuild | `VisionFieldMesh` inspector | Rebuild the vision mesh in Edit Mode |

## 🧪 Tests

222 tests in `Assets/Tests`: **EditMode** (201) covers shapes, prefabs, mesh geometry, detection, GPU occlusion against physics raycasts, the rendered cone pixels and a 50-observer load test; **PlayMode** (21) runs the demo for every shape and measures the cost of 50 GPU-occluded cones.

Run them from *Window → General → Test Runner*, or from a terminal while the Editor is open:

```bash
unity command test run --mode editor --filter Tests.EditMode --filter-type Assembly
unity command test run --mode playmode --filter Tests.PlayMode --filter-type Assembly --async-tests true
```

## 🤖 AI-Assisted Development

The project includes the [AI Unity Pipeline](https://github.com/SinlessDevil/AI-UnityPipeline): project rules for agents in `CLAUDE.md` (Claude Code) and `AGENTS.md` (Codex), the `feature-cycle` and `chat-notes` skills in `.claude/skills`, and the `com.unity.pipeline` package that lets the [Unity CLI](https://docs.unity.com/en-us/unity-cli/use-unity-cli) and MCP drive the open Editor. To connect your own agent, run `unity mcp configure <client> --project-path <path-to-project>`.

## ✅ Requirements

- Unity **6000.5.3f1** with **URP 17.5**.
- Zenject, UniTask and DOTween are included in `Assets/Plugins`; Odin Inspector is no longer needed.

## 📄 License

[MIT](License) © 2025 SinlessDevil
