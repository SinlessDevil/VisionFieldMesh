// Draws where the obstacle colliders cross the vision slice plane (the cones' eye height) into a top-down mask.
// Each triangle of a collider mesh is read straight from its GPU buffers; a triangle that crosses the plane
// becomes a thin quad along its intersection segment, every other triangle collapses to nothing. This is exactly
// what a horizontal raycast at eye height can hit, for closed and open meshes alike.
Shader "Hidden/VisionField/OccluderSlice"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "OccluderSlice"
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            ByteAddressBuffer _OccluderVertices;
            ByteAddressBuffer _OccluderIndices;
            uint _OccluderIndex32;
            uint _OccluderIndexStart;
            int _OccluderBaseVertex;
            uint _OccluderVertexStride;
            uint _OccluderPositionOffset;

            // xy = world XZ of the mask's min corner, z = size in metres, w = 1 / size.
            float4 _VisionOccluderRegion;
            float _VisionSliceHeight;
            float _VisionLineHalfWidth;

            uint LoadIndex(uint i)
            {
                uint index = _OccluderIndexStart + i;
                if (_OccluderIndex32 != 0)
                    return _OccluderIndices.Load(index * 4);

                uint word = _OccluderIndices.Load((index * 2) & ~3u);
                return (index & 1u) != 0 ? (word >> 16) : (word & 0xFFFFu);
            }

            float3 LoadPositionWS(uint i)
            {
                uint vertex = (uint)((int)LoadIndex(i) + _OccluderBaseVertex);
                float3 positionOS = asfloat(_OccluderVertices.Load3(vertex * _OccluderVertexStride + _OccluderPositionOffset));
                return TransformObjectToWorld(positionOS);
            }

            void AddCrossing(float3 a, float3 b, inout float2 points[2], inout int count)
            {
                float da = a.y - _VisionSliceHeight;
                float db = b.y - _VisionSliceHeight;
                if ((da < 0.0) == (db < 0.0) || count >= 2)
                    return;

                points[count] = lerp(a.xz, b.xz, da / (da - db));
                count++;
            }

            float4 Vert(uint vertexID : SV_VertexID) : SV_POSITION
            {
                uint triangleIndex = vertexID / 6u;
                uint corner = vertexID % 6u;

                float3 a = LoadPositionWS(triangleIndex * 3u);
                float3 b = LoadPositionWS(triangleIndex * 3u + 1u);
                float3 c = LoadPositionWS(triangleIndex * 3u + 2u);

                float2 points[2] = { float2(0, 0), float2(0, 0) };
                int count = 0;
                AddCrossing(a, b, points, count);
                AddCrossing(b, c, points, count);
                AddCrossing(c, a, points, count);

                if (count < 2)
                    return float4(2.0, 2.0, 2.0, 1.0); // Collapsed: outside the clip volume, zero area.

                float2 segment = points[1] - points[0];
                float segmentLength = max(sqrt(dot(segment, segment)), 1e-5);
                float2 along = segment / segmentLength * _VisionLineHalfWidth;
                float2 across = float2(-along.y, along.x);
                float2 start = points[0] - along;
                float2 end = points[1] + along;

                float2 positionXZ;
                switch (corner)
                {
                    case 0u: positionXZ = start - across; break;
                    case 1u: positionXZ = end - across; break;
                    case 2u: positionXZ = end + across; break;
                    case 3u: positionXZ = start - across; break;
                    case 4u: positionXZ = end + across; break;
                    default: positionXZ = start + across; break;
                }

                float2 uv = (positionXZ - _VisionOccluderRegion.xy) * _VisionOccluderRegion.w;
                float4 positionCS = float4(uv * 2.0 - 1.0, 0.5, 1.0);
                #if UNITY_UV_STARTS_AT_TOP
                positionCS.y = -positionCS.y;
                #endif
                return positionCS;
            }

            half4 Frag() : SV_Target
            {
                return half4(1, 1, 1, 1);
            }
            ENDHLSL
        }
    }
}
