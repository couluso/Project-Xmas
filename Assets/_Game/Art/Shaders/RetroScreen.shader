// Passe plein écran "VHS / PS1 propre" : pixellisation douce, quantification des couleurs avec dithering,
// décalage chromatique, ondulation de lignes et scanlines. Utilisé par un Full Screen Pass Renderer Feature.
Shader "Mowtow/RetroScreen"
{
    Properties
    {
        _VerticalResolution ("Résolution verticale", Float) = 480
        _ColorLevels ("Niveaux de couleur", Float) = 40
        _DitherStrength ("Dithering", Range(0, 1)) = 0.35
        _ChromaOffset ("Décalage chromatique", Range(0, 0.01)) = 0.0012
        _Wobble ("Ondulation des lignes", Range(0, 0.01)) = 0.0004
        _ScanlineIntensity ("Scanlines", Range(0, 1)) = 0.03
        _Distortion ("Distorsion (stress)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "RetroScreen"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _VerticalResolution;
            float _ColorLevels;
            float _DitherStrength;
            float _ChromaOffset;
            float _Wobble;
            float _ScanlineIntensity;
            float _Distortion;
            // Global, écrit par StressManager (Shader.SetGlobalFloat) : le matériau asset reste intact
            float _MowtowStress;
            // Globales écrites par Phone : coins du téléphone à l'écran (0-1), laissé net
            float4 _MowtowPhoneA, _MowtowPhoneB;
            float _MowtowPhoneMask;

            float Edge(float2 p, float2 a, float2 b) { return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x); }

            bool InPhone(float2 uv)
            {
                if (_MowtowPhoneMask < 0.5) return false;
                float e0 = Edge(uv, _MowtowPhoneA.xy, _MowtowPhoneA.zw), e1 = Edge(uv, _MowtowPhoneA.zw, _MowtowPhoneB.xy);
                float e2 = Edge(uv, _MowtowPhoneB.xy, _MowtowPhoneB.zw), e3 = Edge(uv, _MowtowPhoneB.zw, _MowtowPhoneA.xy);
                return (e0 >= 0 && e1 >= 0 && e2 >= 0 && e3 >= 0) || (e0 <= 0 && e1 <= 0 && e2 <= 0 && e3 <= 0);
            }

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            float Bayer4(uint2 p)
            {
                const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                return m[(p.y & 3) * 4 + (p.x & 3)] / 16.0 - 0.5;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                if (InPhone(uv)) return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 res = float2(_VerticalResolution * aspect, _VerticalResolution);

                // Ondulation horizontale par ligne (+ distorsion de stress)
                float distortion = max(_Distortion, _MowtowStress);
                float lineId = floor(uv.y * res.y);
                float t = floor(_Time.y * 24.0);
                float n = Hash(lineId + t * 37.0) - 0.5;
                float wave = sin(uv.y * 40.0 + _Time.y * 6.0) * 0.004 * distortion;
                uv.x += n * (_Wobble + distortion * 0.006) + wave;

                // Pixellisation
                float2 puv = (floor(uv * res) + 0.5) / res;

                float chroma = _ChromaOffset * (1.0 + distortion * 4.0);
                half r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, puv + float2(chroma, 0)).r;
                half g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, puv).g;
                half b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, puv - float2(chroma, 0)).b;
                half3 col = half3(r, g, b);

                // Quantification en espace sRGB avec dithering ordonné
                col = LinearToSRGB(saturate(col));
                uint2 pix = (uint2)floor(uv * res);
                float d = Bayer4(pix) * _DitherStrength;
                col = floor(col * _ColorLevels + 0.5 + d) / _ColorLevels;

                // Scanlines
                float scan = fmod(lineId, 2.0);
                col *= 1.0 - _ScanlineIntensity * scan;

                col = SRGBToLinear(saturate(col));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
