Shader "ArtConnections/Unlit"
{
    Properties
    {
        _MainTex ("Palette sheet", 2D) = "white" {}
        _OutlineWidth ("Outline width", Float) = 0.01
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "RenderType" = "Opaque"
        }
        ZWrite On
        Cull Back

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 palette : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 meshPos : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float2 palette : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.meshPos = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.palette = input.palette;
                return output;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float4 fill = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.palette);
                float3 normal = normalize(input.normalWS);
                float3 viewDir = normalize(GetCameraPositionWS() - input.positionWS);
                float rim = 1.0 - saturate(dot(normal, viewDir));
                float rimDelta = max(fwidth(rim), 1e-5);
                float meshPerPixel = max(length(fwidth(input.meshPos)), 1e-5);
                float distanceToEdge = (1.0 - rim) * meshPerPixel / rimDelta;
                float stroke = saturate((_OutlineWidth - distanceToEdge) / meshPerPixel);
                float3 color = lerp(fill.rgb, float3(0, 0, 0), stroke);
                return float4(color, 1);
            }
            ENDHLSL
        }
    }
}
