using UnityEngine;

namespace SinlessDevil.Vision
{
    /// <summary>
    /// Marks an object a <see cref="VisionFieldDetector"/> can see. Put it on the object (or a parent of its collider),
    /// put the collider on a layer in the detector's Target Mask, and subscribe to the detector's events.
    /// Derive from it to add your own behaviour, as the demo's <c>Enemy</c> does.
    /// </summary>
    [DisallowMultipleComponent]
    public class VisionTarget : MonoBehaviour
    {
    }
}
