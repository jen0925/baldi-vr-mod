// High Graphics screen effects (a tester, 11-24), in the style of "Baldi's Basics
// but With High Graphics Remastered": chromatic aberration (red and blue
// pulled apart toward the edges of the view) and camera motion blur (the view
// smeared the way the camera turned this frame). Drawn last over the whole
// view by HighGraphicsFX; the quad's corners are already the view's corners.
Shader "Hidden/BaldiVR/HighGfxFX"
{
    SubShader
    {
        Tags { "Queue" = "Overlay+100" "RenderType" = "Overlay" "IgnoreProjector" = "True" }
        ZTest Always ZWrite Off Cull Off
        GrabPass { "_HGGrab" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _HGGrab;
            float _HGFringe;
            float4 _HGBlur;

            struct v2f { float4 pos : SV_POSITION; float4 grab : TEXCOORD0; };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = float4(vertex.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                o.grab = ComputeGrabScreenPos(o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.grab.xy / i.grab.w;
                float2 c = uv - 0.5;
                float2 off = c * dot(c, c) * _HGFringe;
                // Chromatic aberration as a real lens spreads it: a smooth
                // rainbow from red on one side through green to blue on the
                // other (8 steps), not three hard copies.
                const int Steps = 8;
                bool blurring = dot(_HGBlur.xy, _HGBlur.xy) > 1e-8;
                int taps = blurring ? 5 : 1;
                fixed3 col = 0, weight = 0;
                for (int k = 0; k < Steps; k++)
                {
                    float s = (k + 0.5) / Steps;                 // 0 red side .. 1 blue side
                    fixed3 w = saturate(fixed3(1.5 - 3.0 * s, 1.0 - abs(s - 0.5) * 3.0, 3.0 * s - 1.5)) + 0.02;
                    float2 at = uv + off * (s * 2.0 - 1.0);
                    fixed3 got = 0;
                    for (int b = 0; b < taps; b++)
                    {
                        float2 u = at + (blurring ? _HGBlur.xy * (b / 4.0 - 0.5) : 0);
                        got += tex2D(_HGGrab, u).rgb;
                    }
                    col += got / taps * w;
                    weight += w;
                }
                col /= weight;
                // A tiny grain (less than one shade) so smooth, dark light
                // never shows steps (banding).
                float n = frac(sin(dot(floor(uv * _ScreenParams.xy), float2(12.9898, 78.233))) * 43758.5453);
                col += (n - 0.5) / 255.0 * 1.5;
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
