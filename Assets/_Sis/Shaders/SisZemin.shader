// Deforme olan zemin için URP shader'ı.
// Beş zemin türü, her biri gerçek taranmış doku + normal haritası (TerrainDemoScene_URP dokuları).
// UV1 (float4) = çamur, kar, kum, orman ağırlıkları; kalan ağırlık yol.
// Köşe rengi: rgb × 2 = iz koyulaşması / kabarma çarpanı, alfa = ıslaklık (koyulaşma + parlaklık).
Shader "Sis/Zemin"
{
    Properties
    {
        _Tiling ("Doku sıklığı", Float) = 1.3

        _RoadTex ("Yol dokusu", 2D) = "gray" {}
        _RoadNrm ("Yol normal", 2D) = "bump" {}
        _RoadTint ("Yol renk", Color) = (1, 1, 1, 1)

        _MudTex ("Çamur dokusu", 2D) = "gray" {}
        _MudNrm ("Çamur normal", 2D) = "bump" {}
        _MudTint ("Çamur renk", Color) = (1, 1, 1, 1)

        _SnowTex ("Kar desen dokusu", 2D) = "gray" {}
        _SnowNrm ("Kar normal", 2D) = "bump" {}
        _SnowTint ("Kar renk", Color) = (0.9, 0.93, 0.97, 1)

        _SandTex ("Kum dokusu", 2D) = "gray" {}
        _SandNrm ("Kum normal", 2D) = "bump" {}
        _SandTint ("Kum renk", Color) = (1.35, 1.12, 0.82, 1)

        _ForestTex ("Orman dokusu", 2D) = "gray" {}
        _ForestNrm ("Orman normal", 2D) = "bump" {}
        _ForestTex2 ("Orman yosun dokusu", 2D) = "gray" {}
        _ForestTint ("Orman renk", Color) = (1, 1, 1, 1)

        _NormalStrength ("Normal gücü", Range(0, 2)) = 1
        _DrySmooth ("Kuru parlaklık", Range(0, 1)) = 0.06
        _WetSmooth ("Islak parlaklık", Range(0, 1)) = 0.82
        _WetDarken ("Islakken koyulaşma", Range(0, 1)) = 0.32
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_RoadTex);   TEXTURE2D(_RoadNrm);
            TEXTURE2D(_MudTex);    TEXTURE2D(_MudNrm);
            TEXTURE2D(_SnowTex);   TEXTURE2D(_SnowNrm);
            TEXTURE2D(_SandTex);   TEXTURE2D(_SandNrm);
            TEXTURE2D(_ForestTex); TEXTURE2D(_ForestNrm);
            TEXTURE2D(_ForestTex2);
            SAMPLER(sampler_RoadTex);   // tek örnekleyici; hepsi tekrar eden doku

            CBUFFER_START(UnityPerMaterial)
                float _Tiling;
                half4 _RoadTint, _MudTint, _SnowTint, _SandTint, _ForestTint;
                half _NormalStrength;
                half _DrySmooth;
                half _WetSmooth;
                half _WetDarken;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 weights    : TEXCOORD1;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                float4 weights    : TEXCOORD4;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.uv = i.uv * _Tiling;
                o.weights = i.weights;
                o.color = i.color;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            #define SMP(t, uv) SAMPLE_TEXTURE2D(t, sampler_RoadTex, uv)

            half4 frag(Varyings i) : SV_Target
            {
                float4 w4 = saturate(i.weights);
                float wRoad = saturate(1.0 - (w4.x + w4.y + w4.z + w4.w));
                float2 uv = i.uv;

                half3 cRoad = SMP(_RoadTex, uv).rgb * _RoadTint.rgb;
                half3 cMud  = SMP(_MudTex, uv * 0.9).rgb * _MudTint.rgb;
                half  sn    = Luminance(SMP(_SnowTex, uv * 1.7).rgb);
                half3 cSnow = _SnowTint.rgb * lerp(0.86h, 1.06h, saturate(sn * 2.2h));
                half3 cSand = SMP(_SandTex, uv * 1.2).rgb * _SandTint.rgb;
                // orman: toprak + yosun, büyük ölçekli lekelerle karışık (tekrar belli olmasın)
                half  macro = SMP(_ForestTex2, uv * 0.11).g;
                half3 cFor  = lerp(SMP(_ForestTex, uv).rgb, SMP(_ForestTex2, uv * 0.8).rgb, saturate((macro - 0.33h) * 4.0h)) * _ForestTint.rgb;

                // yükseklik ağırlıklı karışım: sınırda dokunun açık yerleri öne çıkar → doğal geçiş
                float4 h4 = float4(Luminance(cMud), sn, Luminance(cSand), Luminance(cFor));
                float hr = Luminance(cRoad);
                float4 m4 = max(w4 * (0.6 + h4) - 0.2, 0.0);
                float mr = max(wRoad * (0.6 + hr) - 0.2, 0.0);
                float sum = mr + m4.x + m4.y + m4.z + m4.w + 1e-4;
                m4 /= sum; mr /= sum;

                half3 albedo = cRoad * mr + cMud * m4.x + cSnow * m4.y + cSand * m4.z + cFor * m4.w;

                half3 nRoad = UnpackNormal(SMP(_RoadNrm, uv));
                half3 nMud  = UnpackNormal(SMP(_MudNrm, uv * 0.9));
                half3 nSnow = UnpackNormal(SMP(_SnowNrm, uv * 1.7));
                half3 nSand = UnpackNormal(SMP(_SandNrm, uv * 1.2));
                half3 nFor  = UnpackNormal(SMP(_ForestNrm, uv));
                half3 nTS = nRoad * mr + nMud * m4.x + nSnow * (m4.y * 0.35h) + nSand * m4.z + nFor * m4.w;
                nTS.z += m4.y * 0.65h;
                nTS.xy *= _NormalStrength;
                nTS = normalize(nTS);

                // teğet uzayı: u → dünya X, v → dünya Z
                half3 N = normalize(i.normalWS);
                half3 T = normalize(half3(1, 0, 0) - N * N.x);
                half3 B = normalize(cross(T, N));
                half3 nWS = normalize(T * nTS.x + B * nTS.y + N * nTS.z);

                half wet = saturate(i.color.a);
                half3 shade = i.color.rgb * 2.0h;

                InputData d = (InputData)0;
                d.positionWS = i.positionWS;
                d.normalWS = nWS;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fogFactor;
                d.bakedGI = SampleSH(nWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(albedo * shade * (1.0h - wet * _WetDarken));
                s.alpha = 1.0h;
                s.metallic = 0.0h;
                // ıslak yerde koyu çukurlar daha çok parlar → birikinti gibi lekeli parlaklık
                half lum = Luminance(albedo);
                s.smoothness = lerp(_DrySmooth, _WetSmooth, wet * saturate(1.15h - lum * 1.2h));
                s.occlusion = 1.0h;
                s.normalTS = half3(0, 0, 1);

                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, i.fogFactor);
                return c;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
