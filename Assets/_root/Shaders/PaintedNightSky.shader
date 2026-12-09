Shader "Custom/URP/PaintedNightSky"
{
    Properties
    {
        _Zenith("Zenith", Color) = (0.102, 0.137, 0.267, 1)
        _Horizon("Horizon", Color) = (0.541, 0.518, 0.596, 1)
        _MoonColor("Moon", Color) = (0.957, 0.925, 0.847, 1)
        _HaloColor("Halo", Color) = (0.788, 0.761, 0.831, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Background"
            "Queue" = "Background"
            "PreviewType" = "Skybox"
        }

        Pass
        {
            Name "PaintedNightSky"
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Zenith;
                float4 _Horizon;
                float4 _MoonColor;
                float4 _HaloColor;
            CBUFFER_END

            float4 _PaintedMoonDirection;

            static const float MoonDiscCos = 0.9925;
            static const float MoonHaloCos = 0.9816;
            static const float StarCos = 0.9997;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);

                #if UNITY_REVERSED_Z
                output.positionCS.z = 0;
                #else
                output.positionCS.z = output.positionCS.w;
                #endif

                output.direction = TransformObjectToWorld(input.positionOS.xyz);
                return output;
            }

            float StarPoint(float3 direction, float3 star)
            {
                return step(StarCos, dot(direction, normalize(star)));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float height = saturate(direction.y);
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, height);

                float3 moonDirection = _PaintedMoonDirection.xyz;
                float moonLength = length(moonDirection);
                moonDirection = moonLength > 0.001 ? moonDirection / moonLength : float3(0, 1, 0);
                float moon = dot(direction, moonDirection);
                float disc = step(MoonDiscCos, moon);
                float halo = step(MoonHaloCos, moon) * (1.0 - disc);

                float stars = 0;
                stars = max(stars, StarPoint(direction, float3(0.25, 0.92, 0.30)));
                stars = max(stars, StarPoint(direction, float3(0.82, 0.52, 0.24)));
                stars = max(stars, StarPoint(direction, float3(-0.78, 0.48, -0.40)));
                stars = max(stars, StarPoint(direction, float3(0.10, 0.62, -0.78)));
                stars = max(stars, StarPoint(direction, float3(-0.22, 0.88, -0.42)));
                stars = max(stars, StarPoint(direction, float3(0.55, 0.78, -0.30)));
                stars = max(stars, StarPoint(direction, float3(-0.62, 0.42, 0.66)));
                stars *= 1.0 - step(MoonHaloCos, moon);

                sky = lerp(sky, _HaloColor.rgb, halo);
                sky = lerp(sky, _HaloColor.rgb, stars);
                sky = lerp(sky, _MoonColor.rgb, disc);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
