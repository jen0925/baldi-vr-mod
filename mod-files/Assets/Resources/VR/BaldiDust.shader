// Dust floating in the light (12-19, a tester): tiny soft specks, added on top.
Shader "Hidden/BaldiDust"
{
    SubShader
    {
        Tags { "Queue" = "Transparent+11" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * 2.0 - 1.0; o.color = v.color; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float a = saturate(1.0 - dot(i.uv, i.uv));
                return i.color * (a * a * i.color.a);
            }
            ENDCG
        }
    }
}
