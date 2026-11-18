// Ciel physique : diffusion simple de Rayleigh (bleu) et de Mie (brume, halo du soleil)
// le long du rayon de vue, en coordonnées Unity (y vers le haut). Rendu en skybox.
// Paramètres globaux (fixés par SkyRig) : _ChSunDir, _ChSunColor, _ChSkySamples, _ChSkyLightSamples.
Shader "ChMickair/Sky"
{
    Properties
    {
        _Exposure ("Exposition du ciel", Range(0.1, 4)) = 1
        _Turbidity ("Turbidité (brume)", Range(0.5, 4)) = 1.4
        _SunIntensity ("Intensité de diffusion", Range(1, 60)) = 22
        _DiscGain ("Disque du soleil", Range(0, 3000)) = 500
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" }
        Pass
        {
            Name "Sky"
            Cull Off
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Exposure;
                float _Turbidity;
                float _SunIntensity;
                float _DiscGain;
            CBUFFER_END

            float4 _ChSunDir;      // xyz : vers le soleil (Unity)
            float4 _ChSunColor;    // rgb : couleur du soleil (HDR)
            float _ChSkySamples;
            float _ChSkyLightSamples;

            static const float EARTH_R = 6360000.0;
            static const float ATM_R = 6420000.0;
            static const float H_R = 7994.0;
            static const float H_M = 1200.0;
            static const float3 BETA_R = float3(5.8e-6, 13.5e-6, 33.1e-6);
            static const float PI_C = 3.14159265;

            float2 RaySphere(float3 ro, float3 rd, float r)
            {
                float b = dot(ro, rd);
                float c = dot(ro, ro) - r * r;
                float d = b * b - c;
                if (d < 0.0) return float2(-1.0, -1.0);
                d = sqrt(d);
                return float2(-b - d, -b + d);
            }

            // Luminance du ciel dans la direction rd (diffusion simple, un seul rebond).
            float3 AtmosphereSky(float3 rd, float3 sun, int nView, int nLight)
            {
                float3 ro = float3(0.0, EARTH_R + 1500.0, 0.0);
                float2 atm = RaySphere(ro, rd, ATM_R);
                if (atm.y < 0.0) return float3(0.0, 0.0, 0.0);
                float tStart = max(atm.x, 0.0);
                float tEnd = atm.y;
                float2 earth = RaySphere(ro, rd, EARTH_R);
                if (earth.x > 0.0) tEnd = min(tEnd, earth.x);
                float L = tEnd - tStart;

                float mu = dot(rd, sun);
                float g = 0.76;
                float g2 = g * g;
                float phaseR = 3.0 / (16.0 * PI_C) * (1.0 + mu * mu);
                float phaseM = 3.0 / (8.0 * PI_C) * ((1.0 - g2) * (1.0 + mu * mu))
                    / ((2.0 + g2) * pow(abs(1.0 + g2 - 2.0 * g * mu), 1.5));
                float betaM = 21e-6 * _Turbidity;

                float odR = 0.0;
                float odM = 0.0;
                float3 sumR = float3(0.0, 0.0, 0.0);
                float3 sumM = float3(0.0, 0.0, 0.0);
                for (int i = 0; i < nView; i++)
                {
                    // Échantillons resserrés près de l'observateur (où l'air est dense).
                    float u0 = (float)i / (float)nView;
                    float u1 = (float)(i + 1) / (float)nView;
                    float t0 = L * u0 * u0 * u0;
                    float t1 = L * u1 * u1 * u1;
                    float seg = t1 - t0;
                    float3 p = ro + rd * (tStart + 0.5 * (t0 + t1));
                    float h = length(p) - EARTH_R;
                    float hr = exp(-h / H_R) * seg;
                    float hm = exp(-h / H_M) * seg;
                    odR += hr;
                    odM += hm;

                    float2 la = RaySphere(p, sun, ATM_R);
                    float ls = la.y / (float)nLight;
                    float lodR = 0.0;
                    float lodM = 0.0;
                    for (int j = 0; j < nLight; j++)
                    {
                        float hl = length(p + sun * ((j + 0.5) * ls)) - EARTH_R;
                        lodR += exp(-hl / H_R) * ls;
                        lodM += exp(-hl / H_M) * ls;
                    }
                    float3 tau = BETA_R * (odR + lodR) + betaM * (odM + lodM);
                    float3 att = exp(-tau);
                    sumR += hr * att;
                    sumM += hm * att;
                }
                return (sumR * BETA_R * phaseR + sumM * betaM * phaseM) * _SunIntensity;
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                // Le ciel est au plafond de profondeur (lointain) : il ne cache jamais le relief.
                #if UNITY_REVERSED_Z
                    o.positionCS.z = 0.0;
                #else
                    o.positionCS.z = o.positionCS.w;
                #endif
                o.dir = v.positionOS.xyz;
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 rd = normalize(i.dir);
                rd.y = max(rd.y, 0.0);            // sous l'horizon : on reste sur la couleur d'horizon (le relief cache)
                rd = normalize(rd + float3(0.0, 1e-5, 0.0));
                float3 sun = normalize(_ChSunDir.xyz);

                float3 col = AtmosphereSky(rd, sun, (int)_ChSkySamples, (int)_ChSkyLightSamples) * _Exposure;

                float cs = dot(rd, sun);
                float3 sunCol = _ChSunColor.rgb;
                // Disque du soleil et éblouissement (halo diffus autour du disque).
                float disc = smoothstep(0.99992, 0.99998, cs);
                col += disc * _DiscGain * sunCol;
                col += sunCol * (0.10 * pow(abs(saturate(cs)), 60.0) + 0.035 * pow(abs(saturate(cs)), 8.0)) * _Exposure;
                return float4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
