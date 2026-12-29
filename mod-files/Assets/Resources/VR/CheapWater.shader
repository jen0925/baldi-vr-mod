// The flood's water in VR (FloodEvent): the same picture, scrolling and colour
// as the game's, lit only by the room's own light, without the school's fuller
// lighting - the water covers so much of the view that this keeps the frame
// rate up while the school is flooded. Kept in Resources so the build always
// includes it.
Shader "BaldiVR/CheapWater" {
	Properties {
		[NoScaleOffset] _MainTex ("Texture", 2D) = "white" {}
		_TextureOffset ("TextureOffset", Vector) = (0,0,0,0)
		_Tiling ("Tiling", Vector) = (1,1,0,0)
		_TextureColor ("Color", Vector) = (1,1,1,0)
		_ColorMultiplier ("ColorMultiplier", Float) = 1
		_VRSat ("VR Saturation", Float) = 1
	}
	SubShader {
		Tags { "Queue"="AlphaTest" "RenderType"="Opaque" }
		Pass {
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "../../Shader/BaldiCommon.cginc"
			sampler2D _MainTex;
			float4 _TextureOffset; float4 _Tiling; float4 _TextureColor; float _ColorMultiplier; float _VRSat;
			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 tile : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
			v2f vert (appdata v) {
				v2f o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = v.uv * _Tiling.xy + _TextureOffset.xy;
				o.tile = mul(unity_ObjectToWorld, v.vertex).xz / 10.0;
				return o;
			}
			fixed4 frag (v2f i) : SV_Target {
				fixed3 c = tex2D(_MainTex, i.uv).rgb * _TextureColor.rgb * _ColorMultiplier;
				c *= BaldiTile(floor(i.tile)) * 0.9 + 0.08;
				return fixed4(BaldiSaturate(c, _VRSat), 1);
			}
			ENDCG
		}
	}
	Fallback Off
}
