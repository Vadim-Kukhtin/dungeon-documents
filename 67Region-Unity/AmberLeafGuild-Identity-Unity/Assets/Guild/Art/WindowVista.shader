Shader "Guild/WindowVista" {
    Properties {
        _MainTex ("Town", 2D) = "white" {}
        _Color ("Daylight", Color) = (1,1,1,1)
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            half4 _Color;
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            v2f vert(appdata_base v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            fixed4 frag(v2f i):SV_Target {
                half3 town = tex2D(_MainTex,saturate(i.uv)).rgb;
                return half4(town * _Color.rgb * 1.58,1);
            }
            ENDCG
        }
    }
}
