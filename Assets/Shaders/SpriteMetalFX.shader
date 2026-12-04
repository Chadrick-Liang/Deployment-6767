// Unlit overlay for metal sprites (drawn on top of the lit sprite, same shape):
//  - Sheen: the artwork recoloured by brightness (Dark -> Bright colour), drawn at Sheen Alpha, so the metal keeps
//    a chrome / dark-metal look whatever the room lighting is.
//  - Shine: a soft band that sweeps across in WORLD space (so it runs along the whole arm, not per piece).
//  - Prism: the shine and a faint tint cycle through the rainbow along the band (0 = plain Shine Color).
// Vertex colour (SpriteRenderer.color) multiplies the result.
Shader "Custom/Sprite Metal FX"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DarkColor ("Sheen Dark", Color) = (0.55, 0.6, 0.7, 1)
        _BrightColor ("Sheen Bright", Color) = (1, 1, 1, 1)
        _Boost ("Sheen Brightness", Range(0.3, 3)) = 1.2
        _SheenAlpha ("Sheen Alpha", Range(0, 1)) = 0.45
        _ShineColor ("Shine Color (alpha = strength)", Color) = (1, 1, 1, 0.9)
        _ShineWidth ("Shine Width (world)", Float) = 0.6
        _ShinePeriod ("Shine Spacing (world)", Float) = 9
        _ShineSpeed ("Shine Speed (world/s)", Float) = 4
        _ShineDir ("Shine Direction (xy)", Vector) = (0.8, 0.6, 0, 0)
        _Prism ("Prism (rainbow shine)", Range(0, 1)) = 0
        _PrismTint ("Prism Tint (whole sheen)", Range(0, 1)) = 0
        _PrismScale ("Prism Bands per World Unit", Float) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };

            sampler2D _MainTex;
            fixed4 _DarkColor, _BrightColor, _ShineColor;
            half _Boost, _SheenAlpha, _ShineWidth, _ShinePeriod, _ShineSpeed, _Prism, _PrismTint, _PrismScale;
            float4 _ShineDir;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                return o;
            }

            half3 Hue(half h)
            {
                half3 k = saturate(abs(frac(h + half3(0, 2.0/3.0, 1.0/3.0)) * 6 - 3) - 1);
                return lerp(half3(1,1,1), k, 0.85);   // rainbow
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                half l = saturate(dot(c.rgb, half3(0.299, 0.587, 0.114)) * _Boost);
                half3 sheen = lerp(_DarkColor.rgb, _BrightColor.rgb, l);

                float2 dir = normalize(_ShineDir.xy + 1e-5);
                float d = dot(i.world, dir);
                float p = frac((d - _Time.y * _ShineSpeed) / max(0.01, _ShinePeriod)) * _ShinePeriod;
                float sd = p < _ShinePeriod * 0.5 ? p : p - _ShinePeriod;     // signed distance to the band centre
                float w = max(0.01, _ShineWidth);
                half band = 1 - smoothstep(0, w, abs(sd));
                half core = 1 - smoothstep(0, w * 0.22, abs(sd));

                // Prism: the spectrum spread ACROSS the band (red on one side, violet on the other), white-hot core.
                half3 across = Hue(saturate(sd / (2 * w) + 0.5) * 0.85);
                half3 tintBands = Hue(d * _PrismScale - _Time.y * 0.15);
                sheen = lerp(sheen, sheen * tintBands * 1.15, _PrismTint);
                half3 shine = lerp(_ShineColor.rgb, across, _Prism);
                shine = lerp(shine, half3(1, 1, 1), core * _Prism * 0.8);

                half a = saturate(_SheenAlpha + band * _ShineColor.a);
                half3 rgb = lerp(sheen, shine, saturate(band * _ShineColor.a / max(a, 1e-3)));
                return fixed4(rgb, c.a * a) * i.color;
            }
            ENDCG
        }
    }
}
