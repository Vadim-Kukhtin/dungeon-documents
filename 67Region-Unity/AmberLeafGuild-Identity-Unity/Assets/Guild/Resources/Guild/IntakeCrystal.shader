Shader "AmberLeaf/Intake crystal" {
 Properties { _Color ("Affinity",Color)=(.15,.34,.38,1) _Awake ("Light",Float)=0 _Opacity ("Opacity",Range(0,1))=.14 }
 SubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent"} Pass {
 Blend SrcAlpha OneMinusSrcAlpha
 ZWrite Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct v2f {float4 pos:SV_POSITION; float3 n:TEXCOORD0; float3 v:TEXCOORD1; float3 p:TEXCOORD2;};
 fixed4 _Color; float _Awake, _Opacity;
 v2f vert(appdata_base a){v2f o; o.pos=UnityObjectToClipPos(a.vertex);o.n=UnityObjectToWorldNormal(a.normal);o.v=WorldSpaceViewDir(a.vertex);o.p=normalize(a.normal);return o;}
 fixed4 frag(v2f i):SV_Target{
 float3 n=normalize(i.n),v=normalize(i.v),p=normalize(i.p);
 float rim=pow(1-saturate(dot(n,v)),2.1);
 float wave=.5+.5*sin(p.y*13+p.x*4+sin(5*p.z+_Time.y*.7)*2+_Time.y*.8);
 float shine=pow(saturate(dot(reflect(-normalize(float3(-.4,.9,.5)),n),v)),40);
 float vein=pow(wave,9)*(.12+.17*_Awake);
 float lit=saturate(dot(n,normalize(float3(-.6,.8,.45))))*.40;
 float3 c=_Color.rgb*(.22+lit+.19*_Awake+wave*.17)+float3(.56,.73,.70)*rim*.52
    +_Color.rgb*vein+float3(1,.90,.74)*shine;
 float alpha=saturate(_Opacity+rim*.48+shine*.64);
 return fixed4(c,alpha);}
 ENDCG
 } } }
