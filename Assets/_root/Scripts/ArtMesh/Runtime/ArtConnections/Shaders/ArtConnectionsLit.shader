Shader "ArtConnectionsLit"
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
            #include "Assets/_root/Scripts/ArtMesh/Runtime/ArtMeshMoonlight.hlsl"

            static const float KindCapCenter = 0.5;
            static const float KindCapRim = 1.5;
            static const int MaxPoints = 32;
            static const int MaxSegments = 31;

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _OutlineWidth;
            CBUFFER_END

            float4 _PointCenterRadius[MaxPoints];
            float4 _PointNormal[MaxPoints];
            float4 _PointBinormal[MaxPoints];
            float4 _PointTangent[MaxPoints];
            float4 _SegmentData[MaxSegments];

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 radial : TEXCOORD0;
                float2 segmentEnd : TEXCOORD1;
                float2 kind : TEXCOORD2;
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
                int segment = (int)(input.segmentEnd.x + 0.5);
                int end = (int)(input.segmentEnd.y + 0.5);
                int pindex = segment + end;
                float4 centerRadius = _PointCenterRadius[pindex];
                float3 center = centerRadius.xyz;
                float radius = centerRadius.w;
                float3 frameNormal = _PointNormal[pindex].xyz;
                float3 frameBinormal = _PointBinormal[pindex].xyz;
                float3 tangent = _PointTangent[pindex].xyz;
                float4 segmentData = _SegmentData[segment];
                float alive = segmentData.z;
                float flags = segmentData.w;
                bool capStart = fmod(flags, 2.0) >= 0.5;
                bool capEnd = flags >= 1.5;
                bool capOn = end == 0 ? capStart : capEnd;
                float3 radial = input.radial.x * frameNormal + input.radial.y * frameBinormal;
                float3 position = center + radius * radial;
                float3 normal = radial;
                bool capVertex = input.kind.x > KindCapCenter;

                if (capVertex && input.kind.x < KindCapRim)
                {
                    position = center;
                    normal = end == 0 ? -tangent : tangent;
                }

                if (alive < 0.5 || (capVertex && capOn == false))
                {
                    position = _PointCenterRadius[segment].xyz;
                    normal = tangent;
                }

                Varyings output;
                output.positionCS = TransformObjectToHClip(position);
                output.meshPos = position;
                output.normalWS = TransformObjectToWorldNormal(normal);
                output.positionWS = TransformObjectToWorld(position);
                output.palette = segmentData.xy;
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
                float3 lit = ArtMeshMoonlight(fill.rgb);
                float3 color = lerp(lit, float3(0, 0, 0), stroke);
                return float4(color, 1);
            }
            ENDHLSL
        }
    }
}
