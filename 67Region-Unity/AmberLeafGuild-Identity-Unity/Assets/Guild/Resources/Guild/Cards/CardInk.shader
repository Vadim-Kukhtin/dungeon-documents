Shader "AmberLeaf/Card name ink" {
 Properties { _MainTex ("Font atlas", 2D) = "white" {} }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Lighting Off Cull Back ZWrite Off ZTest LEqual
  Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   struct vertex {float4 p:POSITION;float2 uv:TEXCOORD0;fixed4 ink:COLOR;};
   struct vary {float4 p:SV_POSITION;float2 uv:TEXCOORD0;fixed4 ink:COLOR;};
   vary vert(vertex v){vary o;o.p=UnityObjectToClipPos(v.p);o.uv=v.uv;o.ink=v.ink;return o;}
   fixed4 frag(vary i):SV_Target{return fixed4(GammaToLinearSpace(i.ink.rgb),smoothstep(.04,.82,tex2D(_MainTex,i.uv).a)*i.ink.a);}
   ENDCG
  }
 }
}
