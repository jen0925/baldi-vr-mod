// The shadow on the floor under solid things and the player in VR
// (VR/Shadows.cs): darkest in the middle where it meets the floor, with a
// short soft edge, as a real contact shadow is. Kept in Resources so the build always includes it.
Shader "BaldiVR/HardShadow" {
	Properties {
		_Darkness ("Darkness", Range(0, 1)) = 0.6
	}
	SubShader {
		Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
		Pass {
			ZWrite Off
			Blend SrcAlpha OneMinusSrcAlpha
			Offset -1, -1
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "../../Shader/BaldiCommon.cginc"
			float _Darkness;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 ground : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
			v2f vert (appdata v) {
				v2f o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = v.uv;
				o.ground = mul(unity_ObjectToWorld, v.vertex).xz;
				return o;
			}
			fixed4 frag (v2f i) : SV_Target {
				float2 d = (i.uv - 0.5) * 2;
				float r = dot(d, d);
				clip(1 - r);
				// A soft edge (a tester: softer, still plain to see), darker
				// towards the middle, and a touch darker in a bright room.
				float edge = smoothstep(1, 0.25, r);   // softer (11-14)
				fixed3 room = BaldiTile(floor(i.ground / 10.0));
				float bright = lerp(0.8, 1.15, saturate(dot(room, fixed3(0.299, 0.587, 0.114))));
				return fixed4(0, 0, 0, saturate(_Darkness * edge * lerp(1.25, 0.9, r) * bright));
			}
			ENDCG
		}
	}
	Fallback Off
}
