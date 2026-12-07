# Changelog

## 1.1.0

Rewritten core. Not compatible with 1.0.0 scenes: replace old vision objects with the new prefabs.

- **Standalone package.** Everything lives in `VisionField/` with its own assemblies (`SinlessDevil.Vision`, `SinlessDevil.Vision.Editor`); no Zenject, UniTask, DOTween or Odin required. Unity 6 + URP.
- **One shape for drawing and detection.** The per-shape mesh and detector classes are replaced by three components (`VisionField`, `VisionFieldMesh`, `VisionFieldDetector`) sharing one `VisionShape`.
- **`VisionTarget`.** Detectors see any object with a `VisionTarget` component (or a subclass); events pass `VisionTarget`.
- **GPU occlusion.** Walls hide the field per pixel; the mesh never changes. 50 cones cost about 0.9 ms CPU and 0.16 ms GPU per frame. `CpuRaycasts` mode remains as a fallback.
- **Faster detection.** Shape formula plus up to three line-of-sight rays, 10 times a second, nearest target wins, optional height window.
- **New cone shader.** Soft edges at walls, outline glow, outward waves.
- **Fixes.** Square corners and arc tops are no longer cut short; the offset triangle has a straight far edge.
- **Docs.** `README.md` for people, `AGENTS.md` for AI coding agents.

## 1.0.0

Initial release: six shapes, each with its own mesh and detector component, raycast-based detection, gizmos and events.
