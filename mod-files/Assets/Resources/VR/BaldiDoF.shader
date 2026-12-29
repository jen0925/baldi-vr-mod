// Dynamic depth of field (12-18, a tester): things nearer or farther than
// the focus get blurry, more the further off they are. One pass: a disk of
// taps round each pixel, each tap only counted as far as its own blur
// reaches, so sharp things don't smear over the background.
Shader "Hidden/BaldiDoF"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D_float _CameraDepthTexture;
            float _Focus;      // eye distance that is sharp
            float _Band;       // how deep the sharp zone is
            float _MaxBlur;    // biggest blur, in pixels
            float _Near;       // how much near things blur (0..1)

            float Coc(float2 uv)
            {
                float d = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv));
                float off = d - _Focus;
                float c = off > 0 ? saturate((off - _Band) / max(_Focus * 1.5, 4.0)) : saturate((-off - _Band * 0.5) / max(_Focus * 0.6, 1.0)) * _Near;
                return c;
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float here = Coc(i.uv);
                fixed4 sum = tex2D(_MainTex, i.uv);
                float total = 1.0;
                const int TAPS = 32;
                for (int k = 1; k <= TAPS; k++)
                {
                    float r = sqrt(k / (float)TAPS);
                    float a = k * 2.39996;
                    float2 o = float2(cos(a), sin(a)) * r * _MaxBlur;
                    float2 uv = i.uv + o * _MainTex_TexelSize.xy;
                    float c = Coc(uv);
                    // a tap counts if its own blur, or this pixel's, reaches this far
                    float reach = max(min(c, here * 1.2), c) * _MaxBlur;
                    float w = saturate(reach - r * _MaxBlur + 1.0) * step(0.001, max(c, here));
                    sum += tex2D(_MainTex, uv) * w;
                    total += w;
                }
                return sum / total;
            }
            ENDCG
        }
    }
}
