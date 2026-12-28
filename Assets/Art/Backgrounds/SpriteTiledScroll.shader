Shader "AstraBricks/Sprite Tiled Scroll"
{
    // Sprite shader that honours the material tiling/offset (_MainTex_ST), so a background scrolls by
    // sliding UVs instead of moving the object. _SpriteUV and _SpriteTexel (written by BackgroundLayer
    // into the layer's material) make a sprite sliced out of a sheet tile only its own rectangle.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        // UV rectangle of the sprite inside its texture: x, y = bottom-left corner, z, w = size (0..1).
        // Lets a sprite sliced out of an atlas or a sheet tile only its own part instead of the whole texture.
        _SpriteUV ("Sprite UV Rect", Vector) = (0, 0, 1, 1)
        // Texel size (xy = 1/width, 1/height) and texture size (zw = width, height) of the sprite texture.
        _SpriteTexel ("Sprite Texel Size and Texture Size", Vector) = (0, 0, 0, 0)
        _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _SpriteUV;
            float4 _SpriteTexel;
            fixed4 _Color;

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                // Raw sprite UV goes to the fragment: the tiling is applied there, after the wrap, so the
                // wrap stays inside the sliced sprite and never interpolates across a seam.
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Back to the sprite's own 0..1 space first, then tile and offset (material _MainTex_ST)
                // inside that rectangle only: the wrap stays inside the sliced sprite, never reaching
                // the rest of the sheet.
                float2 spriteUv = (i.uv - _SpriteUV.xy) / max(_SpriteUV.zw, float2(0.00001, 0.00001));
                float2 tiled = frac(spriteUv * _MainTex_ST.xy + _MainTex_ST.zw);
                float2 texSize = _SpriteTexel.zw;
                float2 rectPixels = _SpriteUV.zw * texSize;
                // Texel centres of the rectangle, so the filter never bleeds a neighbour sprite of the sheet.
                // Without texel info (a plain material) the tiled UV is used as is.
                float2 uv = texSize.x > 0.5
                    ? _SpriteUV.xy + (tiled * max(rectPixels - 1.0, float2(1.0, 1.0)) + 0.5) * _SpriteTexel.xy
                    : tiled;

                fixed4 c = tex2D(_MainTex, uv) * i.color;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
