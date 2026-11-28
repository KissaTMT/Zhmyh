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
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.5
            #include "UnityCG.cginc"

            static const float OutlineWidth = 0.1;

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
                    q = float3(v.vertex.xy, 0);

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

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                fixed4 fill = tex2D(_MainTex, i.palette);
                float rimDelta = max(fwidth(i.rim), 1e-5);
                float meshPerPixel = max(length(fwidth(i.meshPos)), 1e-5);
                float distanceToEdge = (1.0 - i.rim) * meshPerPixel / rimDelta;
                float stroke = saturate((OutlineWidth - distanceToEdge) / meshPerPixel);
                float3 color = lerp(fill.rgb, float3(0, 0, 0), stroke);
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
