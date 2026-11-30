// Draws a vision field (the static fan mesh of its shape) and hides the parts behind obstacles using the
// polar occlusion atlas. The cone's atlas row comes from TEXCOORD1.x (-1 = no GPU occlusion).
Shader "VisionField/Cone"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.66, 0.25, 0.25, 0.5)
        _EdgeColor ("Edge Color", Color) = (1, 0.45, 0.45, 0.85)
        _EdgeWidth ("Edge Width (m)", Range(0, 2)) = 0.25
        _SoftEdge ("Occlusion Softness (m)", Range(0.01, 2)) = 0.2
        _CenterFade ("Fade Near Centre (0..1 of radius)", Range(0, 1)) = 0.15
        _WaveColor ("Wave Color", Color) = (1, 0.6, 0.6, 0.35)
        _WaveSpacing ("Wave Spacing (m)", Range(0.1, 20)) = 3
        _WaveSpeed ("Wave Speed (m/s)", Range(0, 20)) = 2
        _WaveWidth ("Wave Width (0..1)", Range(0.01, 1)) = 0.15
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VisionCone"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VisionOcclusionCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                float _EdgeWidth;
                float _SoftEdge;
                float _CenterFade;
                half4 _WaveColor;
                float _WaveSpacing;
                float _WaveSpeed;
                float _WaveWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 cone : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float coneIndex : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.coneIndex = input.cone.x;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // uv.y runs from 0 at the fan centre to 1 on the shape's outline.
                float radial = input.uv.y;
                half4 color = _BaseColor;
                float visibility = 1.0;
                float edge;
                float distanceToCenter;

                int coneIndex = (int)round(input.coneIndex);
                if (coneIndex >= 0 && coneIndex < VISION_MAX_CONES && _VisionConeOrigins[coneIndex].w > 0.0)
                {
                    float occlusion = VisionOcclusionDistance(coneIndex, input.positionWS.xz, distanceToCenter);
                    // The atlas stores the cone's reach where nothing blocks: keep the whole shape there.
                    // The raycast offset only pulls the edge back from an actual wall.
                    float reach = _VisionConeOrigins[coneIndex].w;
                    float limit = occlusion >= reach - VISION_UNBLOCKED_TOLERANCE
                        ? reach + _SoftEdge + 1.0
                        : occlusion - _VisionConeData[coneIndex].x;
                    visibility = saturate((limit - distanceToCenter) / _SoftEdge);
                    clip(visibility - 0.001);

                    // Glow along the shape's own outline and along the occlusion boundary, in metres.
                    float rayLength = distanceToCenter / max(radial, 1e-3);
                    float toOutline = (1.0 - radial) * rayLength;
                    edge = 1.0 - saturate(min(toOutline, limit - distanceToCenter) / max(_EdgeWidth, 1e-3));
                }
                else
                {
                    // No GPU occlusion data (CPU clipping or not registered): glow by the radial coordinate only.
                    distanceToCenter = radial * _WaveSpacing * 4.0;
                    edge = smoothstep(0.9, 1.0, radial);
                }

                color = lerp(color, _EdgeColor, edge * _EdgeColor.a);

                // Waves travelling outwards from the centre.
                float phase = frac(distanceToCenter / _WaveSpacing - _Time.y * _WaveSpeed / _WaveSpacing);
                float wave = smoothstep(1.0 - _WaveWidth, 1.0, phase) * _WaveColor.a;
                color.rgb = lerp(color.rgb, _WaveColor.rgb, wave);
                color.a = saturate(color.a + wave * 0.5);

                color.a *= visibility * smoothstep(0.0, max(_CenterFade, 1e-3), radial);
                return color;
            }
            ENDHLSL
        }
    }
}
