// Unlit sprite with a crisp rainbow outline and a soft rainbow glow, drawn in ONE pass (no stacked copies,
// so it stays sharp at any size). The rim is a hard edge of _OutlinePx texels; the glow is a soft falloff out
// to _GlowPx texels. The rainbow runs along the edge in world space and slowly cycles.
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
        _SheenColor ("Sheen Color (alpha = strength)", Color) = (1, 1, 1, 0.45)
        _SheenSpeed ("Sheen Speed (world units/s)", Float) = 1.5
        _SheenWidth ("Sheen Width (world)", Float) = 0.5
        _SheenSpacing ("Sheen Spacing (world)", Float) = 6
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
            float _OutlinePx, _GlowPx, _GlowAlpha, _OutlineAlpha, _HueScale, _HueSpeed, _Saturation, _SheenSpeed, _SheenWidth, _SheenSpacing; fixed4 _SheenColor;

            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy; return o;
            }
            half3 Hue(half h) { half3 k = saturate(abs(frac(h + half3(0, 2.0/3.0, 1.0/3.0)) * 6 - 3) - 1); return lerp(half3(1,1,1), k, _Saturation); }

            // Largest alpha found on a ring of 16 samples at 'r' texels.
            half Ring(float2 uv, float r)
            {
                half m = 0;
                [unroll] for (int i = 0; i < 16; i++)
                {
                    float a = i * 0.39269908;   // 2*pi/16
                    m = max(m, tex2D(_MainTex, uv + float2(cos(a), sin(a)) * r * _MainTex_TexelSize.xy).a);
                }
                return m;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                half3 rainbow = Hue(dot(i.world, float2(0.7, 0.7)) * _HueScale - _Time.y * _HueSpeed);

                // Crisp rim: is there solid art within the outline radius? (two rings so thin parts aren't missed)
                half near = max(Ring(i.uv, _OutlinePx), Ring(i.uv, _OutlinePx * 0.5));
                half rim = step(0.5, near) * (1 - step(0.5, c.a));

                // Soft glow: how close the art is, out to the glow radius.
                half g = 0;
                g = max(g, Ring(i.uv, _GlowPx * 0.33) * 1.0);
                g = max(g, Ring(i.uv, _GlowPx * 0.66) * 0.55);
                g = max(g, Ring(i.uv, _GlowPx) * 0.25);
                half glow = g * _GlowAlpha * (1 - rim) * (1 - c.a);

                // Sheen: a soft diagonal band of light sliding across the art at _SheenSpeed.
                float d = dot(i.world, float2(0.8, 0.6)) - _Time.y * _SheenSpeed;
                float p = frac(d / max(0.01, _SheenSpacing)) * _SheenSpacing;
                half band = 1 - smoothstep(0, max(0.01, _SheenWidth), min(p, _SheenSpacing - p));
                c.rgb = lerp(c.rgb, _SheenColor.rgb, band * _SheenColor.a * c.a);

                // Composite: art over rim over glow.
                half3 rgb = rainbow; half a = max(glow, rim * _OutlineAlpha);
                rgb = lerp(rgb, c.rgb, c.a);
                a = c.a + a * (1 - c.a);
                return fixed4(rgb, a) * i.color;
            }
            ENDCG
        }
    }
}
