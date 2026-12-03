// Unlit sprite shader that recolours the artwork by brightness: dark pixels -> Dark Color, bright pixels -> Bright Color.
// Keeps the sprite's shape and shading but in a new hue (e.g. the player's blue slash drawn red for the clones).
// Vertex colour (SpriteRenderer.color) multiplies the result, so its alpha still fades the sprite.
Shader "Custom/Sprite Color Remap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DarkColor ("Dark Color", Color) = (0.45, 0.0, 0.05, 1)
        _BrightColor ("Bright Color", Color) = (1, 0.6, 0.55, 1)
        _Boost ("Brightness Boost", Range(0.5, 3)) = 1.2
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
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _DarkColor;
            fixed4 _BrightColor;
            half _Boost;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                half l = saturate(max(c.r, max(c.g, c.b)) * _Boost);
                fixed3 rgb = lerp(_DarkColor.rgb, _BrightColor.rgb, l);
                return fixed4(rgb, c.a) * i.color;
            }
            ENDCG
        }
    }
}
