# Vision Field — guide for AI coding agents

Read this before integrating or changing the Vision Field package. It describes what is in the folder, the public API, and step-by-step recipes. Humans: see `README.md`.

## What this package does

A **vision field** is a 2D shape lying on the observer's local XZ plane (`x` = right, `z` = forward, `y` ignored). The same shape is used three ways:

1. **Drawn**: a static triangle-fan mesh from the shape's fan centre to its outline (`VisionFieldMesh`).
2. **Hidden behind walls**: on the GPU, once per frame for all fields (`VisionOcclusion` + the `VisionField/Cone` shader). The mesh never changes.
3. **Detecting**: analytic test of each candidate against the shape, then line-of-sight raycasts (`VisionFieldDetector`).

Because drawing and detection share one shape object, a target is detected exactly when it stands in the visible area.

## Requirements and assemblies

- Unity 6 (tested on 6000.5.3f1) with **URP**. No third-party dependencies.
- Runtime assembly: `SinlessDevil.Vision` (`Runtime/SinlessDevil.Vision.asmdef`). If the project's code lives in its own `.asmdef`, add `SinlessDevil.Vision` to its references. Code in `Assembly-CSharp` sees it automatically.
- Editor assembly: `SinlessDevil.Vision.Editor` (inspector only; never reference it from runtime code).
- Namespaces: `SinlessDevil.Vision` (components), `SinlessDevil.Vision.Shapes` (shapes), `SinlessDevil.Vision.Occlusion` (GPU pass).

## File map

| Path | Contents |
|---|---|
| `Runtime/VisionField.cs` | `VisionField` component: holds the shape (`[SerializeReference] VisionShape`), local↔world helpers |
| `Runtime/VisionFieldMesh.cs` | `VisionFieldMesh` component and `VisionOcclusionMode` enum |
| `Runtime/VisionFieldDetector.cs` | `VisionFieldDetector` component: finds the nearest visible `VisionTarget`, raises events |
| `Runtime/VisionTarget.cs` | `VisionTarget` marker component for anything that can be seen |
| `Runtime/Shapes/VisionShape.cs` | Abstract `VisionShape` and the six shapes |
| `Runtime/Shapes/VisionShapeMath.cs` | Pure point-in-shape formulas |
| `Runtime/Occlusion/VisionOcclusion.cs` | Static GPU occlusion: wall slice mask → polar distance atlas, up to 64 fields |
| `Editor/VisionShapeDrawer.cs` | Shape type dropdown in the inspector |
| `Editor/VisionFieldMeshEditor.cs` | **Rebuild** button |
| `Resources/VisionField/<Name>.prefab` | One ready prefab per shape: `VisionCircle`, `VisionSquare`, `VisisonRhombus` (sic), `VisionArrow`, `VisionOffsetTriangle`, `VisionHalfEllipse` |
| `Resources/VisionField/Shaders/` | `VisionCone.shader` (`VisionField/Cone`), `VisionOccluderSlice.shader`, `VisionPolarOcclusion.shader`, `VisionOcclusionCommon.hlsl` |
| `Materials/VisionCone_mat.mat` | Default cone material |

The prefabs and shaders sit in `Resources` so they can be loaded by name (`Resources.Load<GameObject>("VisionField/VisionCircle")`) and so the hidden occlusion shaders are included in builds. Do not move the shaders out of `Resources/VisionField/Shaders/`: `VisionOcclusion` loads them from there. The prefabs may be moved.

## Components

Every field is **one GameObject** with `VisionField`, `VisionFieldMesh`, `VisionFieldDetector`, `MeshFilter`, `MeshRenderer`. The GameObject's transform is the observer: parent it to a character's head or body and it follows.

### `VisionField`
- `VisionShape Shape { get; set; }` — the shape. Changing it (or its parameters) rebuilds the mesh automatically.
- `Vector3 FanCenterWorld` — where the fan and line-of-sight rays start.
- `float WorldReach` — farthest point of the shape, in world units (includes scale).
- `Vector3 ToWorld(Vector2 local)`, `Vector2 ToLocal(Vector3 world)`.

### `VisionFieldMesh`
- Inspector: `Cone Material`, `Sort Order`, `Occlusion Mode`, `Obstacle Mask`, `Raycast Offset` (how far the edge stays in front of a wall), `Is Show Debug`.
- `VisionOcclusionMode OcclusionMode { get; set; }` — `Gpu` (default, per-pixel), `CpuRaycasts` (clips vertices with one ray per outline point; fallback for devices without shader model 4.5), `None`.
- `void Rebuild()` — rebuild now (normally automatic).

### `VisionFieldDetector`
- Inspector: `Target Mask`, `Obstacle Mask`, `Detection Interval` (seconds, default 0.1, 0 = every frame), optional height window (`Use Height Window`, `Height Below`, `Height Above`, relative to the observer), `Is Show Debug`.
- `Action<VisionTarget> OnTargetDetected` — fired when the nearest visible target changes to a new target.
- `Action<VisionTarget> OnTargetLost` — fired with the previous target when it is no longer the nearest visible one (including when nothing is visible).
- `VisionTarget CurrentTarget` — the nearest visible target or `null`.
- Only the **nearest** visible target is reported. For "all visible targets", see the recipe below.

