Shader "Custom/URP/Pupil"
{
    Properties
    {
        _MainTex("Main Texture", 2D) = "black" {}
        _GradientColor1 ("Gradient Color 1", Color) = (0.2, 0.6, 1.0, 1)
        _GradientColor2 ("Gradient Color 2", Color) = (1.0, 0.3, 0.8, 1)
        _ShineColor ("Shine Color", Color) = (1, 1, 1, 1)

        _Blob1Pos ("Gradient Blob 1", Vector) = (0.35, 0.35, 0, 0)
        _Blob2Pos ("Gradient Blob 2", Vector) = (0.65, 0.65, 0, 0)
        _Shine1Pos ("Shine 1", Vector) = (0.28, 0.28, 0, 0)
        _Shine2Pos ("Shine 2", Vector) = (0.70, 0.60, 0, 0)

        _BlobSize ("Blob Size", Float) = 0.25
        _ShineSize ("Shine Size", Float) = 0.1

        _PupilColor ("Pupil Color", Color) = (0, 0, 0, 1)
        _PupilPos ("Pupil", Vector) = (0.5, 0.5, 0, 0)
        _PupilSize ("Pupil Size", Float) = 0.18
        _PupilWarpAmount ("Pupil Warp", Float) = 0.02

        _WarpSpeed ("Warp Speed", Float) = 1.0
        _WarpAmount ("Blob Warp", Float) = 0.05
        _ShineWarpAmount ("Shine Warp", Float) = 0.03

        _Cutoff("Alpha Cutout", Range(0.0, 1.0)) = 0.5
        [HDR] _EmissionColor ("Emission Color", Color) = (1, 1, 1, 1)
        _EmissionIntensity ("Emission Intensity", Float) = 0

        // задаёт ArtDetailMaskBinder через MaterialPropertyBlock
        [HideInInspector] _ArtMeshFormVerts ("Form verts", Float) = 0
        [HideInInspector] _MaskOn ("Mask on", Float) = 0
        [HideInInspector] _MaskCount ("Mask point count", Float) = 0
        [HideInInspector] _MaskInset ("Mask inset", Float) = 0
    }

    SubShader
    {
        Tags 
        { 
            "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "RenderType"="TransparentCutout"
        }

        Cull Off
        ZWrite On
        ZTest LEqual
        LOD 100

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile _ ARTMESH_POSE
            #pragma multi_compile_instancing
            #pragma multi_compile _ DOTS_INSTANCING_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/UnityInstancing.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float3 ids : TEXCOORD2;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv : TEXCOORD0;
                float4 positionHCS : SV_POSITION;
                float3 positionOS : TEXCOORD1;
                float3 hostLocal : TEXCOORD3;
                nointerpolation uint host : TEXCOORD4;
                nointerpolation uint row : TEXCOORD5;

                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float3 _GradientColor1;
                float3 _GradientColor2;
                float3 _ShineColor;

                float2 _Blob1Pos;
                float2 _Blob2Pos;
                float2 _Shine1Pos;
                float2 _Shine2Pos;

                float _BlobSize;
                float _ShineSize;

                float3 _PupilColor;
                float2 _PupilPos;
                float _PupilSize;
                float _PupilWarpAmount;

                float _WarpSpeed;
                float _WarpAmount;
                float _ShineWarpAmount;

                float _Cutoff;
                float3 _EmissionColor;
                float _EmissionIntensity;
                float _ArtMeshFormVerts;
                float _MaskOn;
                float _MaskCount;
                float _MaskInset;
            CBUFFER_END

            #define ART_MESH_LATTICE 9
            int _ArtMeshPartStride;
            int _ArtMeshDeltaStride;
            StructuredBuffer<float4> _ArtMeshParts;
            StructuredBuffer<float4> _ArtMeshDeltas;
            StructuredBuffer<float2> _ArtMeshMasks;

            float4x4 _PartToForm;   // объект рендерера → оси формы (там же лежит силуэт)
            float4 _MaskPoly[16];    // 32 точки силуэта: чётная = xy, нечётная = zw

            float4 CrWeights(float t)
            {
                float t2 = t * t;
                float t3 = t2 * t;
                return float4(-0.5 * t3 + t2 - 0.5 * t, 1.5 * t3 - 2.5 * t2 + 1.0, -1.5 * t3 + 2.0 * t2 + 0.5 * t, 0.5 * t3 - 0.5 * t2);
            }

            float3 Lattice(int partBase, float2 p, int cols, int rows, float4 minSize)
            {
                float2 size = max(minSize.zw, float2(1e-5, 1e-5));
                float2 g = (p - minSize.xy) / size * float2(cols - 1, rows - 1);
                g = clamp(g, float2(0, 0), float2(cols - 1, rows - 1) - 1e-3);
                int2 cell = (int2)floor(g);
                float4 wx = CrWeights(g.x - cell.x);
                float4 wy = CrWeights(g.y - cell.y);
                float3 result = 0;
                [unroll] for (int j = 0; j < 4; j++)
                {
                    int rowIndex = clamp(cell.y - 1 + j, 0, rows - 1);
                    float3 summed = 0;
                    [unroll] for (int i = 0; i < 4; i++)
                    {
                        int column = clamp(cell.x - 1 + i, 0, cols - 1);
                        summed += wx[i] * _ArtMeshParts[partBase + ART_MESH_LATTICE + rowIndex * cols + column].xyz;
                    }
                    result += wy[j] * summed;
                }
                return result;
            }

            float3 HostLocal(float4 row0, float4 row1, float4 row2, float3 placed)
            {
                float3 axisX = float3(row0.x, row1.x, row2.x);
                float3 axisY = float3(row0.y, row1.y, row2.y);
                float3 axisZ = float3(row0.z, row1.z, row2.z);
                float3 delta = placed - float3(row0.w, row1.w, row2.w);
                float3 crossX = cross(axisY, axisZ);
                float3 crossY = cross(axisZ, axisX);
                float3 crossZ = cross(axisX, axisY);
                float determinant = dot(axisX, crossX);
                float inverseDeterminant = abs(determinant) < 1e-8 ? 0 : 1.0 / determinant;
                return float3(dot(crossX, delta), dot(crossY, delta), dot(crossZ, delta)) * inverseDeterminant;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.hostLocal = 0;
                OUT.host = 0;
                OUT.row = 0;
                OUT.positionOS = IN.positionOS.xyz;

                #if defined(ARTMESH_POSE)
                uint rowId = 0;
                #if defined(UNITY_DOTS_INSTANCING_ENABLED)
                rowId = UNITY_GET_INSTANCE_ID(IN);
                #endif
                uint part = (uint)IN.ids.x;
                uint local = (uint)IN.ids.y;
                uint host = (uint)max(IN.ids.z, 0);
                int partBase = (int)((rowId * 32u + part) * (uint)max(_ArtMeshPartStride, 1));
                int hostBase = (int)((rowId * 32u + host) * (uint)max(_ArtMeshPartStride, 1));
                float4 meta = _ArtMeshParts[partBase + 3];
                float3 position = IN.positionOS.xyz;
                if (meta.z > 0.5) position += Lattice(partBase, position.xy, (int)meta.x, (int)meta.y, _ArtMeshParts[partBase + 4]);
                int deltaIndex = (int)(rowId * (uint)max(_ArtMeshDeltaStride, 1) + (uint)max(_ArtMeshFormVerts, 0) + local);
                float4 delta = _ArtMeshDeltas[deltaIndex];
                if (delta.w > 0.5) position += delta.xyz;
                float4 row0 = _ArtMeshParts[partBase];
                float4 row1 = _ArtMeshParts[partBase + 1];
                float4 row2 = _ArtMeshParts[partBase + 2];
                float3 placed = float3(dot(row0, float4(position, 1)), dot(row1, float4(position, 1)), dot(row2, float4(position, 1)));
                OUT.positionHCS = TransformObjectToHClip(placed);
                float4 host0 = _ArtMeshParts[hostBase];
                float4 host1 = _ArtMeshParts[hostBase + 1];
                float4 host2 = _ArtMeshParts[hostBase + 2];
                OUT.hostLocal = HostLocal(host0, host1, host2, placed);
                OUT.host = host;
                OUT.row = rowId;
                #else
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                #endif
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }

            float2 polyPoint(int i)
            {
                float4 q = _MaskPoly[i >> 1];
                return (i & 1) ? q.zw : q.xy;
            }

            // Расстояние до границы силуэта со знаком: > 0 внутри, < 0 снаружи (чётно-нечётное правило + ближайший отрезок).
            float maskDistance(float2 p)
            {
                int n = (int)_MaskCount;
                bool inside = false;
                float minD2 = 1e20;
                float2 prev = polyPoint(n - 1);
                [loop] for (int i = 0; i < n; i++)
                {
                    float2 cur = polyPoint(i);
                    if (((cur.y > p.y) != (prev.y > p.y)) &&
                        (p.x < (prev.x - cur.x) * (p.y - cur.y) / (prev.y - cur.y) + cur.x))
                        inside = !inside;

                    float2 e = prev - cur;
                    float2 w = p - cur;
                    float t = saturate(dot(w, e) / max(dot(e, e), 1e-12));
                    float2 d = w - e * t;
                    minD2 = min(minD2, dot(d, d));
                    prev = cur;
                }
                return inside ? sqrt(minD2) : -sqrt(minD2);
            }

            float warpedBlob(float2 uv, float2 center, float size, float timeOffset, float warp, float edge)
            {
                float2 delta = uv - center;

                float time = _Time.y;

                float warpX = sin(time * _WarpSpeed + timeOffset + delta.y * 10.0) * warp;
                float warpY = cos(time * _WarpSpeed + timeOffset + delta.x * 10.0) * warp;

                delta += float2(warpX, warpY);
                float dist = length(delta);
                return 1.0 - smoothstep(size, size * edge, dist);
            }

            float4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float2 uv = IN.uv;
                float4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);

                float grad1 = warpedBlob(uv, _Blob1Pos, _BlobSize, 0.0, _WarpAmount, 1.3);
                float grad2 = warpedBlob(uv, _Blob2Pos, _BlobSize, 3.14, _WarpAmount, 1.3);
                float gradientMask = saturate(grad1 + grad2);

                float4 gradientColor = lerp(float4(_GradientColor1,1), float4(_GradientColor2,1), uv.y);
                color = lerp(color,gradientColor,gradientMask);

                float pupil = warpedBlob(uv, _PupilPos, _PupilSize, 2.4, _PupilWarpAmount, 1.12);
                color.rgb = lerp(color.rgb, _PupilColor, pupil);

                float shine1 = warpedBlob(uv, _Shine1Pos, _ShineSize, 1.0, _ShineWarpAmount, 1.3);
                float shine2 = warpedBlob(uv, _Shine2Pos, _ShineSize * 0.8, 4.2, _ShineWarpAmount, 1.3);
                float shineMask = saturate(shine1 + shine2);

                color = lerp(color, float4(_ShineColor,1), shineMask);

                clip(color.a - _Cutoff);

                #if defined(ARTMESH_POSE)
                int hostBase = (int)((IN.row * 32u + IN.host) * (uint)max(_ArtMeshPartStride, 1));
                int maskCount = (int)_ArtMeshParts[hostBase + 6].x;
                if (maskCount >= 3)
                {
                    int maskBase = (int)(IN.row * 32u + IN.host) * 128;
                    float2 hostLocal = IN.hostLocal.xy;
                    bool inside = false;
                    float2 previous = _ArtMeshMasks[maskBase + maskCount - 1];
                    [loop] for (int i = 0; i < maskCount; i++)
                    {
                        float2 current = _ArtMeshMasks[maskBase + i];
                        if (((current.y > hostLocal.y) != (previous.y > hostLocal.y)) &&
                            (hostLocal.x < (previous.x - current.x) * (hostLocal.y - current.y) / max(abs(previous.y - current.y), 1e-6) + current.x))
                            inside = !inside;
                        previous = current;
                    }
                    if (!inside) discard;
                }
                #else
                if (_MaskOn > 0.5)
                {
                    float3 lp = mul(_PartToForm, float4(IN.positionOS, 1)).xyz;
                    clip(maskDistance(lp.xy) - _MaskInset);
                }
                #endif

                color.rgb += _EmissionColor.rgb * _EmissionIntensity;
                return color;
            }

            ENDHLSL
        }
    }
}
