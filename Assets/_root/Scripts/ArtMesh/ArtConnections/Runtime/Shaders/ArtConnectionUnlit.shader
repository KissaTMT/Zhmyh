Shader "ArtConnections/Unlit"
{
    Properties
    {
        _MainTex ("Palette sheet", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        ZWrite On
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            static const float OutlineWidth = 0.01;

            sampler2D _MainTex;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 palette : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 meshPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                float2 palette : TEXCOORD3;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.meshPos = v.vertex.xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.palette = v.palette;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 fill = tex2D(_MainTex, i.palette);
                float3 normal = normalize(i.worldNormal);
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float rim = 1.0 - saturate(dot(normal, viewDir));
                float rimDelta = max(fwidth(rim), 1e-5);
                float meshPerPixel = max(length(fwidth(i.meshPos)), 1e-5);
                float distanceToEdge = (1.0 - rim) * meshPerPixel / rimDelta;
                float stroke = saturate((OutlineWidth - distanceToEdge) / meshPerPixel);
                float3 color = lerp(fill.rgb, float3(0, 0, 0), stroke);
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