### `VisionTarget`
- Empty marker component. Found with `GetComponentInParent<VisionTarget>()` from each collider, so the collider may be on a child.
- Derive from it to attach game data (`public class Enemy : VisionTarget { … }`), then cast in the event handler: `if (target is Enemy enemy) …`.

### Shapes (`SinlessDevil.Vision.Shapes`)
All are `[Serializable]`, have a parameterless constructor and settable properties, plus `Segments` (outline resolution).

| Class | Properties | Notes |
|---|---|---|
| `CircleShape` | `Range`, `Angle` (≤ 360) | Sector centred on forward |
| `RectangleShape` | `Width`, `Height` | Centred on the observer |
| `RhombusShape` | `SideLength`, `AngleDegrees` (10–170) | Centred on the observer |
| `ArrowShape` | `Width`, `Height`, `TiltAngle` (−45–45) | Triangle with its base through the observer |
| `OffsetTriangleShape` | `Width`, `Height`, `CenterOffset` | Fan from `CenterOffset` to a straight far edge |
| `HalfEllipseShape` | `Width`, `Height`, `PreLength`, `Length`, `CenterOffset` | Fan from `CenterOffset` to an arched far edge |

Creating one in code: `field.Shape = new CircleShape { Range = 8f, Angle = 90f };`

## Recipes

### Add vision to an existing character
1. Instantiate a prefab from `Resources/VisionField/` as a child of the character, at eye height, facing the character's forward.
2. Set `Target Mask` on the detector to the layer(s) of things to see; set `Obstacle Mask` on both the mesh and the detector to the wall layers.
3. Make sure the character's own colliders are **not** on any layer in `Obstacle Mask` (give them their own layer), otherwise the field is cut by its owner.
4. Add `VisionTarget` (or a subclass) to every seeable object; put its collider on a `Target Mask` layer.
5. Subscribe to `OnTargetDetected` / `OnTargetLost` in `OnEnable`, unsubscribe in `OnDisable`.

### React with game logic
Keep game rules out of the package. Write a small component in the game's code that listens to the detector and calls the game's own systems (alarm, AI state, weapon). The demo's `VisionAI` does exactly this for a turret.

### Get every visible target, not just the nearest
The detector reports one target. For all of them, reuse the shape: `OverlapSphereNonAlloc` over `field.WorldReach` on the target mask, keep candidates where `field.Shape.Contains(field.ToLocal(position))` is true, then raycast from `field.FanCenterWorld` on the obstacle mask. Avoid allocations in per-frame code.

### Add a new shape
Subclass `VisionShape` (`[Serializable]`, parameterless constructor) and implement `IsClosedLoop`, `ReachRadius`, `Contains(Vector2)`, `GetOutlinePoint(float t)` (t in 0–1) and `GetParameterHash()`. Override `FanCenter` if the fan does not start at the observer, and `SegmentMultiple` for polygons so corners are sampled. **`Contains` and the outline must describe the same area** — the outline is what is drawn, `Contains` is what detects. The shape then appears in the inspector dropdown automatically.

### Tune the look
Edit `Materials/VisionCone_mat` (or a copy): base, edge and wave colours, edge width, occlusion softness (`Soft Edge`), centre fade, wave spacing, speed and width.

## Rules and pitfalls

- Renaming a shape class or its serialized fields breaks saved prefabs/scenes (`SerializeReference`). Use `[UnityEngine.Scripting.APIUpdating.MovedFrom]` when moving or renaming.
- `VISION_MAX_CONES` in `VisionOcclusionCommon.hlsl` must equal `VisionOcclusion.MaxCones` (64).
- GPU occlusion runs in `RenderPipelineManager.beginContextRendering`. In batch mode or tests no camera renders: call `VisionOcclusion.RenderImmediately()` before reading the result.
- The occlusion slice is taken at the cones' **average** eye height: walls lower or higher than that slice do not block. Cones on very different floors share one slice.
- Trigger colliders never block. Box, sphere, capsule and mesh colliders do (mesh colliders are read from their GPU mesh buffers).
- Keep per-frame code allocation-free; the detector runs every `Detection Interval`, staggered randomly between observers.

## Verify an integration

1. Enter Play Mode with the field selected: the yellow gizmo is the outline, green/red lines are free/blocked rays (CPU mode), cyan marks the current target.
2. Walk a `VisionTarget` into the field: `OnTargetDetected` fires once; out of the field or behind a wall: `OnTargetLost` fires once.
3. The field's pixels disappear behind walls on the obstacle mask. If nothing is hidden, check that `Occlusion Mode` is `Gpu`, the wall's layer is in `Obstacle Mask`, and the wall is not a trigger.
