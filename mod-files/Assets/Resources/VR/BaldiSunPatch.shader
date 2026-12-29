// The patch of sunlight a window throws on the floor or wall (12-19, a
// tester: "a tiny white light for it in the shape of it"). Added on top, soft
// at its edges, gently shimmering.
Shader "Hidden/BaldiSunPatch"
{
    Properties { _Color ("Colour", Color) = (1, 0.95, 0.85, 1) _Strength ("Strength", Float) = 0.07 }
    SubShader
    {
        Tags { "Queue" = "Transparent+9" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; float _Strength;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; };
            v2f vert(appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.w = mul(unity_ObjectToWorld, v.vertex).xyz; return o; }
            float _BaldiLightMode; float _BaldiLite;   // 12-19: Normal = plain old Baldi, none of these
            fixed4 frag(v2f i) : SV_Target
            {
                if (_BaldiLightMode < 0.5 || _BaldiLite > 0.5) discard;
                float2 e = min(i.uv, 1.0 - i.uv);
                float soft = smoothstep(0.0, 0.12, e.x) * smoothstep(0.0, 0.12, e.y);
                float shimmer = 0.88 + 0.12 * sin(_Time.y * 0.8 + i.w.x * 0.7 + i.w.z * 0.9);
                return _Color * (_Strength * soft * shimmer);
            }
            ENDCG
        }
    }
}
