// URP 2D Sprite-Unlit-Default with hue-band recolouring (see HueShiftBands.hlsl).
// Use for the player's Full Spin body material (WeaponAttackController.fullSpinBodyMaterial) so the variant
// colours survive the swap to the bright unlit look. Per-instance colours come from the SpriteHueShift component.
Shader "Custom/Sprite Hue Shift (Unlit)"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        [Header(Band 1 Armor)]
        _Band1Hue("Hue (deg)", Range(0, 360)) = 222
        _Band1Range("Range +/- (deg)", Range(0, 90)) = 14
        _Band1Softness("Softness (deg)", Range(0, 45)) = 6
        _Band1Shift("Hue Shift (deg)", Range(-180, 180)) = 0
        _Band1Saturation("Saturation x", Range(0, 2)) = 1
        _Band1Brightness("Brightness x", Range(0, 2)) = 1

        [Header(Band 2 Visor and Glow)]
        _Band2Hue("Hue (deg)", Range(0, 360)) = 188
        _Band2Range("Range +/- (deg)", Range(0, 90)) = 12
        _Band2Softness("Softness (deg)", Range(0, 45)) = 6
        _Band2Shift("Hue Shift (deg)", Range(-180, 180)) = 0
        _Band2Saturation("Saturation x", Range(0, 2)) = 1
        _Band2Brightness("Brightness x", Range(0, 2)) = 1

        [Header(Common)]
        _MinSaturation("Ignore Below Saturation", Range(0, 1)) = 0.08
        [Toggle] _ShowBands("Debug: Show Bands", Float) = 0

        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "HueShiftBandsProperties.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment HueUnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                HUE_SHIFT_BAND_PROPERTIES
            CBUFFER_END

            #include "HueShiftBands.hlsl"

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 HueUnlitFragment(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                tex.rgb = ApplyHueBands(tex.rgb);
                return input.color * tex;
            }
            ENDHLSL
        }
    }
}
