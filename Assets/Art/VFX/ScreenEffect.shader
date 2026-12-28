Shader "AstraBricks/Screen Effect"
{
    // Full-screen camera post effect driven by ScreenEffect.cs.
    // Pass 0: one direction of a 9-tap box blur (run on a half-resolution buffer, horizontal and vertical).
    // Pass 1: combine the sharp frame with the blurred one and lay the screen overlays on top:
    //         vignette (corners), flat dim and flat flash.
    // Every overlay is a strength in 0..1 set from the script; 0 leaves the frame untouched.
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float2 _BlurDir;
            float _BlurRadius;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 delta = _BlurDir * _MainTex_TexelSize.xy * _BlurRadius;

                fixed4 sum = tex2D(_MainTex, i.uv);
                sum += tex2D(_MainTex, i.uv + delta * 1.5);
                sum += tex2D(_MainTex, i.uv - delta * 1.5);
                sum += tex2D(_MainTex, i.uv + delta * 3.0);
                sum += tex2D(_MainTex, i.uv - delta * 3.0);
                sum += tex2D(_MainTex, i.uv + delta * 4.5);
                sum += tex2D(_MainTex, i.uv - delta * 4.5);

                return sum / 7.0;
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;     // blurred frame, or the source itself when the blur is off
            sampler2D _SharpTex;    // original sharp frame
            float _BlurMix;

            fixed4 _VignetteColor;
            float _VignetteStrength;
            float _VignetteInner;
            float _VignetteOuter;

            fixed4 _DimColor;
            float _DimAlpha;

            fixed4 _FlashColor;
            float _FlashAlpha;

            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 sharp = tex2D(_SharpTex, i.uv);
                fixed4 blurred = tex2D(_MainTex, i.uv);
                fixed4 c = lerp(sharp, blurred, saturate(_BlurMix));

                // Vignette: radial distance from the centre is normalised so the corners sit at 1
                // on any aspect ratio.
                float2 p = i.uv * 2.0 - 1.0;
                float d = length(p) * 0.70710678;
                float v = smoothstep(_VignetteInner, _VignetteOuter, d) * _VignetteStrength;
                c.rgb = lerp(c.rgb, _VignetteColor.rgb, saturate(v));

                // Flat dim over the whole frame.
                c.rgb = lerp(c.rgb, _DimColor.rgb, saturate(_DimAlpha));

                // Flat flash on top of everything.
                c.rgb = lerp(c.rgb, _FlashColor.rgb, saturate(_FlashAlpha));

                c.a = 1.0;
                return c;
            }
            ENDCG
        }
    }
}
