// Lamp glow (12-19, a tester): bright things (lamps, sunny windows, shine)
// glow softly round their edges. Pass 0 keeps only the bright part, pass 1
// shrinks with a soft blur, pass 2 grows back adding up, pass 3 adds the
// glow to the picture.
Shader "Hidden/BaldiGlow"
{
    Properties { _MainTex ("", 2D) = "white" {} _Glow ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize;
    sampler2D _Glow;
    float _Threshold, _Amount;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
    fixed4 Box(float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        return (tex2D(_MainTex, uv + o.xy) + tex2D(_MainTex, uv + o.zy) + tex2D(_MainTex, uv + o.xw) + tex2D(_MainTex, uv + o.zw)) * 0.25;
    }
    fixed4 Bright(v2f_img i) : SV_Target
    {
        fixed4 c = Box(i.uv, 1.0);
        float b = max(c.r, max(c.g, c.b));
        float k = saturate((b - _Threshold) / max(1.0 - _Threshold, 0.001));
        // 12-19: the sky never glows (it washed his sky colours out white)
        float d = Linear01Depth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv));
        k *= step(d, 0.995);
        return c * k * k;
    }
    fixed4 Down(v2f_img i) : SV_Target { return Box(i.uv, 1.0); }
    fixed4 Up(v2f_img i) : SV_Target { return Box(i.uv, 0.5); }
    fixed4 Add(v2f_img i) : SV_Target
    {
        fixed4 c = tex2D(_MainTex, i.uv);
        fixed3 g = tex2D(_Glow, i.uv).rgb * _Amount * fixed3(1.0, 0.96, 0.88);
        float3 col = c.rgb + g * (1.0 - c.rgb * 0.5);
        // 12-19 ("make the full game RTX"): movie-style colour - gentle
        // filmic curve (soft highlights, richer darks), a touch warmer in the
        // lights and cooler in the shadows, and softly darker corners.
        float3 film = col * (2.51 * col + 0.03) / (col * (2.43 * col + 0.59) + 0.14);
        col = lerp(col, saturate(film), 0.2);   // 12-19 "so dark and sad": less of the dark movie curve
        float lum = dot(col, float3(0.3, 0.59, 0.11));
        col *= lerp(float3(0.97, 0.99, 1.04), float3(1.03, 1.0, 0.96), saturate(lum * 1.4));
        float2 v = i.uv - 0.5;
        col *= 1.0 - 0.05 * smoothstep(0.25, 0.85, dot(v, v) * 2.2);   // barely-dark corners (12-19)
        // 12-19 (a tester: "ours are so deflated and dark"): brighter and more colourful, like his RTX video
        col = col * 1.08 + 0.02;
        float lum2 = dot(col, float3(0.3, 0.59, 0.11));
        col = lerp(float3(lum2, lum2, lum2), col, 1.2);
        return fixed4(col, c.a);
    }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Bright
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Down
               ENDCG }
        Pass { Blend One One
               CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Up
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert_img
               #pragma fragment Add
               ENDCG }
    }
}
