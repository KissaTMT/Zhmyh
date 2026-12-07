Shader "ArtForms/FlatDeform"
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            static const float EdgeEpsilon = 1e-12;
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
                float2 palette : TEXCOORD2;
                float4 keyWeights : TEXCOORD3;
            };

            int IndexOf(float value)
            {
                return (int)(value + SampleCenter);
            }

            float3 KeyDelta(int index)
            {
                float width = max(_VertTexW, 1.0);
                float height = max(_KeyTexH, 1.0);
                float u = (index + SampleCenter) / width;
                float3 delta = 0;
                delta += SAMPLE_TEXTURE2D_LOD(_KeyTex, sampler_KeyTex, float2(u, (_KeyIndex.x + SampleCenter) / height), 0).xyz * _KeyWeight.x;
                delta += SAMPLE_TEXTURE2D_LOD(_KeyTex, sampler_KeyTex, float2(u, (_KeyIndex.y + SampleCenter) / height), 0).xyz * _KeyWeight.y;
                delta += SAMPLE_TEXTURE2D_LOD(_KeyTex, sampler_KeyTex, float2(u, (_KeyIndex.z + SampleCenter) / height), 0).xyz * _KeyWeight.z;
                delta += SAMPLE_TEXTURE2D_LOD(_KeyTex, sampler_KeyTex, float2(u, (_KeyIndex.w + SampleCenter) / height), 0).xyz * _KeyWeight.w;
                return delta;
            }

            float3 Deformed(float3 vertex, int index)
            {
                float3 position = vertex;

                if (_UseKeys > SampleCenter)
                    position += KeyDelta(index);
                else if (_UseVertEdit > SampleCenter)
                    position += SAMPLE_TEXTURE2D_LOD(_VertTex, sampler_VertTex, float2((index + SampleCenter) / max(_VertTexW, 1.0), SampleCenter), 0).xyz;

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

            float BoundaryStroke(float2 meshPos, uint primitiveId)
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

                float meshPerPixel = max(length(fwidth(meshPos)), 1e-5);
                return saturate((_OutlineWidth - dist) / meshPerPixel);
            }

            float LiveStroke(float rim, float2 meshPos, uint primitiveId)
            {
                float rimDelta = fwidth(rim);

                if (rimDelta > RimDeltaMin)
                {
                    float meshPerPixel = max(length(fwidth(meshPos)), 1e-5);
                    float distanceToEdge = (1.0 - rim) * meshPerPixel / rimDelta;
                    return saturate((_OutlineWidth - distanceToEdge) / meshPerPixel);
                }

                if (rim < SampleCenter)
                    return 0;

                return BoundaryStroke(meshPos, primitiveId);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                float3 position = Deformed(input.positionOS.xyz, (int)input.vertexId);
                output.meshPos = position.xy;
                output.rim = length(input.normal);
                output.palette = _PaletteUv.xy;
                output.keyWeights = _KeyWeight;
                output.positionCS = TransformObjectToHClip(position);
                return output;
            }

            float4 frag(Varyings input, uint primitiveId : SV_PrimitiveID) : SV_Target
            {
                float4 fill = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.palette);
                float stroke = LiveStroke(input.rim, input.meshPos, primitiveId);
                float3 color = lerp(fill.rgb, float3(0, 0, 0), stroke);
                color += input.keyWeights.xyz * 0;
                return float4(color, 1);
            }
            ENDHLSL
        }
    }
}
