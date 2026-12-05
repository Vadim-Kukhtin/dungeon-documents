Shader "AmberLeaf/Member photograph"
{
    Properties { _MainTex ("Portrait atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="AlphaTest+1" "RenderType"="TransparentCutout" }
        Cull Off ZWrite On ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; float2 photo : TEXCOORD1; };
            struct Fragment { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 photo : TEXCOORD1; };

            Fragment vert(Vertex v)
            {
                Fragment f;
                f.pos = UnityObjectToClipPos(v.pos);
                f.uv = v.uv;
                f.photo = v.photo;
                return f;
            }

            fixed4 frag(Fragment f) : SV_Target
            {
                clip(min(f.photo, 1 - f.photo));
                fixed4 image = tex2D(_MainTex, f.uv);
                clip(image.a - .42);
                float luma = dot(image.rgb, float3(.30, .59, .11));
                return fixed4(lerp(image.rgb, luma * float3(1.03, .96, .87), .12), 1);
            }
            ENDCG
        }
    }
}
