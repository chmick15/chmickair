// Carte 2D des cumulus (vue du dessus), remplie chaque fois que la météo change.
// Pour chaque texel (monde x,z) : R = couverture de la colonne (0..1), G = hauteur du sommet
// au-dessus de la base (m), en dôme (sqrt(1 - d²)) par cumulus. Les cumulus viennent de
// Weather.Clouds() : tableaux globaux _ChCloudA (x, base, z, rayon) et _ChCloudB (épaisseur, alpha).
// Le texel (px, py) est lu par le ciel à uv = pixel / taille : même convention des deux côtés.
Shader "ChMickair/CloudMap"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "CloudMap"
            Cull Off
            ZWrite Off
            ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _ChCloudA[64];
            float4 _ChCloudB[64];
            float _ChCloudCount;
            float4 _ChMapCenter;   // xy : centre de la carte (monde x, z)
            float _ChMapSize;      // côté de la carte (m)
            float _ChMapRes;       // résolution de la carte (texels)
            float _ChCoverage;     // couverture globale (0..1.5)

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = float4(v.positionOS.xy, 0.0, 1.0);   // quad plein écran en espace écran
                return o;
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.positionCS.xy / _ChMapRes;
                float2 p = _ChMapCenter.xy + (uv - 0.5) * _ChMapSize;
                float cov = 0.0;
                float top = 0.0;
                int n = (int)_ChCloudCount;
                for (int k = 0; k < n; k++)
                {
                    float4 a = _ChCloudA[k];
                    float4 b = _ChCloudB[k];
                    float d = length(p - a.xz) / max(a.w, 1.0);
                    if (d >= 1.0) continue;
                    float dome = sqrt(saturate(1.0 - d * d));
                    cov = max(cov, b.y * smoothstep(1.0, 0.35, d));
                    top = max(top, b.x * dome);
                }
                return float4(saturate(cov * _ChCoverage), top, 0.0, 1.0);
            }
            ENDHLSL
        }
    }
}
