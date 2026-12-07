// Builds the polar occlusion atlas: one row per vision cone, one column per world angle (-PI..PI).
// Each texel holds the distance from the cone's fan centre to the first obstacle in the slice mask
// along that angle, or the cone's reach when nothing blocks it.
Shader "Hidden/VisionField/PolarOcclusion"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "PolarOcclusion"
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VisionOcclusionCommon.hlsl"

            TEXTURE2D(_VisionOccluderMask);
            SAMPLER(sampler_point_clamp);

            float4 _VisionOccluderRegion;

            static const int MarchSteps = 128;
            static const int RefineSteps = 5;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(uint vertexID : SV_VertexID)
            {
                Varyings output;
                float2 uv = float2((vertexID << 1) & 2, vertexID & 2);
                float4 positionCS = float4(uv * 2.0 - 1.0, 0.0, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                positionCS.y = -positionCS.y;
                #endif

                output.positionCS = positionCS;
                output.uv = uv;
                return output;
            }

            bool IsBlocked(float2 pointXZ)
            {
                float2 uv = (pointXZ - _VisionOccluderRegion.xy) * _VisionOccluderRegion.w;
                if (any(uv < 0.0) || any(uv > 1.0))
                    return false;

                return SAMPLE_TEXTURE2D_LOD(_VisionOccluderMask, sampler_point_clamp, uv, 0).r > 0.5;
            }

            float Frag(Varyings input) : SV_Target
            {
                int coneIndex = (int)floor(input.uv.y * _VisionOcclusionParams.x);
                float4 cone = _VisionConeOrigins[coneIndex];
                float reach = cone.w;
                if (reach <= 0.0)
                    return 0.0;

                float angle = input.uv.x * TWO_PI - PI;
                float2 direction = float2(cos(angle), sin(angle));
                float stepLength = reach / MarchSteps;

                [loop]
                for (int i = 1; i <= MarchSteps; i++)
                {
                    if (!IsBlocked(cone.xz + direction * (i * stepLength)))
                        continue;

                    float low = (i - 1) * stepLength;
                    float high = i * stepLength;

                    [unroll]
                    for (int r = 0; r < RefineSteps; r++)
                    {
                        float middle = (low + high) * 0.5;
                        if (IsBlocked(cone.xz + direction * middle))
                            high = middle;
                        else
                            low = middle;
                    }

                    return low;
                }

                return reach;
            }
            ENDHLSL
        }
    }
}
