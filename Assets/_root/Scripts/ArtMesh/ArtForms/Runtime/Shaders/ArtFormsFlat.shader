Shader "ArtForms/FlatDeform"
{
    Properties
    {
        _MainTex ("Palette sheet", 2D) = "white" {}
        _PaletteUv ("Palette texel center", Vector) = (0.5, 0.5, 0, 0)

        [HideInInspector] _Scale ("View scale", Vector) = (1,1,1,0)
        [HideInInspector] _Offset ("View offset (z = depth)", Vector) = (0,0,0,0)
        [HideInInspector] _VertTex ("Vertex deltas (xyz)", 2D) = "black" {}
        [HideInInspector] _VertTexW ("Vertex deltas width", Float) = 1
        [HideInInspector] _UseVertEdit ("Use vertex deltas", Float) = 0
        [HideInInspector] _Baked ("Baked mesh", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "DisableBatching"="True" }
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 4.5
            #include "UnityCG.cginc"

            static const float OutlineWidth = 0.1;
            static const float EdgeEpsilon = 1e-12;
            static const float OutlineFar = 1e9;
            static const float RimDeltaMin = 1e-4;
            static const int EdgeBC = 1;
            static const int EdgeCA = 2;
            static const int EdgeAB = 4;

            StructuredBuffer<float4> _ArtVertices;
            StructuredBuffer<float4> _ArtTriangles;
            float _ArtTriangleCount;

            sampler2D _MainTex;
            float4 _PaletteUv;
            float4 _Scale, _Offset;
            float _UseVertEdit, _VertTexW, _Baked;
            sampler2D _VertTex;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 nrm    : TEXCOORD0;
                float2 palette : TEXCOORD1;
                float2 meshPos : TEXCOORD2;
                uint   vid    : SV_VertexID;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 meshPos : TEXCOORD0;
                float rim : TEXCOORD1;
                float2 palette : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            int IndexOf(float value)
            {
                return (int)(value + 0.5);
            }

            float2 DeformedXY(int index)
            {
                float4 vertex = _ArtVertices[index];
                float3 q = float3(vertex.x, vertex.y, vertex.z);

                if (_UseVertEdit > 0.5)
                    q += tex2Dlod(_VertTex, float4((index + 0.5) / _VertTexW, 0.5, 0, 0)).xyz;

                q = q * _Scale.xyz + _Offset.xyz;
                return q.xy;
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

            float RimStroke(float rim, float2 meshPos)
            {
                float rimDelta = max(fwidth(rim), 1e-5);
                float meshPerPixel = max(length(fwidth(meshPos)), 1e-5);
                float distanceToEdge = (1.0 - rim) * meshPerPixel / rimDelta;
                return saturate((OutlineWidth - distanceToEdge) / meshPerPixel);
            }

            float BoundaryStroke(float2 meshPos, uint primitiveId)
            {
                if (_ArtTriangleCount <= 0.5 || primitiveId >= (uint)_ArtTriangleCount)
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
                return saturate((OutlineWidth - dist) / meshPerPixel);
            }

            float LiveStroke(float rim, float2 meshPos, uint primitiveId)
            {
                float rimDelta = fwidth(rim);

                if (rimDelta > RimDeltaMin)
                {
                    float meshPerPixel = max(length(fwidth(meshPos)), 1e-5);
                    float distanceToEdge = (1.0 - rim) * meshPerPixel / rimDelta;
                    return saturate((OutlineWidth - distanceToEdge) / meshPerPixel);
                }

                if (rim < 0.5)
                    return 0;

                return BoundaryStroke(meshPos, primitiveId);
            }

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 q;
                float2 palette = _PaletteUv.xy;

                if (_Baked > 0.5)
                {
                    q = v.vertex.xyz;
                    palette = v.palette;
                    o.meshPos = v.meshPos;
                }
                else
                {
                    q = float3(v.vertex.xyz);

                    if (_UseVertEdit > 0.5)
                        q += tex2Dlod(_VertTex, float4((v.vid + 0.5) / _VertTexW, 0.5, 0, 0)).xyz;

                    q = q * _Scale.xyz + _Offset.xyz;
                    o.meshPos = q.xy;
                }

                o.rim = length(v.nrm);
                o.palette = palette;
                o.pos = UnityObjectToClipPos(float4(q, 1));
                return o;
            }

            fixed4 frag (v2f i, uint primitiveId : SV_PrimitiveID) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                fixed4 fill = tex2D(_MainTex, i.palette);
                float stroke = _Baked > 0.5 ? RimStroke(i.rim, i.meshPos) : LiveStroke(i.rim, i.meshPos, primitiveId);
                float3 color = lerp(fill.rgb, float3(0, 0, 0), stroke);
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
