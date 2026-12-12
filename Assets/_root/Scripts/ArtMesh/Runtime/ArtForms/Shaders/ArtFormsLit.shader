Shader "ArtFormsLit"
{
    Properties
    {
        _MainTex ("Palette sheet", 2D) = "white" {}
        _PaletteUv ("Palette texel center", Vector) = (0.5, 0.5, 0, 0)
        _OutlineWidth ("Outline width", Float) = 0.1

        [HideInInspector] _Scale ("View scale", Vector) = (1, 1, 1, 0)
        [HideInInspector] _Offset ("View offset (z = depth)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _VertTex ("Vertex deltas (xyz)", 2D) = "black" {}
        [HideInInspector] _KeyTex ("View key deltas", 2D) = "black" {}
        [HideInInspector] _VertTexW ("Vertex deltas width", Float) = 1
        [HideInInspector] _KeyTexH ("View key rows", Float) = 1
        [HideInInspector] _UseVertEdit ("Use vertex deltas", Float) = 0
        [HideInInspector] _UseKeys ("Use view keys", Float) = 0
        [HideInInspector] _KeyIndex ("Key rows", Vector) = (0, 0, 0, 0)
        [HideInInspector] _KeyWeight ("Key weights", Vector) = (0, 0, 0, 0)
        [HideInInspector] _ArtTriangleCount ("Outline triangles", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
            "DisableBatching" = "True"
        }
        ZWrite On

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma shader_feature_local _USE_VERT_EDIT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_root/Scripts/ArtMesh/Runtime/ArtMeshMoonlight.hlsl"

            static const float EdgeEpsilon = 1e-12;
            static const float PixelEpsilon = 1e-5;
            static const float OutlineFar = 1e9;
            static const float RimDeltaMin = 1e-4;
            static const float SampleCenter = 0.5;
            static const int EdgeBC = 1;
            static const int EdgeCA = 2;
            static const int EdgeAB = 4;

            StructuredBuffer<float4> _ArtVertices;
            StructuredBuffer<float4> _ArtTriangles;

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_VertTex);
            SAMPLER(sampler_VertTex);
            TEXTURE2D(_KeyTex);
            SAMPLER(sampler_KeyTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _PaletteUv;
                float4 _Scale;
                float4 _Offset;
                float4 _KeyIndex;
                float4 _KeyWeight;
                float _VertTexW;
                float _KeyTexH;
                float _UseVertEdit;
                float _UseKeys;
                float _OutlineWidth;
                float _ArtTriangleCount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 normal : TEXCOORD0;
                uint vertexId : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 meshPos : TEXCOORD0;
                float rim : TEXCOORD1;
            };

            int IndexOf(float value)
            {
                return (int)(value + SampleCenter);
            }

            float3 KeyTexel(int index, int row)
            {
                return LOAD_TEXTURE2D(_KeyTex, int2(index, row)).xyz;
            }

            float3 KeyDelta(int index)
            {
                float3 delta = 0;

                if (_KeyWeight.x > 0)
                    delta += KeyTexel(index, (int)_KeyIndex.x) * _KeyWeight.x;

                if (_KeyWeight.y > 0)
                    delta += KeyTexel(index, (int)_KeyIndex.y) * _KeyWeight.y;

                if (_KeyWeight.z > 0)
                    delta += KeyTexel(index, (int)_KeyIndex.z) * _KeyWeight.z;

                if (_KeyWeight.w > 0)
                    delta += KeyTexel(index, (int)_KeyIndex.w) * _KeyWeight.w;

                return delta;
            }

            float3 Deformed(float3 vertex, int index)
            {
                float3 position = vertex;

                if (_UseKeys > SampleCenter)
                    position += KeyDelta(index);
#if defined(_USE_VERT_EDIT)
                else if (_UseVertEdit > SampleCenter)
                    position += LOAD_TEXTURE2D(_VertTex, int2(index, 0)).xyz;
#endif

                return position * _Scale.xyz + _Offset.xyz;
            }

            float2 DeformedXY(int index)
            {
                float4 vertex = _ArtVertices[index];
                return Deformed(float3(vertex.x, vertex.y, vertex.z), index).xy;
            }

            float LineDistance(float2 sample, float2 origin, float2 destination)
            {
                float2 span = destination - origin;
                float lengthSq = dot(span, span);

                if (lengthSq <= EdgeEpsilon)
                    return length(sample - origin);

                float cross = span.x * (sample.y - origin.y) - span.y * (sample.x - origin.x);
                return abs(cross) * rsqrt(lengthSq);
            }

            float BoundaryStroke(float2 meshPos, float meshPerPixel, uint primitiveId)
            {
                if (_ArtTriangleCount <= SampleCenter || primitiveId >= (uint)_ArtTriangleCount)
                    return 0;

                float4 corners = _ArtTriangles[primitiveId];
                int mask = IndexOf(corners.w);
                float2 a = DeformedXY(IndexOf(corners.x));
                float2 b = DeformedXY(IndexOf(corners.y));
                float2 c = DeformedXY(IndexOf(corners.z));
                float dist = OutlineFar;

                if ((mask & EdgeBC) != 0)
                    dist = min(dist, LineDistance(meshPos, b, c));

                if ((mask & EdgeCA) != 0)
                    dist = min(dist, LineDistance(meshPos, c, a));

                if ((mask & EdgeAB) != 0)
                    dist = min(dist, LineDistance(meshPos, a, b));

                return saturate((_OutlineWidth - dist) / meshPerPixel);
            }

            float LiveStroke(float rim, float rimDelta, float2 meshPos, float meshPerPixel, uint primitiveId)
            {
                if (rimDelta > RimDeltaMin)
                {
                    float distanceToEdge = (1.0 - rim) * meshPerPixel / rimDelta;
                    return saturate((_OutlineWidth - distanceToEdge) / meshPerPixel);
                }

                if (rim < SampleCenter)
                    return 0;

                return BoundaryStroke(meshPos, meshPerPixel, primitiveId);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 position = Deformed(input.positionOS.xyz, (int)input.vertexId);
                output.meshPos = position.xy;
                output.rim = length(input.normal);
                output.positionCS = TransformObjectToHClip(position);
                return output;
            }

            float4 frag(Varyings input, uint primitiveId : SV_PrimitiveID) : SV_Target
            {
                float meshPerPixel = max(length(fwidth(input.meshPos)), PixelEpsilon);
                float rimDelta = fwidth(input.rim);
                float4 fill = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, _PaletteUv.xy);
                float stroke = LiveStroke(input.rim, rimDelta, input.meshPos, meshPerPixel, primitiveId);
                float3 lit = ArtMeshMoonlight(fill.rgb);
                float3 color = lerp(lit, float3(0, 0, 0), stroke);
                return float4(color, 1);
            }
            ENDHLSL
        }
    }
}
