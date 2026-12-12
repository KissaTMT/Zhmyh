Shader "ArtDetailsLit"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Texture (optional)", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0, 1)) = 0.5

        [HideInInspector] _MaskOn ("Mask on", Float) = 0
        [HideInInspector] _MaskCount ("Mask point count", Float) = 0
        [HideInInspector] _MaskInset ("Mask inset", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
            "RenderType" = "TransparentCutout"
        }
        ZWrite On

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/_root/Scripts/ArtMesh/Runtime/ArtMeshMoonlight.hlsl"

            static const int MAX_MASK_POINTS = 32;
            static const float MaskOn = 0.5;

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _MainTex_ST;
                float _Cutoff;
                float _MaskOn;
                float _MaskCount;
                float _MaskInset;
            CBUFFER_END

            float4x4 _PartToForm;
            float4 _MaskPoly[16];

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            float2 MaskPoint(int index)
            {
                float4 packed = _MaskPoly[index >> 1];
                return (index & 1) ? packed.zw : packed.xy;
            }

            bool Inside(float2 p)
            {
                int count = (int)min(_MaskCount, (float)MAX_MASK_POINTS);
                bool inside = false;
                float2 previous = MaskPoint(count - 1);

                [loop]
                for (int i = 0; i < count; i++)
                {
                    float2 current = MaskPoint(i);

                    if (((current.y > p.y) != (previous.y > p.y)) &&
                        (p.x < (previous.x - current.x) * (p.y - current.y) / (previous.y - current.y + 1e-12) + current.x))
                        inside = !inside;

                    previous = current;
                }

                return inside;
            }

            float MaskDistance(float2 p)
            {
                int count = (int)min(_MaskCount, (float)MAX_MASK_POINTS);
                bool inside = false;
                float minDistanceSq = 1e20;
                float2 previous = MaskPoint(count - 1);

                [loop]
                for (int i = 0; i < count; i++)
                {
                    float2 current = MaskPoint(i);

                    if (((current.y > p.y) != (previous.y > p.y)) &&
                        (p.x < (previous.x - current.x) * (p.y - current.y) / (previous.y - current.y + 1e-12) + current.x))
                        inside = !inside;

                    float2 edge = previous - current;
                    float2 delta = p - current;
                    float t = saturate(dot(delta, edge) / max(dot(edge, edge), 1e-12));
                    float2 closest = delta - edge * t;
                    minDistanceSq = min(minDistanceSq, dot(closest, closest));
                    previous = current;
                }

                float distance = sqrt(minDistanceSq);
                return inside ? distance : -distance;
            }

            float4 frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                float4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv) * _Color;
                clip(color.a - _Cutoff);

                if (_MaskOn > MaskOn)
                {
                    float3 local = mul(_PartToForm, float4(input.positionOS.xyz, 1)).xyz;

                    if (_MaskInset <= 0)
                        clip(Inside(local.xy) ? 1 : -1);
                    else
                        clip(MaskDistance(local.xy) - _MaskInset);
                }

                return float4(ArtMeshMoonlight(color.rgb), 1);
            }
            ENDHLSL
        }
    }
    CustomEditor "_root.Scripts.ArtMesh.Editor.ArtDetails.Core.ArtDetailMaskedGUI"
}
