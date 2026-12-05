Shader "AmberLeaf/Application vellum"
{
    Properties {
        [HideInInspector] _MainTex ("Vellum UV", 2D) = "white" {}
        _Paper ("Vellum", Color) = (.98,.86,.65,1)
        _Edge ("Cut edge", Color) = (.68,.46,.26,1)
    }
    SubShader {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Paper, _Edge;
        struct Input { float2 uv_MainTex; };

        float hash(float2 p) {
            float3 h = frac(float3(p.xyx) * .1031);
            h += dot(h, h.yzx + 33.33);
            return frac((h.x+h.y)*h.z);
        }
        float noise(float2 p) {
            float2 cell = floor(p), f = frac(p);
            f = f*f*(3-2*f);
            return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                        lerp(hash(cell+float2(0,1)),hash(cell+1),f.x), f.y);
        }
        void surf(Input i, inout SurfaceOutput o) {
            float2 uv = i.uv_MainTex;
            float2 rim = min(uv,1-uv)*float2(1.57,1);
            float cloud = noise(uv*float2(9,7))*.65 + noise(uv*float2(38,29))*.35;
            float edge = min(rim.x,rim.y);
            float patina = .53*exp(-edge*51) + .23*exp(-edge*265);
            float fibre = noise(uv*float2(430,620));
            float fleck = smoothstep(.79,.95,noise(uv*float2(315,195)));
            float3 pigment = lerp(_Paper.rgb,_Edge.rgb,saturate(patina + .15*(1-cloud) + fleck*.12));
            pigment *= .95+.07*cloud+.045*fibre;
            o.Albedo = pigment*.70;
            o.Emission = pigment*.44;
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
