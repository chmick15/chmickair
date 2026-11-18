// Nuages volumétriques : raymarching dans la couche [base, base + hauteur] à travers la
// carte des cumulus (CloudMap.shader) et du bruit 3D tileable (_ChNoise3D : R = grande échelle,
// G = moyenne, B = cellulaire Worley, A = fine). Forme d'un cumulus : base plate et sombre, sommet
// en dôme qui bourgeonne (détail cellulaire), bords nets. Éclairage : soleil (ombre propre par
// échantillons vers le soleil) + ciel ambiant. Rendu sur une sphère centrée sur la caméra,
// sans écriture de profondeur : la profondeur de la scène (_CameraDepthTexture, demandée par la
// caméra) borne le rayon, donc le relief et les bâtiments masquent les nuages derrière eux, et les
// nuages ne couvrent que ce qui est plus loin qu'eux. Brume lointaine vers la couleur d'horizon.
Shader "ChMickair/Clouds"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "CloudRaymarch"
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_ChCloudMap);
            SAMPLER(sampler_ChCloudMap);
            TEXTURE3D(_ChNoise3D);
            SAMPLER(sampler_ChNoise3D);

            float4 _ChMapCenter;
            float _ChMapSize;
            float _ChCloudBase;
            float _ChSlab;           // hauteur maximale d'un nuage au-dessus de la base (m)
            float4 _ChSunDir;
            float4 _ChSunColor;
            float4 _ChAmbTop;
            float4 _ChAmbBottom;
            float4 _ChHaze;          // couleur de brume d'horizon (lointain)
            float4 _ChWindShift;     // décalage du bruit (m), dérive avec le vent
            float _ChCloudSteps;
            float _ChLightSteps;
            float _ChMaxDist;
            float _ChCloudFog;       // 1 / distance de brume (m)
            float _ChExtinction;     // extinction par unité de densité (1/m)

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs vp = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = vp.positionCS;
                o.worldPos = vp.positionWS;
                return o;
            }

            // Hauteur normalisée du cumulus au point p : 0 à la base, 1 au sommet (−1 hors de la colonne).
            float ColumnHeight(float3 p, out float cover, out float top)
            {
                float2 uv = (p.xz - _ChMapCenter.xy) / _ChMapSize + 0.5;
                cover = 0.0;
                top = 0.0;
                if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0) return -1.0;
                float4 m = SAMPLE_TEXTURE2D_LOD(_ChCloudMap, sampler_ChCloudMap, uv, 0);
                cover = m.r;
                top = m.g;
                float hgt = p.y - _ChCloudBase;
                if (cover < 0.01 || top < 1.0 || hgt < 0.0 || hgt > top) return -1.0;
                return hgt / top;
            }

            // Densité des nuages au point p (m, monde Unity).
            float CloudDensity(float3 p)
            {
                float cover, top;
                float h = ColumnHeight(p, cover, top);
                if (h < 0.0) return 0.0;

                float3 q = p + float3(_ChWindShift.x, 0.0, _ChWindShift.y);
                float lo = SAMPLE_TEXTURE3D_LOD(_ChNoise3D, sampler_ChNoise3D, q / 1500.0, 0).r;
                float md = SAMPLE_TEXTURE3D_LOD(_ChNoise3D, sampler_ChNoise3D, q / 420.0, 0).g;
                float hi = SAMPLE_TEXTURE3D_LOD(_ChNoise3D, sampler_ChNoise3D, q / 110.0, 0).b;

                // Base plate : coupe franche à la base du nuage (quelques pour cent de sa hauteur).
                float flatBase = smoothstep(0.0, 0.05, h);
                // Dôme : la masse se referme vers le haut ; le sommet bourgeonne (détail cellulaire hi).
                float dome = 1.0 - smoothstep(0.55, 1.0, h);
                float edge = smoothstep(0.15, 0.6, cover);
                float n = lo * 0.5 + md * 0.35 + hi * (0.15 + 0.2 * h);
                float thr = 0.50 - 0.18 * edge + 0.16 * h * h;
                // Bords nets : transition raide autour du seuil.
                float dens = saturate((n - thr) * 11.0);
                return dens * edge * flatBase * dome;
            }

            // Phase de diffusion vers l'avant (halo des nuages près du soleil).
            float Phase(float mu)
            {
                float g = 0.7;
                float g2 = g * g;
                float hg = (1.0 - g2) / pow(abs(1.0 + g2 - 2.0 * g * mu), 1.5) / (4.0 * 3.14159265);
                return 0.35 + 1.1 * hg;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float3 ro = _WorldSpaceCameraPos;
                float3 rd = normalize(i.worldPos - ro);

                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(suv);
                float camFwd = max(dot(rd, -UNITY_MATRIX_V[2].xyz), 1e-3);
                float sceneDist = LinearEyeDepth(rawDepth, _ZBufferParams) / camFwd;

                float B = _ChCloudBase;
                float Tt = B + _ChSlab;
                float ry = rd.y;
                if (abs(ry) < 1e-4) ry = 1e-4;
                float t0 = (B - ro.y) / ry;
                float t1 = (Tt - ro.y) / ry;
                float tEnter = max(min(t0, t1), 0.0);
                float tExit = min(max(t0, t1), min(sceneDist, _ChMaxDist));
                if (tExit <= tEnter) return float4(0.0, 0.0, 0.0, 0.0);

                int nSteps = (int)_ChCloudSteps;
                int nLight = (int)_ChLightSteps;
                float dt = (tExit - tEnter) / (float)nSteps;
                float jitter = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715))));
                float mu = dot(rd, _ChSunDir.xyz);
                float ph = Phase(mu);
                float lightStep = 55.0;

                float3 acc = float3(0.0, 0.0, 0.0);
                float T = 1.0;
                for (int s = 0; s < nSteps; s++)
                {
                    float t = tEnter + (s + jitter) * dt;
                    float3 p = ro + rd * t;
                    float d = CloudDensity(p);
                    if (d > 0.002)
                    {
                        float lod = 0.0;
                        for (int l = 1; l <= nLight; l++)
                        {
                            lod += CloudDensity(p + _ChSunDir.xyz * (l * lightStep));
                        }
                        float sunT = exp(-lod * lightStep * _ChExtinction);
                        float cover, top;
                        float hc = max(ColumnHeight(p, cover, top), 0.0);
                        // Base sombre (peu de lumière qui remonte), sommet éclairé par le soleil et le ciel.
                        float shade = lerp(0.45, 1.0, smoothstep(0.0, 0.5, hc));
                        float3 direct = _ChSunColor.rgb * sunT * ph * shade;
                        float3 amb = lerp(_ChAmbBottom.rgb * 0.7, _ChAmbTop.rgb, saturate(hc * 1.4));
                        float ext = _ChExtinction * d;
                        float tr = exp(-ext * dt);
                        acc += T * (direct + amb) * (1.0 - tr);
                        T *= tr;
                        if (T < 0.02) break;
                    }
                }

                float fog = exp(-_ChCloudFog * tEnter);
                float alpha = 1.0 - T;
                float3 col = lerp(_ChHaze.rgb * alpha, acc * 1.25, fog);
                return float4(col, alpha);
            }
            ENDHLSL
        }
    }
}
