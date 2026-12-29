// The shadow of a character or item in VR (VR/Shadows.cs): the thing's own
// picture laid flat on the floor, stretched away from the light. Like a real
// shadow (a tester wanted them much better): sharp and darkest where the thing
// meets the floor, softening and fading towards its far end, with a dark
// touch-down patch right at the feet. Softer all round (a tester) but still
// plainly there: the whole edge is soft, a little more so further from the
// feet, the inside stays as dark, and it is a little darker in a bright room
// and lighter in a dim one, so it always reads. Kept in Resources so the
// build always includes it.
Shader "BaldiVR/SpriteShadow" {
	Properties {
		_MainTex ("Picture", 2D) = "white" {}
		_Darkness ("Darkness", Range(0, 1)) = 0.6
	}
	SubShader {
		Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
		Pass {
			ZWrite Off
			Cull Off
			Blend SrcAlpha OneMinusSrcAlpha
			Offset -1, -1
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "../../Shader/BaldiCommon.cginc"
			sampler2D _MainTex;
			float4 _MainTex_ST;
			float _Darkness;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float fade : TEXCOORD1; float2 ground : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
			v2f vert (appdata v) {
				v2f o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = TRANSFORM_TEX(v.uv, _MainTex);
				o.fade = v.uv.y;
				o.ground = mul(unity_ObjectToWorld, v.vertex).xz;
				return o;
			}
			// The outline's edge, looked at over a ring of spots around each
			// point: soft everywhere, wider the further from the feet.
			float inside (float2 uv) { return step(0.5, tex2D(_MainTex, uv).a); }
			fixed4 frag (v2f i) : SV_Target {
				float spread = 0.02 + 0.06 * i.fade * i.fade;   // softer (a tester, 11-14)
				float2 sx = float2(spread * _MainTex_ST.x, 0), sy = float2(0, spread * _MainTex_ST.y);
				float cover = inside(i.uv) * 0.16;
				[unroll] for (int k = 0; k < 12; k++)
				{
					float angle = k * 0.5235988;
					float2 at = sx * cos(angle) + sy * sin(angle);
					cover += (inside(i.uv + at) * 0.045 + inside(i.uv + at * 0.5) * 0.025);
				}
				clip(cover - 0.01);
				// The inside stays fully dark; only the edge fades.
				float edge = smoothstep(0.0, 1.0, cover);
				// Darkest where it touches the floor, fading along its length,
				// and a touch darker where the room is bright.
				float touch = 1 + 0.35 * saturate(1 - i.fade * 6);
				fixed3 room = BaldiTile(floor(i.ground / 10.0));
				float bright = lerp(0.8, 1.15, saturate(dot(room, fixed3(0.299, 0.587, 0.114))));
				return fixed4(0, 0, 0, saturate(_Darkness * lerp(1, 0.45, i.fade) * touch * bright * edge));
			}
			ENDCG
		}
	}
	Fallback Off
}
