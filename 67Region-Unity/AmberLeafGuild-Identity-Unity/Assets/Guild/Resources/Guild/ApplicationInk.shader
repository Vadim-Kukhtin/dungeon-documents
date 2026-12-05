Shader "AmberLeaf/Application handwriting"
{
    Properties { _MainTex ("Ink mask", 2D) = "white" {} _Printed ("Printed colour", Float) = 0 _Ink ("Sepia", Color) = (.20,.105,.066,1) }
    SubShader {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 _Ink;
            float _Printed;
            float4 _TopUV, _BottomUV, _Window;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 cell : TEXCOORD0; };
            v2f vert(appdata v) { v2f f; f.pos=UnityObjectToClipPos(v.vertex); f.cell=v.uv; return f; }
            fixed4 frag(v2f f) : SV_Target {
                clip(min(min(f.cell.y-_Window.x,_Window.y-f.cell.y),_Window.z-f.cell.x));
                float2 uv=lerp(lerp(_TopUV.xy,_TopUV.zw,f.cell.x),lerp(_BottomUV.xy,_BottomUV.zw,f.cell.x),f.cell.y);
                fixed4 pigment = tex2D(_MainTex,uv);
                return fixed4(lerp(_Ink.rgb,pigment.rgb,_Printed),pigment.a);
            }
            ENDCG
        }
    }
}
