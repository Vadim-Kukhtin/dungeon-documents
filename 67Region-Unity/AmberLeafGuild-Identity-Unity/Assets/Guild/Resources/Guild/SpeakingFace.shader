Shader "AmberLeaf/Speaking face"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer tint", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [HideInInspector] _Art ("Source dimensions and lip corners", Vector) = (1,1,0,1)
        [HideInInspector] _ImageUV ("Source sprite rect", Vector) = (0,0,1,1)
        [HideInInspector] _Patch ("Animated region", Vector) = (0,0,1,1)
        [HideInInspector] _TopA ("Upper lip 0-3", Vector) = (0,0,0,0)
        [HideInInspector] _TopB ("Upper lip 4-7", Vector) = (0,0,0,0)
        [HideInInspector] _BottomA ("Lower lip 0-3", Vector) = (0,0,0,0)
        [HideInInspector] _BottomB ("Lower lip 4-7", Vector) = (0,0,0,0)
        [HideInInspector] _RightCorner ("Outer lip detail", Vector) = (0,0,0,0)
        [HideInInspector] _Shape ("Lip endpoints, aperture, mode", Vector) = (0,0,0,0)
        [HideInInspector] _RearView ("Rear view", Float) = 0
        [HideInInspector] _FootPhase ("Walking step", Float) = 0
        [HideInInspector] _LeftEye ("Left eye corners", Vector) = (0,0,0,0)
        [HideInInspector] _RightEye ("Right eye corners", Vector) = (0,0,0,0)
        [HideInInspector] _LidSkin ("Cheek swatches", Vector) = (0,0,0,0)
        [HideInInspector] _Lids ("Lid extents", Vector) = (0,0,0,0)
        [HideInInspector] _Blink ("Blink", Float) = 0
        [HideInInspector] _Opening ("Jaw", Float) = 0
        [HideInInspector] _Expression ("Head, smile, brow, active", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" "DisableBatching"="True" }
        Cull Off Lighting Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnitySprites.cginc"
            float4 _Art, _ImageUV, _Patch, _TopA, _TopB, _BottomA, _BottomB, _Shape, _RightCorner;
            float4 _LeftEye, _RightEye, _Lids, _LidSkin;
            float4 _Expression;
            float _Opening, _Blink, _RearView, _FootPhase;

            float landmark(float4 a, float4 b, float end, int n)
            {
                if (n < 4) return a[clamp(n,0,3)];
                if (n < 8) return b[n-4];
                return end;
            }

            float curve(float4 a, float4 b, float end, float u)
            {
                float pos = saturate(u) * 8;
                int n = min(7,(int)pos);
                return lerp(landmark(a,b,end,n),landmark(a,b,end,n+1),pos-n);
            }

            fixed4 eye(float2 uv, float2 p, float4 corners, float2 lids, float2 swatch)
            {
                float t = (p.x-corners.x)/(corners.z-corners.x);
                float arc = pow(saturate(4*t*(1-t)),.68);
                float chord = lerp(corners.y,corners.w,t);
                float upper = chord - arc*lids.x, lower = chord + arc*lids.y;
                float seam = chord + .60*arc*lids.y;
                float lid = lerp(upper,seam,_Blink), rim = lerp(lower,seam,_Blink);
                float2 dy = float2(0,_ImageUV.w/_Art.y);
                fixed4 original = SampleSpriteTexture(uv);
                float margin = max(2.4, (corners.z-corners.x)*.105);
                if (p.y < upper-margin || p.y > lower+margin) return original;
                // A clean patch on each cheek supplies the eyelid's own paint and paper grain.
                float2 skinPoint = swatch + float2((t-.5)*3.0, (p.y-chord)*.08);
                float2 skinUV = _ImageUV.xy + float2(skinPoint.x/_Art.x,1-skinPoint.y/_Art.y)*_ImageUV.zw;
                fixed4 skin = SampleSpriteTexture(skinUV);
                // Borrow soft shading above and below this eye. Reject hair, glasses and white highlights.
                fixed3 brow = SampleSpriteTexture(uv+(p.y-upper+margin)*dy).rgb;
                fixed3 cheek = SampleSpriteTexture(uv+(p.y-lower-margin)*dy).rgb;
                brow = lerp(brow,skin.rgb,smoothstep(.12,.32,distance(brow,skin.rgb)));
                cheek = lerp(cheek,skin.rgb,smoothstep(.12,.32,distance(cheek,skin.rgb)));
                float latitude = saturate((p.y-upper)/max(1, lower-upper));
                skin.rgb = lerp(skin.rgb,lerp(brow,cheek,latitude),.73);
                float fold = 1-smoothstep(.02,.15,abs(latitude-.27));
                skin.rgb *= 1 - .085*fold*arc*_Blink;
                fixed4 paint = skin;
                if (p.y < lid)
                    paint.rgb *= lerp(.93,1.025,latitude);
                else if (p.y > rim)
                    paint.rgb *= 1.025;
                else
                {
                    float sampleY = lerp(upper,lower,saturate((p.y-lid)/max(.01,rim-lid)));
                    paint = SampleSpriteTexture(uv+(p.y-sampleY)*dy);
                }
                fixed4 shut = skin;
                shut.rgb *= lerp(.93,1.025,latitude);
                paint = lerp(paint,shut,smoothstep(.78,.98,_Blink));
                fixed3 lash = skin.rgb * fixed3(.37,.24,.21);
                float weight = max(.52,(corners.z-corners.x)*.043)*sqrt(arc);
                float lashMask = 1-smoothstep(weight*.32,weight+.5,abs(p.y-lid));
                paint.rgb = lerp(paint.rgb,lash,lashMask*smoothstep(0,.5,_Blink));
                float edges = smoothstep(upper-margin,upper-.28*margin,p.y) * (1-smoothstep(lower+.28*margin,lower+margin,p.y));
                return lerp(original,paint,edges*smoothstep(0,.10,_Blink)*smoothstep(0,.11,arc));
            }

            float2 veyraPose(float2 p)
            {
                // Rotate around the neck so that the horns follow the skull.
                float2 neck = float2(252, 290);
                float2 head = p - neck;
                float bend = _Expression.x * .060 * (1 - smoothstep(260, 392, p.y));
                float s = sin(bend), c = cos(bend);
                p = neck + float2(c * head.x - s * head.y, s * head.x + c * head.y);
                float2 strand = (p - float2(251, 266)) / float2(132, 36);
                p.x += 2.4 * sin(_Time.y * 2.35) * saturate(1 - dot(strand, strand));
                float2 chain = (p - float2(_RearView > .5 ? 152 : 381, 142)) / float2(22, 55);
                p.x += 1.5 * sin(_Time.y * 2.35 - .75) * saturate(1 - dot(chain, chain));
                if (_RearView < .5)
                {
                    float2 smile = (p - float2(247, 204)) / float2(24, 17);
                    p.y += _Expression.y * 3.8 * saturate(1 - dot(smile, smile)) * smoothstep(.02, .60, abs(smile.x));
                    float2 brow = (p - float2(270, 127)) / float2(34, 15);
                    p.y += _Expression.z * 4.7 * saturate(1 - dot(brow, brow));
                }
                return p;
            }

            float softRegion(float2 p, float2 center, float2 radius)
            {
                float2 offset = (p-center)/radius;
                return saturate(1-dot(offset,offset));
            }

            float2 nyxaPose(float2 p)
            {
                bool rear = _RearView > .5;
                float2 head = p - float2(452, 302);
                float bend = _Expression.x * .055 * (1 - smoothstep(280, 400, p.y));
                p += float2(-head.y, head.x) * bend;
                float mood = _Expression.z;
                float twitch = pow(max(0, sin(_Time.y * 1.29)), 22);
                float leftEar = softRegion(p, rear ? float2(341, 61) : float2(394, 52), float2(75, 113));
                float rightEar = softRegion(p, rear ? float2(548, 58) : float2(578, 63), float2(71, 105));
                p.y += (leftEar + rightEar) * (mood * 9 - twitch * 3);
                p.x += (leftEar - rightEar) * (mood * 10 + twitch * 4);
                float tailX = rear ? 896 - p.x : p.x;
                float tailStart = lerp(695, 594, smoothstep(720, 850, p.y));
                float tail = smoothstep(tailStart, tailStart + 35, tailX) *
                    smoothstep(387, 446, p.y) * (1 - smoothstep(806, 917, p.y));
                float wave = sin(_Time.y * (2.2 + 1.1 * abs(mood)) - p.y * .005);
                p.x += (rear ? -1 : 1) * tail * (wave * (10 + 4 * abs(mood)) + mood * 6);
                p.y += tail * (wave * 3 + mood * 8);
                float key = softRegion(p, rear ? float2(654, 949) : float2(251, 978), float2(32, 70));
                p.x += sin(_Time.y * 3.1) * 4 * key;
                if (!rear)
                {
                    p.y += _Expression.y * 3.7 * softRegion(p, float2(470, 270), float2(27, 18)) *
                        smoothstep(.11, .74, abs(p.x - 470) / 21);
                    p.y += mood * 3 * softRegion(p, float2(441, 188), float2(37, 16));
                    p.x += sin(_Time.y * 2.25 - .5) * 2.5 * softRegion(p, float2(522, 455), float2(47, 89));
                }
                return p;
            }

            float2 aldricPose(float2 p)
            {
                bool rear = _RearView > .5;
                float2 head = p - float2(420, 220);
                float bend = _Expression.x * .045 * (1 - smoothstep(185, 332, p.y));
                p += float2(-head.y, head.x) * bend;
                float cloak = softRegion(p, rear ? float2(190, 1070) : float2(700, 1020), float2(131, 265));
                p.x += sin(_Time.y * 1.8 - p.y * .005) * 7 * cloak;
                if (!rear)
                {
                    float hand = softRegion(p, float2(127, 570), float2(118, 115));
                    p.y += _Expression.z * 15 * hand;
                    p.x -= _Expression.z * 8 * hand;
                    p.y += _Expression.y * 4 * softRegion(p, float2(410, 155), float2(36, 21)) *
                        smoothstep(.14, .73, abs(p.x - 410) / 29);
                }
                return p;
            }

            fixed4 face(float2 uv)
            {
                float2 local = (uv - _ImageUV.xy) / _ImageUV.zw;
                if (local.y < .31 && abs(_FootPhase) > .001)
                {
                    float ankle = 1-smoothstep(.03,.31,local.y);
                    float side = 2*smoothstep(.40,.60,local.x)-1;
                    float lift = saturate(_FootPhase * side);
                    local.y -= .026*ankle*lift;
                    local.x -= .012*ankle*lift*side;
                    if (local.y < 0 || local.x < 0 || local.x > 1) return 0;
                    uv = _ImageUV.xy + local*_ImageUV.zw;
                }
                float2 p = float2(local.x,1-local.y) * _Art.xy;
                if (_Expression.w > .5)
                {
                    p = _Expression.w > 2.5 ? aldricPose(p) : _Expression.w > 1.5 ? nyxaPose(p) : veyraPose(p);
                    local = float2(p.x / _Art.x, 1 - p.y / _Art.y);
                    if (any(local < 0) || any(local > 1)) return 0;
                    uv = _ImageUV.xy + local * _ImageUV.zw;
                }
                if (_RearView > .5) return SampleSpriteTexture(uv);
                if (_Blink > 0)
                {
                    if (p.x > _LeftEye.x && p.x < _LeftEye.z && p.y >= min(_LeftEye.y,_LeftEye.w)-_Lids.x-5 && p.y <= max(_LeftEye.y,_LeftEye.w)+_Lids.y+5)
                        return eye(uv,p,_LeftEye,_Lids.xy,_LidSkin.xy);
                    if (p.x > _RightEye.x && p.x < _RightEye.z && p.y >= min(_RightEye.y,_RightEye.w)-_Lids.z-5 && p.y <= max(_RightEye.y,_RightEye.w)+_Lids.w+5)
                        return eye(uv,p,_RightEye,_Lids.zw,_LidSkin.zw);
                }
                if (any(uv < _Patch.xy) || any(uv > _Patch.xy + _Patch.zw)) return SampleSpriteTexture(uv);
                float u = (p.x - _Art.z) / (_Art.w - _Art.z);
                if(u <= 0 || u >= 1) return SampleSpriteTexture(uv);
                float taper = pow(saturate(4*u*(1-u)),.78);
                float top = curve(_TopA,_TopB,_Shape.x,u);
                float gap = _Shape.z * taper;
                float pad = max(5, max((_Art.w-_Art.z)*.39,_Shape.z*1.48));
                float y = p.y;

                if (_Shape.w > 1.5)
                {
                    // The knight speaks behind a closed helmet. Only the lower visor moves.
                    y -= _Opening * gap * (1-smoothstep(1,pad,abs(y-top)));
                }
                else
                {
                    bool paintedOpen = _Shape.w > .5;
                    float bottom = paintedOpen ? max(top,curve(_BottomA,_BottomB,_Shape.y,u)) : top;
                    if (_RightCorner.x > 0 && u > .875)
                    {
                        float t = (u-.875)*8;
                        if (t < .25) bottom = lerp(_BottomB.w, _RightCorner.x, t*4);
                        else if (t < .50) bottom = lerp(_RightCorner.x, _RightCorner.y, (t-.25)*4);
                        else if (t < .75) bottom = lerp(_RightCorner.y, _RightCorner.z, (t-.50)*4);
                        else if (t < .875) bottom = lerp(_RightCorner.z, _RightCorner.w, (t-.75)*8);
                        else bottom = lerp(_RightCorner.w, _Shape.y, (t-.875)*8);
                    }
                    float seam = lerp(top,bottom,.28);
                    // Tuck painted teeth and their antialiased border under the closed lip.
                    if (paintedOpen)
                    {
                        float tuck=(1-smoothstep(.03,.42,_Opening))*sqrt(taper);
                        top -= tuck*1.6;
                        bottom += tuck*2.8;
                    }
                    float drawnGap = bottom - top;
                    float openGap = paintedOpen ? max(drawnGap, gap*.67) : gap;
                    float newGap = lerp(paintedOpen ? min(drawnGap, 1.4*taper) : 0, openGap, _Opening);
                    float upper = seam - .28 * newGap;
                    float lower = upper + newGap;
                    if (y < upper)
                        y += (top - upper) * (1-smoothstep(0,pad,upper-y));
                    else if (y > lower)
                        y += (bottom - lower) * (1-smoothstep(0,pad,y-lower));
                    else if (paintedOpen && drawnGap > 1)
                    {
                        y = lerp(top,bottom,saturate((y-upper)/max(.01,newGap)));
                        if (_Opening < .25)
                        {
                            float2 px=float2(0,_ImageUV.w/_Art.y);
                            fixed4 paint=SampleSpriteTexture(uv+(p.y-y)*px);
                            fixed3 skin=SampleSpriteTexture(uv+(p.y-top+2.5)*px).rgb;
                            paint.rgb=lerp(skin*fixed3(.64,.46,.46),paint.rgb,smoothstep(.02,.25,_Opening));
                            return paint;
                        }
                    }
                    else if (newGap > .025)
                    {
                        // Use the character's own lip pigment and skin highlights for the mouth interior.
                        float2 px = float2(0,_ImageUV.w/_Art.y);
                        float2 lipUV = uv + (p.y-top)*px;
                        fixed4 lip = SampleSpriteTexture(lipUV);
                        fixed3 skin = SampleSpriteTexture(lipUV + 3.5*px).rgb;
                        float t = saturate((p.y-upper)/newGap);
                        fixed3 cavity = lip.rgb * fixed3(.49,.28,.28);
                        fixed3 tongue = skin * fixed3(.77,.42,.45);
                        fixed3 inside = lerp(cavity,tongue,smoothstep(.59,.94,t)*taper);
                        float tooth = (1-smoothstep(.08,.23,t)) * smoothstep(.52,.95,_Opening) * taper;
                        inside = lerp(inside,lerp(skin,fixed3(.94,.80,.66),.50),tooth*.72);
                        float edge = smoothstep(0,.85,min(p.y-upper,lower-p.y));
                        return fixed4(lerp(lip.rgb,inside,edge),lip.a);
                    }
                }
                uv.y += (p.y-y) * _ImageUV.w/_Art.y;
                return SampleSpriteTexture(uv);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 color = face(i.texcoord) * i.color;
                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
}
