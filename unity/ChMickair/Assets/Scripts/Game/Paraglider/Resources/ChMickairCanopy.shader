// Voile du parapente : tissu double face, éclairage « enveloppant » (diffus adouci sur les bords),
// transmission de la lumière du soleil à travers le nylon (on voit la voile lumineuse à contre-jour,
// plus sombre côté intrados), légère ondulation du tissu et du bord de fuite (géométrie seulement).
// Grain et plis : normale procédurale (_NormalMap, RGB) projetée par dérivées d'écran ; les colonnes fermées (canal UV2 =
// fermeture, écrit par WingMeshBuilder) se plissent davantage et s'assombrissent un peu. Le relief de base vient de la géométrie.
Shader "ChMickair/Canopy"
{
    Properties
    {
        _BaseMap ("Tissu (couleur)", 2D) = "white" {}
        _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        _Smooth ("Brillance", Range(0, 1)) = 0.35
        _Translucency ("Transmission", Range(0, 1)) = 0.6
        _Wrap ("Enveloppement diffus", Range(0, 1)) = 0.4
        _Ripple ("Ondulation (m)", Float) = 0.006
        _Ambient ("Lumière du ciel", Float) = 1.0
        _NormalMap ("Grain du tissu (normale)", 2D) = "bump" {}
        _NormalScale ("Échelle du grain", Float) = 14
        _NormalStrength ("Plis de base", Range(0, 1)) = 0.3
        _CrumpleNormal ("Plis des colonnes fermées", Range(0, 2)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Smooth;
                float _Translucency;
                float _Wrap;
                float _Ripple;
                float _Ambient;
                float _NormalScale;
                float _NormalStrength;
                float _CrumpleNormal;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;   // x : fermeture de la colonne (0 gonflé … 1 fermé)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
                float fogFactor : TEXCOORD4;
                float crumple : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                // Ondulation : deux ondes douces le long de l'envergure, plus forte au bord de fuite.
                float x = v.uv.y < 0.5 ? v.uv.y * 2.0 : (v.uv.y - 0.5) * 2.0;   // position sur la corde
                float trailing = smoothstep(0.55, 1.0, x);
                float wave = sin(v.uv.x * 38.0 + _Time.y * 1.9 + x * 6.0) * 0.6
                           + sin(v.uv.x * 13.0 - _Time.y * 1.1) * 0.4;
                float3 pos = v.positionOS + v.normalOS * (_Ripple * wave * (0.25 + trailing));
                VertexPositionInputs vpi = GetVertexPositionInputs(pos);
                VertexNormalInputs vni = GetVertexNormalInputs(v.normalOS);
                o.positionCS = vpi.positionCS;
                o.positionWS = vpi.positionWS;
                o.normalWS = vni.normalWS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.crumple = saturate(v.uv2.x);
                o.shadowCoord = TransformWorldToShadowCoord(vpi.positionWS);
                o.fogFactor = ComputeFogFactor(vpi.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool isFront : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                if (!isFront) N = -N;
                // Grain et plis : normale du tissu rapportée à la surface par dérivées d'écran (pas de tangentes en maillage).
                float3 dp1 = ddx(i.positionWS), dp2 = ddy(i.positionWS);
                float2 duv1 = ddx(i.uv), duv2 = ddy(i.uv);
                float3 dp2perp = cross(dp2, N), dp1perp = cross(N, dp1);
                float3 Tg = dp2perp * duv1.x + dp1perp * duv2.x;
                float3 Bg = dp2perp * duv1.y + dp1perp * duv2.y;
                float invmax = rsqrt(max(dot(Tg, Tg), dot(Bg, Bg)) + 1e-12);
                float3 nt = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv * _NormalScale).xyz * 2.0 - 1.0;
                float3 Nd = normalize(Tg * invmax * nt.x + Bg * invmax * nt.y + N * nt.z);
                N = normalize(lerp(N, Nd, saturate(_NormalStrength + i.crumple * _CrumpleNormal)));
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light mainLight = GetMainLight(i.shadowCoord);
                float3 L = mainLight.direction;
                float shadow = mainLight.shadowAttenuation;
                float3 sunCol = mainLight.color * shadow;

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                albedo *= lerp(1.0, 0.82, i.crumple);   // tissu replié : un peu moins de lumière directe

                // Diffus enveloppant : les bords de caisson restent doux (pas de noir franc).
                float ndl = dot(N, L);
                float wrapped = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                half3 col = albedo * sunCol * wrapped * (1.0 - _Wrap * 0.25);

                // Transmission : soleil derrière la voile (vue du dessous à contre-jour).
                float3 Hb = -normalize(L + N * 0.6);
                float tr = pow(saturate(dot(V, Hb)), 3.0) * _Translucency;
                col += albedo * sunCol * tr * 1.4;

                // Ciel : éclairage ambiant (harmoniques sphériques), plus clair dessus que dessous.
                col += albedo * SampleSH(N) * _Ambient * (0.75 + 0.25 * saturate(N.y));

                // Reflet doux
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), exp2(_Smooth * 9.0 + 1.0)) * _Smooth * 0.25;
                col += sunCol * spec;

                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // Ombre de la voile au sol : la voile projette son ombre (sans elle, aucune ombre de voile n'était portée).
        // Double face (Cull Off) : le tissu est mince, les deux faces font ombre ; biais de l'ombre de l'URP.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct ShadowAttributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttributes v)
            {
                ShadowVaryings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                return o;
            }

            half4 ShadowFrag(ShadowVaryings i) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
