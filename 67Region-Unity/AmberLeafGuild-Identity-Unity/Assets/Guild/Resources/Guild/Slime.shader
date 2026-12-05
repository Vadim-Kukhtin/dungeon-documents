Shader "AmberLeaf/Slime"
{
    Properties
    {
        [PerRendererData] _MainTex("Sprite", 2D) = "white" {}
        _HenTex("Hen in the slime", 2D) = "black" {}
        [HideInInspector] _CarryHen("Carrying hen", Float) = 0
        _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("Renderer tint", Color) = (1,1,1,1)
        [HideInInspector] _Flip("Flip", Vector) = (1,1,1,1)
        [HideInInspector] _CrumbShift("Crumb motion", Vector) = (0,0,0,0)
        [HideInInspector] _Displeasure("Squint", Float) = 0
        [HideInInspector] _Bubble("Bubble age", Float) = 2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off Lighting Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #include "UnitySprites.cginc"
            sampler2D _HenTex;
            float _CarryHen;
            float4 _CrumbShift;
            float _Displeasure, _Bubble;

            float spot(float2 uv, float2 centre, float2 size)
            {
                return 1 - smoothstep(.50, 1, length((uv-centre)/size));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.texcoord;
                uv -= _CrumbShift.xy * spot(uv, float2(.314,.238), float2(.115,.125));
                float2 leftEye = float2(.366,.551), rightEye = float2(.587,.551);
                uv.y += _Displeasure * .67 * ((uv.y-leftEye.y)*spot(uv,leftEye,float2(.029,.083)) +
                    (uv.y-rightEye.y)*spot(uv,rightEye,float2(.029,.083)));
                fixed4 colour = SampleSpriteTexture(uv);
                if (_CarryHen > .5)
                {
                    float2 hen = (uv - float2(.53, .296)) / float2(.255, .43) + .5;
                    float peck = pow(max(0, sin(_Time.y * 2.1)), 7);
                    hen.y -= .013 * sin(_Time.y * 3.2) - .044 * peck * saturate(.8 - hen.x);
                    hen.x += .012 * sin(_Time.y * 2.1) * hen.y;
                    fixed4 bird = tex2D(_HenTex, saturate(hen));
                    float inside = step(0,min(hen.x,hen.y)) * step(max(hen.x,hen.y),1);
                    fixed3 beneathGel = lerp(bird.rgb, colour.rgb, .22) + fixed3(0,.025,.045);
                    colour.rgb = lerp(colour.rgb, beneathGel, inside * bird.a * .91);
                    float2 b = (uv-float2(.587,.302+.006*sin(_Time.y*2))) * float2(1.68,1);
                    float lens = 1-smoothstep(.001,.004,abs(length(b)-.014));
                    colour.rgb = lerp(colour.rgb,fixed3(.74,.90,.96),lens*.62);
                }
                float age = saturate(_Bubble/.9);
                float2 centre = float2(.57 + sin(age*5)*.012,.22 + age*.25);
                float dist = length((i.texcoord-centre)*float2(1.68,1));
                float radius = lerp(.009,.022,age);
                float rim = (1-smoothstep(.001,.005,abs(dist-radius))) * (1-smoothstep(.82,1.02,_Bubble));
                colour.rgb = lerp(colour.rgb,fixed3(.68,.89,.97),rim*.53);
                colour *= i.color;
                colour.rgb *= colour.a;
                return colour;
            }
            ENDCG
        }
    }
}
