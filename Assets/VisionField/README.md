# Vision Field

Field-of-view for Unity: a vision shape that is **drawn** (a mesh hidden behind walls) and **detects** targets with the same geometry, so what the player sees is exactly what the AI sees.

- Six shapes: circle / sector, rectangle, rhombus, arrow, offset triangle, half ellipse.
- Walls hide the field per pixel on the GPU; 50 cones cost about 0.9 ms CPU and 0.16 ms GPU per frame.
- Detection: shape formula plus up to three line-of-sight rays, 10 times a second; the nearest visible target wins.
- Two events: `OnTargetDetected` and `OnTargetLost`.

**Requirements:** Unity 6 (tested on 6000.5.3f1) with URP. No other packages.

## Quick start

1. Drag a prefab from `VisionField/Resources/VisionField/` into the scene (for example `VisionCircle`). It looks along its blue (forward) axis.
2. On **Vision Field Detector** set **Target Mask** (the layers of the things it should see) and **Obstacle Mask** (walls). Set the same **Obstacle Mask** on **Vision Field Mesh**.
3. Add **Vision Target** to every object that can be seen. Its collider must be on a layer in **Target Mask**; the collider can be on the same object or a child.
4. Subscribe to the events:

```csharp
using SinlessDevil.Vision;
using UnityEngine;

public class Guard : MonoBehaviour
{
    [SerializeField] private VisionFieldDetector _detector;

    private void OnEnable()
    {
        _detector.OnTargetDetected += HandleDetected;
        _detector.OnTargetLost += HandleLost;
    }

    private void OnDisable()
    {
        _detector.OnTargetDetected -= HandleDetected;
        _detector.OnTargetLost -= HandleLost;
    }

    private void HandleDetected(VisionTarget target) => Debug.Log($"Seen: {target.name}");

    private void HandleLost(VisionTarget target) => Debug.Log($"Lost: {target.name}");
}
```

Keep the observer's own colliders off the Obstacle Mask layers, or its field will be cut by its own body.

## Making your own field

Add **Vision Field Mesh** to an empty object (it adds `VisionField`, `MeshFilter` and `MeshRenderer`), pick a shape in the **Shape** dropdown of **Vision Field**, assign `Materials/VisionCone_mat`, then add **Vision Field Detector**. The mesh updates in the Scene view as you edit; **Rebuild** forces it.

## Files

| Path | What it is |
|---|---|
| `Runtime/` | Components and logic (assembly `SinlessDevil.Vision`) |
| `Editor/` | Inspector for shapes and the Rebuild button (assembly `SinlessDevil.Vision.Editor`) |
| `Resources/VisionField/*.prefab` | Ready-made fields, one per shape |
| `Resources/VisionField/Shaders/` | The cone shader and the GPU occlusion passes (in `Resources` so they ship in builds) |
| `Materials/VisionCone_mat.mat` | Material for the cone (colours, glow, waves) |
| `AGENTS.md` | Integration guide written for AI coding agents |

## Limits

- One wall cross-section is shared by all cones (at their average eye height): cones on very different floors share it.
- Up to 64 cones are hidden behind walls on the GPU; more are drawn without occlusion and a warning is logged.
- GPU occlusion needs shader model 4.5 (DX11/12, Vulkan, Metal, GLES 3.1+). On weaker devices set **Occlusion Mode** to `CpuRaycasts`.
- Trigger colliders never block vision.

Source, demo and tests: https://github.com/SinlessDevil/VisionFieldMesh · MIT licence.
