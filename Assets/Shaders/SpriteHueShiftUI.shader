// UI (Canvas Image) version of the Sprite Hue Shift shaders: same hue-band recolouring (HueShiftBands.hlsl),
// for showing a player colour variant in UI, e.g. the Skin Unlocked popup after the Release cutscene.
// Band hues default to the same values as SpriteHueShift; set shifts with PlayerColorVariants.ApplyTo(material, variant).
Shader "Custom/Sprite Hue Shift (UI)"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _Band1Hue("Band 1 Hue (deg)", Range(0, 360)) = 222
        _Band1Range("Band 1 Range +/- (deg)", Range(0, 90)) = 14
        _Band1Softness("Band 1 Softness (deg)", Range(0, 45)) = 6
        _Band1Shift("Band 1 Hue Shift (deg)", Range(-180, 180)) = 0
        _Band1Saturation("Band 1 Saturation x", Range(0, 2)) = 1
        _Band1Brightness("Band 1 Brightness x", Range(0, 2)) = 1

        _Band2Hue("Band 2 Hue (deg)", Range(0, 360)) = 188
        _Band2Range("Band 2 Range +/- (deg)", Range(0, 90)) = 12
        _Band2Softness("Band 2 Softness (deg)", Range(0, 45)) = 6
        _Band2Shift("Band 2 Hue Shift (deg)", Range(-180, 180)) = 0
        _Band2Saturation("Band 2 Saturation x", Range(0, 2)) = 1
        _Band2Brightness("Band 2 Brightness x", Range(0, 2)) = 1

        _MinSaturation("Ignore Below Saturation", Range(0, 1)) = 0.08
        [Toggle] _ShowBands("Debug: Show Bands", Float) = 0

        // Standard UI stencil / masking properties.
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "HueShiftBandsProperties.hlsl"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            HUE_SHIFT_BAND_PROPERTIES

            #include "HueShiftBands.hlsl"

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                half4 c = tex2D(_MainTex, i.uv);
                c.rgb = ApplyHueBands(c.rgb);
                return c * i.color;
            }
            ENDCG
        }
    }
}
