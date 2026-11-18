// Suspentes : rubans orientés caméra, élargis dans l'espace écran.
// Chaque segment = 4 sommets (les deux extrémités × deux côtés). Le sommet porte
// sa position, l'autre extrémité (TEXCOORD1) et (côté, diamètre réel en m, signe, opacité).
// Une suspente de 1-2 mm reste visible de loin : on dessine au minimum _MinPixels
// de large et on réduit l'opacité en proportion (couverture de pixel = anticrénelage).
Shader "ChMickair/Line"
{
    Properties
    {
        _MinPixels ("Largeur mini (px)", Float) = 1.3
        _Brightness ("Luminosité", Float) = 1.0
        _MinAlpha ("Opacité mini (lignes lointaines)", Float) = 0.45
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Lines"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _MinPixels;
                float _Brightness;
                float _MinAlpha;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color : COLOR;
                float4 data : TEXCOORD0;   // x côté (−1/+1), y diamètre (m), z signe de direction, w opacité
                float3 other : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float edge : TEXCOORD0;
                float halfPx : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float4 p = TransformObjectToHClip(v.positionOS);
                float4 q = TransformObjectToHClip(v.other);
                // Découpage au plan proche : une extrémité derrière la caméra est ramenée sur
                // le segment (interpolation linéaire valable en espace de découpage).
                const float eps = 0.035;   // au-delà du plan proche de la caméra (0,03 m)
                float alive = 1.0;
                if (p.w < eps && q.w < eps) alive = 0.0;
                else if (p.w < eps) p = lerp(q, p, (q.w - eps) / (q.w - p.w));
                else if (q.w < eps) q = lerp(p, q, (p.w - eps) / (p.w - q.w));
                float2 half_scr = _ScreenParams.xy * 0.5;
                float pw = max(p.w, 1e-4);
                float qw = max(q.w, 1e-4);
                float2 ps = p.xy / pw * half_scr;
                float2 qs = q.xy / qw * half_scr;
                float2 dir = (qs - ps) * v.data.z;
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(1, 0);
                float2 nrm = float2(-dir.y, dir.x);
                float pxPerM = half_scr.y * abs(UNITY_MATRIX_P[1][1]) / pw;
                float wpx = v.data.y * pxPerM;
                float drawPx = max(wpx, _MinPixels);
                float cover = saturate(wpx / _MinPixels);
                float halfPx = drawPx * 0.5 + 1.0;
                p.xy += nrm * (v.data.x * halfPx) / half_scr * p.w;
                o.positionCS = p;
                o.edge = v.data.x * halfPx;
                o.halfPx = drawPx * 0.5;
                o.color = v.color;
                o.color.rgb *= _Brightness;
                o.color.a *= lerp(_MinAlpha, 1.0, cover) * v.data.w * alive;
                if (alive < 0.5) o.positionCS = float4(0, 0, -1, 1);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float a = saturate(i.halfPx + 0.5 - abs(i.edge));
                return half4(i.color.rgb, i.color.a * a);
            }
            ENDHLSL
        }
    }
}
