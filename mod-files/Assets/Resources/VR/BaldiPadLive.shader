// The live You Can Think Pad (12-20, a tester): the game's own picture of
// the notebook pad, shown on the pad held in the left hand and cut to the
// pad's shape (YCTP_Shape), so it is the same green pad as when walking
// instead of a black box. Drawn over the school like the rest of the pad.
Shader "Hidden/BaldiPadLive"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "black" {}
        _ShapeTex ("Pad shape", 2D) = "white" {}
        _UVRect ("Pad's place in the picture", Vector) = (0, 0, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "CanUseSpriteAtlas" = "False" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D _ShapeTex;
            float4 _UVRect;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                // The picture is solid inside the pad (the game's black behind
                // it); its own alpha is ignored, so text edges don't show the
                // school through. Outside the pad's outline: nothing.
                fixed3 c = tex2D(_MainTex, i.uv).rgb * i.color.rgb;
                float2 onPad = (i.uv - _UVRect.xy) / max(_UVRect.zw, 0.0001);
                fixed shape = tex2D(_ShapeTex, onPad).a;
                return fixed4(c, shape * i.color.a);
            }
            ENDCG
        }
    }
}
