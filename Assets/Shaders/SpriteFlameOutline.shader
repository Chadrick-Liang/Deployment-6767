// Solid-colour sprite silhouette for SpriteOutlineGlow copies.
// _Flame = 0: plain vertex-colour silhouette (same look as GUI/Text Shader).
// _Flame = 1: each pixel is coloured from upward-scrolling world-space noise through a 4-colour
//             palette (different sections of the outline glow different colours), and the edges
//             ripple with travelling waves.
Shader "Custom/SpriteFlameOutline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Flame ("Flame Amount", Range(0, 1)) = 0
        _Color0 ("Palette 0", Color) = (0.25, 0.95, 1, 1)
        _Color1 ("Palette 1", Color) = (1, 0.35, 0.8, 1)
        _Color2 ("Palette 2", Color) = (1, 0.9, 0.3, 1)
        _Color3 ("Palette 3", Color) = (1, 0.5, 0.15, 1)
        _NoiseScale ("Colour Patch Scale (per unit)", Float) = 3.5
        _RiseSpeed ("Colour Rise Speed", Float) = 1.2
        _WaveAmp ("Wave Amplitude (texels)", Float) = 1.2
        _WaveFreq ("Wave Frequency (per unit)", Float) = 9
        _WaveSpeed ("Wave Speed", Float) = 6
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Lighting Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float _Flame;
                half4 _Color0, _Color1, _Color2, _Color3;
                float _NoiseScale, _RiseSpeed, _WaveAmp, _WaveFreq, _WaveSpeed;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings  { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float2 worldXY : TEXCOORD1; };

            Varyings vert (Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.worldXY = TransformObjectToWorld(v.positionOS.xyz).xy;
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            half3 palette(float t)
            {
                t = saturate(t) * 3.0;
                half3 c = lerp(_Color0.rgb, _Color1.rgb, saturate(t));
                c = lerp(c, _Color2.rgb, saturate(t - 1.0));
                c = lerp(c, _Color3.rgb, saturate(t - 2.0));
                return c;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 w = i.worldXY;

                // Travelling waves: nudge the lookup sideways/vertically so the silhouette edge ripples.
                float2 wave = float2(
                    sin(w.y * _WaveFreq - t * _WaveSpeed) + 0.5 * sin(w.y * _WaveFreq * 2.3 + t * _WaveSpeed * 1.7),
                    sin(w.x * _WaveFreq * 0.8 - t * _WaveSpeed * 1.3)) * (0.67 * _WaveAmp * _Flame);
                float2 uv = i.uv + wave * _MainTex_TexelSize.xy;

                half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a * i.color.a;

                // Colour patches rising upward (two octaves, slightly stretched vertically like flames).
                float2 np = float2(w.x * _NoiseScale, w.y * _NoiseScale * 0.6 - t * _RiseSpeed);
                float n = valueNoise(np) * 0.65 + valueNoise(np * 2.1 + 17.0) * 0.35;
                n = smoothstep(0.2, 0.8, n);
                half3 flameCol = palette(n);

                // Brighter, flickering "hot" spots.
                half flicker = 0.8 + 0.2 * valueNoise(np * 3.0 + t * 2.0);

                half3 rgb = lerp(i.color.rgb, flameCol, _Flame);
                alpha *= lerp(1.0, flicker, _Flame);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
