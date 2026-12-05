Shader "Guild/SpecimenInk" {
    Properties { _MainTex ("Illustration", 2D) = "white" {} }
    SubShader {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert addshadow
        sampler2D _MainTex;
        struct Input { float2 uv_MainTex; };
        void surf(Input input, inout SurfaceOutput o) {
            fixed4 c = tex2D(_MainTex, input.uv_MainTex);
            clip(c.a - 0.40);
            o.Albedo = c.rgb * .72;
            o.Emission = c.rgb * .28;
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Transparent/Cutout/VertexLit"
}
