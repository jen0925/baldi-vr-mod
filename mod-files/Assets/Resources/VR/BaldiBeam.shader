// Light beams (12-18, a tester): a soft hazy cone under each lamp, added on
// top of the picture - brightest by the lamp, gone by the floor, soft at its
// edges, and faded out when you're standing inside it.
Shader "Hidden/BaldiBeam"
{
    Properties { _Color ("Colour", Color) = (1, 0.95, 0.8, 1) _Strength ("Strength", Float) = 0.16 _Fall ("Fade toward the end", Float) = 1.6 }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Strength;
            float _Fall;
            struct v2f { float4 pos : SV_POSITION; float down : TEXCOORD0; float3 n : TEXCOORD1; float3 w : TEXCOORD2; float2 ray : TEXCOORD3; float across : TEXCOORD4; };
            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.down = v.texcoord.y;
                o.across = v.texcoord.x;
                o.ray = v.texcoord1.xy;   // sun rays: how bright, and when it shimmers (0 for lamp cones)
                o.n = UnityObjectToWorldNormal(v.normal);
                o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            float _BaldiLightMode; float _BaldiLite;   // 12-19: Normal = plain old Baldi, none of these
            fixed4 frag(v2f i) : SV_Target
            {
                if (_BaldiLightMode < 0.5 || _BaldiLite > 0.5) discard;
                float3 toEye = _WorldSpaceCameraPos - i.w;
                float dist = length(toEye);
                float edge = abs(dot(normalize(i.n), toEye / dist));
                edge = edge * edge;                                   // soft sides, dense middle
                float fall = pow(saturate(1.0 - i.down), _Fall);      // gone by the floor
                float near = saturate((dist - 1.5) / 5.0);            // not in your face
                float far = 1.0 - saturate((dist - 45.0) / 25.0);     // fades far away
                // a slow shimmer like dust in the air
                float dust = 0.85 + 0.15 * sin(_Time.y * 0.7 + i.w.x * 0.9 + i.w.z * 1.3 + i.w.y * 2.0);
                float lively = 1.0;
                if (i.ray.x > 0.0)
                {
                    // 12-19 later: each sun ray its own brightness, slowly
                    // brightening and dimming like real sunbeams in dusty air
                    lively = i.ray.x * (0.55 + 0.45 * sin(_Time.y * (0.5 + i.ray.y * 0.13) + i.ray.y * 6.28));
                    lively *= 0.9 + 0.1 * sin(_Time.y * 2.3 + i.w.x * 3.1 + i.w.y * 2.7 + i.w.z * 3.7);
                }
                return _Color * (_Strength * edge * fall * near * far * dust * lively);
            }
            ENDCG
        }
    }
}
