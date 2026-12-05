Shader "AmberLeaf/ChasedCopper"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct vertex { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; };
            vertex vert(appdata_base v)
            {
                vertex o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.normal=UnityObjectToWorldNormal(v.normal);
                return o;
            }
            float engravedLine(float2 p,float2 a,float2 b,float w)
            {
                float2 d=b-a;
                return 1-smoothstep(w,w+.75,length(p-a-d*saturate(dot(p-a,d)/dot(d,d))));
            }
            fixed4 frag(vertex i):SV_Target
            {
                float2 p=i.uv*float2(200,112)-float2(100,0);
                float grain=sin(p.x*.85+p.y*.75)*sin(p.x*.34-p.y*.89);
                float sheen=.48+.28*sin(p.y*.085+p.x*.035)+.18*sin(p.y*.22+p.x*.09)+.055*grain;
                float3 metal=lerp(float3(.27,.115,.065),float3(.94,.61,.32),sheen);
                float shaft=1-smoothstep(1.1,2.0,abs(p.y-19.2));
                float wing=engravedLine(p,float2(-22,61),float2(-3,54),.9);
                wing=max(wing,engravedLine(p,float2(-3,54),float2(17,38),.9));
                wing=max(wing,engravedLine(p,float2(-20,55),float2(3,39),.65));
                wing=max(wing,engravedLine(p,float2(-23,51),float2(-7,38),.65));
                wing=max(wing,engravedLine(p,float2(20,73),float2(30,65),.7));
                wing=max(wing,engravedLine(p,float2(17,71),float2(27,60),.7));
                wing=max(wing,engravedLine(p,float2(-63,76),float2(-49,75),.8));
                wing=max(wing,engravedLine(p,float2(-49,75),float2(-38,68),.8));
                metal=lerp(metal,float3(.97,.73,.35),max(wing,shaft)*.94);
                float eye=length(p-float2(33,85));
                metal=lerp(metal,float3(.97,.78,.44),1-smoothstep(2.1,2.8,eye));
                metal=lerp(metal,float3(.12,.085,.055),1-smoothstep(.9,1.6,eye));
                float side=saturate(abs(normalize(i.normal).y)*1.6);
                return fixed4(lerp(metal,metal*.58+float3(.08,.05,.01),side),1);
            }
            ENDCG
        }
    }
}
