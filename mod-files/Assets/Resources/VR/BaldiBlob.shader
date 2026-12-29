// Character shadows (12-18, a tester): a soft dark patch on the floor under
// each character, darkening what's under it.
Shader "Hidden/BaldiBlob"
{
    Properties { _Dark ("Darkness", Float) = 0.55 }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend DstColor Zero
        ZWrite Off
        Cull Off
        Offset -2, -2
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Dark;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * 2.0 - 1.0; return o; }
            float _BaldiLightMode; float _BaldiLite;   // 12-19: Normal = plain old Baldi, none of these
            fixed4 frag(v2f i) : SV_Target
            {
                if (_BaldiLightMode < 0.5 || _BaldiLite > 0.5) discard;
                float d = dot(i.uv, i.uv);
                float a = saturate(1.0 - d);
                a = a * a * (3.0 - 2.0 * a);                          // soft all the way out
                return fixed4((1.0 - _Dark * a).xxx, 1);
            }
            ENDCG
        }
    }
}
