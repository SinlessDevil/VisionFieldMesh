#ifndef VISION_OCCLUSION_COMMON_INCLUDED
#define VISION_OCCLUSION_COMMON_INCLUDED

// Must match VisionOcclusion.MaxCones in C#.
#define VISION_MAX_CONES 64

// An atlas distance this close to the reach means "nothing blocks this direction" (covers RHalf rounding).
#define VISION_UNBLOCKED_TOLERANCE 0.05

// xyz = fan centre in world space, w = reach in metres (0 = unused slot).
float4 _VisionConeOrigins[VISION_MAX_CONES];
// x = raycast offset (how far the edge stays back from an obstacle).
float4 _VisionConeData[VISION_MAX_CONES];
// x = rows in the atlas (max cones), y = angle columns.
float4 _VisionOcclusionParams;

TEXTURE2D(_VisionOcclusionAtlas);
SAMPLER(sampler_linear_repeat);

// Distance from the cone's fan centre to the first obstacle along the direction to worldXZ.
float VisionOcclusionDistance(int coneIndex, float2 worldXZ, out float distanceToCenter)
{
    float2 offset = worldXZ - _VisionConeOrigins[coneIndex].xz;
    distanceToCenter = length(offset);

    float u = atan2(offset.y, offset.x) / TWO_PI + 0.5;
    float v = (coneIndex + 0.5) / _VisionOcclusionParams.x;
    return SAMPLE_TEXTURE2D_LOD(_VisionOcclusionAtlas, sampler_linear_repeat, float2(u, v), 0).r;
}

#endif
