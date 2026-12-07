using SinlessDevil.Vision;
using UnityEngine;

namespace Code.VisionCone.Factory
{
    public interface IVisionConeFactory
    {
        VisionField CreateVisionField(GameObject parent, VisionType visionType);
    }
}