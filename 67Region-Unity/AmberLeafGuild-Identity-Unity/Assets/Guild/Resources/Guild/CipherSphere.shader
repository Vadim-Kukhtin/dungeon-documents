Shader "AmberLeaf/Clip cipher sphere"
{
    Properties { _MainTex ("Inscription", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _CipherPose, _GlassShadow, _GlassLight;
            float _Clarity;

            // Accumulate premultiplied layers, then return straight alpha for the GUI.
            void lay(inout float4 c, float3 rgb, float a)
            {
                c = c * (1 - a) + float4(rgb, 1) * a;
            }

            float bandCoverage(float distance, float radius, float aa)
            {
                return 1 - smoothstep(radius - aa, radius + aa, abs(distance));
            }

            float2 rotate(float2 p, float angle)
            {
                float sn, cs;
                sincos(angle, sn, cs);
                return float2(p.x * cs - p.y * sn, p.x * sn + p.y * cs);
            }

            float ellipseDistance(float2 p, float2 axes)
            {
                // Implicit ellipse, normalized by its local gradient for an even band width.
                float2 inv = 1 / (axes * axes);
                return (dot(p * p, inv) - 1) / max(.1, 2 * length(p * inv));
            }

            void brass(inout float4 c, float d, float halfWidth, float aa, float incidence, float opacity)
            {
                float crossSection = saturate(.5 - d / (2 * halfWidth));
                float3 bronze = lerp(float3(.29,.15,.095), float3(.84,.60,.29), .22 + .72 * incidence);
                bronze = lerp(bronze * .69, bronze, crossSection);
                bronze += float3(.33,.27,.16) * smoothstep(.43,.68,crossSection);
                lay(c, float3(.19,.13,.11), bandCoverage(d, halfWidth + .003, aa) * opacity);
                lay(c, bronze, bandCoverage(d, halfWidth, aa) * opacity);
            }

            float hash(float2 q)
            {
                return frac(sin(dot(q,float2(123.1,74.7))) * 43758.5453);
            }

            float4 frag(v2f_img i) : SV_Target
            {
                // The top of the glass is +Y. The matching CPU ink canvas is top-left oriented.
                float2 uv = i.uv;
                float2 p = (uv * 2 - 1) / .81;
                float radius = length(p);
                float aa = max(fwidth(radius), .0018);
                float4 c = 0;
                float3 gold = float3(.96,.77,.44);

                float2 h = rotate(p,.075 + _CipherPose.y * .43);
                float2 v = rotate(p.yx,.095 + _CipherPose.x * .46);
                float hd = ellipseDistance(h, float2(1.15, .15 + .15 * abs(_CipherPose.y)));
                float vd = ellipseDistance(v, float2(1.145, .19 + .17 * abs(_CipherPose.x)));
                float light = saturate(.53 + dot(p,float2(-.39,.52)));
                // The back halves remain visible beyond the edge of the lens.
                brass(c, hd, .014, aa, light, .98);
                brass(c, vd, .012, aa, light, .98);

                float surface = 1 - smoothstep(1-aa,1+aa,radius);
                if (surface > 0)
                {
                    float z = sqrt(saturate(1 - radius * radius));
                    float3 n = float3(p,z);
                    float rim = pow(1-z, 2);
                    float incidence = saturate(dot(n, normalize(float3(-.56,.76,.62))));
                    float3 body = lerp(_GlassShadow.rgb, _GlassLight.rgb, incidence);
                    float bottom = exp(-12 * length((p - float2(.18,-.62)) * float2(.47,.92)));
                    body += bottom * float3(.10,.20,.16);
                    float caustic = sin(4.6*p.y + 1.8*p.x + 2.1*z + .9*sin(p.x*3.4));
                    body += float3(.022,.043,.048) * (.5+.5*caustic);
                    body = lerp(body, _GlassLight.rgb * 1.43 + .025, rim*.90);
                    float highlight = pow(saturate(dot(n,normalize(float3(-.40,.56,.72)))),22);
                    body += highlight*float3(.040,.105,.11);
                    float2 crescent = rotate(p-float2(-.07,.055),-.25);
                    float reflection = bandCoverage(ellipseDistance(crescent,float2(.84,.88)),.007,aa);
                    reflection *= smoothstep(.39,.75,dot(p,normalize(float2(-.63,.79))));
                    body += reflection*float3(.21,.31,.30);
                    float2 grid = (p + float2(.02,.08)) * 9;
                    float seed = hash(floor(grid));
                    float star = (1-smoothstep(.008,.025,length(frac(grid)-float2(.27+.41*seed,.51)))) *
                        step(.75,seed) * smoothstep(.35,.73,radius);
                    body += star * float3(.19,.25,.20);
                    body += _Clarity*float3(.015,.045,.044);
                    lay(c,body,surface*.975);
                }

                float azimuth = atan2(p.y, p.x);
                brass(c, radius - 1.005, .019, aa, light, 1);
                float notch = saturate(1 - abs(sin(azimuth * 64)) / max(.15,aa*72));
                lay(c, gold, notch * bandCoverage(radius-1.005,.009,aa)*.80);
                float horizontalFront = 1 - smoothstep(-.08,.08,h.y);
                float verticalFront = smoothstep(-.08,.08,v.y);
                brass(c, hd, .012, aa, light, .71 * horizontalFront);
                brass(c, vd, .010, aa, light, .69 * verticalFront);

                // A small engraved cap at each end fastens the two gimbals.
                float cap = min(length(abs(h)-float2(1.095,0)),length(abs(v)-float2(1.095,0)));
                lay(c,float3(.31,.18,.10),1-smoothstep(.026,.026+aa,cap));
                lay(c,gold,1-smoothstep(.019,.019+aa,cap));
                lay(c,float3(.26,.48,.43),1-smoothstep(.010,.010+aa,cap));
                float ink = tex2D(_MainTex, uv).a;
                float shadow = tex2D(_MainTex, uv + _MainTex_TexelSize.xy*float2(-1.15,1.45)).a;
                float3 writing = lerp(float3(1,.86,.55), float3(1,.961,.79), _Clarity);
                lay(c, float3(.065,.16,.18), shadow*.91);
                lay(c, writing, ink);
                float3 rgb = c.rgb / max(c.a,.00001);
                #ifndef UNITY_COLORSPACE_GAMMA
                rgb = GammaToLinearSpace(saturate(rgb));
                #endif
                return float4(rgb,c.a);
            }
            ENDCG
        }
    }
}
