// Unlit sprite with a crisp outline and a soft glow, in ONE pass (no stacked copies, so it stays sharp at any size).
// The rim is a hard edge of _OutlinePx texels; the glow is ONE smooth falloff out to _GlowPx texels (no bands).
// Colour: a rainbow that runs along the edge in world space and slowly cycles, mixed toward _Tint by _RainbowMix
// (1 = full rainbow, 0 = solid _Tint, e.g. purple for the void hand).
// Per-renderer switches (HandGlowSet sets them with a property block):
//   _ShowArt = 0     draws only the outline + glow (an "outline pass" sorted BEHIND the art, so overlapping
//                    effects merge into one shape with a single outline around the whole thing)
//   _ShowOutline = 0 draws only the art (+ sheen)
//   _AspectX         texels in X per texel in Y for the same world distance (keeps the rim even on stretched sprites)
// _OutlinePx / _GlowPx are set per renderer (HandGlowSet keeps them constant in world units).
Shader "Custom/Sprite Rainbow Outline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _OutlinePx ("Outline Width (texels)", Float) = 6
        _GlowPx ("Glow Width (texels)", Float) = 20
        _GlowAlpha ("Glow Strength", Range(0, 1)) = 0.55
        _OutlineAlpha ("Outline Strength", Range(0, 1)) = 1
        _HueScale ("Rainbow Bands per World Unit", Float) = 0.6
        _HueSpeed ("Rainbow Cycle Speed", Float) = 0.35
        _Saturation ("Rainbow Saturation", Range(0, 1)) = 0.75
        _Tint ("Tint (used where Rainbow Mix < 1)", Color) = (1, 1, 1, 1)
        _RainbowMix ("Rainbow Mix (0 = solid tint)", Range(0, 1)) = 1
        _SheenColor ("Sheen Color (alpha = strength)", Color) = (1, 1, 1, 0.45)
        _SheenSpeed ("Sheen Speed (world units/s)", Float) = 1.5
        _SheenWidth ("Sheen Width (world)", Float) = 0.5
        _SheenSpacing ("Sheen Spacing (world)", Float) = 6
        [PerRendererData] _ShowArt ("Show Art", Float) = 1
        [PerRendererData] _ShowOutline ("Show Outline", Float) = 1
        [PerRendererData] _AspectX ("Aspect X", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off Lighting Off ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };
            sampler2D _MainTex; float4 _MainTex_TexelSize;
            float _OutlinePx, _GlowPx, _GlowAlpha, _OutlineAlpha, _HueScale, _HueSpeed, _Saturation, _RainbowMix;
            float _SheenSpeed, _SheenWidth, _SheenSpacing, _ShowArt, _ShowOutline, _AspectX;
            fixed4 _SheenColor, _Tint;

            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy; return o;
            }
            half3 Hue(half h) { half3 k = saturate(abs(frac(h + half3(0, 2.0/3.0, 1.0/3.0)) * 6 - 3) - 1); return lerp(half3(1,1,1), k, _Saturation); }

            float2 Offset(float a, float r) { return float2(cos(a) * r * _AspectX, sin(a) * r) * _MainTex_TexelSize.xy; }

            // Largest alpha on a ring of 16 samples at 'r' texels (for the crisp rim).
            half RingMax(float2 uv, float r)
            {
                half m = 0;
                [unroll] for (int i = 0; i < 16; i++) m = max(m, tex2D(_MainTex, uv + Offset(i * 0.39269908, r)).a);
                return m;
            }

            // Average alpha on a ring of 12 samples at 'r' texels (for the smooth glow).
            half RingAvg(float2 uv, float r, float twist)
            {
                half s = 0;
                [unroll] for (int i = 0; i < 12; i++) s += tex2D(_MainTex, uv + Offset(i * 0.52359878 + twist, r)).a;
                return s / 12;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                half3 rainbow = Hue(dot(i.world, float2(0.7, 0.7)) * _HueScale - _Time.y * _HueSpeed);
                half3 edgeCol = lerp(_Tint.rgb, rainbow, _RainbowMix);

                // Sheen: a soft diagonal band of light sliding across the art at _SheenSpeed.
                float d = dot(i.world, float2(0.8, 0.6)) - _Time.y * _SheenSpeed;
                float p = frac(d / max(0.01, _SheenSpacing)) * _SheenSpacing;
                half band = 1 - smoothstep(0, max(0.01, _SheenWidth), min(p, _SheenSpacing - p));
                c.rgb = lerp(c.rgb, _SheenColor.rgb, band * _SheenColor.a * c.a);

                half rim = 0, glow = 0;
                if (_ShowOutline > 0.5)
                {
                    // Crisp rim: one solid band (two rings so thin parts aren't missed).
                    half near = max(RingMax(i.uv, _OutlinePx), RingMax(i.uv, _OutlinePx * 0.5));
                    rim = step(0.5, near) * (1 - step(0.5, c.a));

                    // Soft glow: average coverage at several radii, blended into one smooth falloff.
                    half g = RingAvg(i.uv, _GlowPx * 0.25, 0.0) * 1.0
                           + RingAvg(i.uv, _GlowPx * 0.5, 0.26) * 0.75
                           + RingAvg(i.uv, _GlowPx * 0.75, 0.13) * 0.5
                           + RingAvg(i.uv, _GlowPx, 0.39) * 0.25;
                    g = smoothstep(0, 1, saturate(g * 0.8));
                    glow = g * _GlowAlpha * (1 - rim) * (1 - c.a);
                }

                // Composite: art over rim over glow.
                half a = max(glow, rim * _OutlineAlpha * _Tint.a);
                if (_ShowArt < 0.5) return fixed4(edgeCol, a) * i.color;
                half3 rgb = lerp(edgeCol, c.rgb, c.a);
                a = c.a + a * (1 - c.a);
                return fixed4(rgb, a) * i.color;
            }
            ENDCG
        }
    }
}
