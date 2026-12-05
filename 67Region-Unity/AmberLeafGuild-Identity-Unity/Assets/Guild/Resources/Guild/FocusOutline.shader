Shader "Guild/Focus Outline"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite texture or silhouette", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer tint", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Sprite flip", Vector) = (1,1,1,1)
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

        void ClipHidden(float4 position)
        {
            float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(position)));
            clip(scene - position.z + .003);
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment MaskFragment

            struct MaskVarying
            {
                float4 vertex : SV_POSITION;
                float4 screen : TEXCOORD0;
            };

            MaskVarying MaskVertex(float4 vertex : POSITION)
            {
                MaskVarying result;
                result.vertex = UnityObjectToClipPos(vertex);
                result.screen = ComputeScreenPos(result.vertex);
                result.screen.z = -UnityObjectToViewPos(vertex).z;
                return result;
            }

            fixed4 MaskFragment(MaskVarying input) : SV_Target
            {
                ClipHidden(input.screen);
                return 1;
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteMaskVertex
            #pragma fragment SpriteMaskFragment
            #include "UnitySprites.cginc"

            struct SpriteMaskVarying
            {
                float4 vertex : SV_POSITION;
                float4 screen : TEXCOORD0;
                float2 uv : TEXCOORD1;
                fixed alpha : COLOR;
            };

            SpriteMaskVarying SpriteMaskVertex(appdata_t input)
            {
                SpriteMaskVarying result;
                float4 vertex = UnityFlipSprite(input.vertex.xyz, _Flip.xy);
                result.vertex = UnityObjectToClipPos(vertex);
                result.screen = ComputeScreenPos(result.vertex);
                result.screen.z = -UnityObjectToViewPos(vertex).z;
                result.uv = input.texcoord;
                result.alpha = input.color.a * _RendererColor.a;
                return result;
            }

            fixed4 SpriteMaskFragment(SpriteMaskVarying input) : SV_Target
            {
                clip(SampleSpriteTexture(input.uv).a * input.alpha - .24);
                ClipHidden(input.screen);
                return 1;
            }
            ENDCG
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment OutlineFragment

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            fixed4 OutlineFragment(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float radius = max(2, _MainTex_TexelSize.w * .0038);
                float2 stepUV = abs(_MainTex_TexelSize.xy) * radius;
                float2 diagonal = stepUV * .7071;
                fixed center = tex2D(_MainTex, uv).r;
                fixed edge = max(tex2D(_MainTex, uv + float2(stepUV.x, 0)).r, tex2D(_MainTex, uv - float2(stepUV.x, 0)).r);
                edge = max(edge, max(tex2D(_MainTex, uv + float2(0, stepUV.y)).r, tex2D(_MainTex, uv - float2(0, stepUV.y)).r));
                edge = max(edge, max(tex2D(_MainTex, uv + diagonal).r, tex2D(_MainTex, uv - diagonal).r));
                diagonal.y = -diagonal.y;
                edge = max(edge, max(tex2D(_MainTex, uv + diagonal).r, tex2D(_MainTex, uv - diagonal).r));
                return fixed4(1, .70, .075, saturate(edge - center) * .98 + center * .075);
            }
            ENDCG
        }
    }
}
