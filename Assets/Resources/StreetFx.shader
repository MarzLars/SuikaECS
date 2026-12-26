// Real-time street print effects for Money Wazoo. The ideas (halftone waves, sunbursts, twirls,
// repeated silhouettes, misregistered plates) are inspired by github.com/keijiro/exmod, where they
// react to a person in a video. Here the coins and the merges are the subject.
Shader "Hidden/Suika/StreetFx"
{
    SubShader
    {
        Cull Off
        ZWrite Off

        CGINCLUDE
        #include "UnityCG.cginc"
        #pragma target 3.0
        #pragma editor_sync_compilation
        static const float TAU = 6.2831853;
        static const float3 Ink = float3(.0037, .0033, .007);

        float4x4 _FxProjection;
        float4 _Canvas;     // x: aspect, y: pixel size. The canvas height is one, the origin is the center.
        float4 _Focus;
        float4 _Key0, _Key1, _Key2;
        float _Mode, _Beat;

        struct Varyings {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
        };

        Varyings Quad(float4 vertex : POSITION) {
            Varyings o;
            o.position = mul(_FxProjection, float4(vertex.xy, 0, 1));
            o.uv = vertex.xy;
            return o;
        }

        float2 Turn(float2 p, float angle) {
            float s, c;
            sincos(angle, s, c);
            return float2(c*p.x - s*p.y, s*p.x + c*p.y);
        }

        float Fill(float d) { return saturate(.5 - d/_Canvas.y); }

        // A halftone screen. The amount is read at the center of each dot, which keeps the dots round.
        float2 DotCenter(float2 p, float pitch, float angle) {
            return Turn((floor(Turn(p, angle)/pitch) + .5)*pitch, -angle);
        }
        float Dot(float2 p, float2 center, float pitch, float amount) {
            return Fill(distance(p, center) - .74*pitch*sqrt(saturate(amount))) * step(.006, amount);
        }

        float Rays(float2 q, float count, float turn, float duty) {
            float x = abs(frac(atan2(q.y, q.x)/TAU*count + turn) - .5);
            return saturate((duty*.5 - x)*TAU*length(q)/count/_Canvas.y + .5);
        }

        float Twirl(float2 q, float arms, float turn) {
            float x = atan2(q.y, q.x)/TAU*arms + log(length(q) + .04)*arms*.42 - turn;
            return abs(frac(x) - .5)*2;
        }
        ENDCG

        Pass
        {
            Name "Backdrop"
            ZTest Always
            CGPROGRAM
            #pragma vertex Quad
            #pragma fragment frag
            sampler2D _Lobby;

            float4 frag(Varyings i) : SV_Target {
                float2 p = i.uv*float2(_Canvas.x, 1);
                float wide = _Canvas.x/.5625;
                float3 lobby = tex2D(_Lobby, i.uv*(wide > 1 ? float2(1, 1/wide) : float2(wide, 1)) + .5).rgb;
                float3 color = lobby*.75;

                float2 fine = DotCenter(p, .021, .42), big = DotCenter(p, .036, .78);
                float2 q = fine - _Focus.xy;
                float r = length(q);
                if (_Mode < .5) {
                    // Home: printed sun rays behind the logo and a tide of dots.
                    // The dots shrink toward the edge of a ray, so the rays stay straight.
                    float ray = 1 - 3.4*abs(frac(atan2(q.y, q.x)/TAU*13 + _Beat*.035) - .5);
                    color = lerp(color, _Key0.rgb, Dot(p, fine, .021, ray*.85*saturate(1.2 - r*1.7)));
                    float tide = (-.16 - big.y)*1.35 + .07*sin(big.x*8 + _Beat*.8);
                    color = lerp(color, _Key1.rgb, Dot(p, big, .036, tide));
                }
                else if (_Mode < 1.5) {
                    // Pages: the vault wall engraved like a banknote.
                    float tone = saturate(sqrt(dot(lobby, float3(.3, .6, .1)))*2.1);
                    float y = Turn(p, .35).y + .010*sin(p.x*21 + _Beat*.35)*sin(p.y*13);
                    float d = abs(frac(y/.0125) - .5)*.0125 - .0125*lerp(.05, .4, tone);
                    color = lerp(Ink, _Key1.rgb, Fill(d));
                }
                else if (_Mode < 2.5) {
                    // Winning: hard gold rays with bubbles running outward.
                    color = lerp(color*.5, _Key0.rgb, Rays(p - _Focus.xy, 14, _Beat*.05, .5));
                    float wave = .5 + .5*sin(length(big - _Focus.xy)*17 - _Beat*2.2);
                    color = lerp(color, _Key1.rgb, Dot(p, big, .036, wave*.5));
                }
                else if (_Mode < 3.5) {
                    // Busted: the money goes down the drain.
                    float arm = Twirl(q, 4, -_Beat*.12);
                    color = lerp(color*.6, _Key0.rgb, Dot(p, fine, .021, arm - .32));
                }
                else {
                    // Rivals: two corners facing off across a torn diagonal.
                    float edge = p.x*.8 + p.y + .02*sin(p.x*31) + .012*sin(p.x*73 + 2);
                    float near = fine.x*.8 + fine.y;
                    float amount = .62 - abs(near)*.85 + .1*sin(abs(near)*22 - _Beat*1.6);
                    color = lerp(color*.6, edge > 0 ? _Key0.rgb : _Key1.rgb, Dot(p, fine, .021, amount));
                    color = lerp(color, _Key2.rgb, Fill(abs(edge) - .005));
                }
                return float4(color, 1);
            }
            ENDCG
        }

        Pass
        {
            Name "Well"
            // Paints the inside of the case. The coins are drawn on top.
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            CGPROGRAM
            #pragma vertex Quad
            #pragma fragment frag
            #define WAVES 6
            float4 _Waves[WAVES];       // xy: center, z: age in seconds, w: strength
            float4 _WaveColors[WAVES];
            float4 _Burst;              // xy: center, z: age in seconds, w: chain length
            float4 _Clip;               // xMin, yMin, xMax, yMax
            float _Spray, _Danger, _LossY;

            void Over(inout float4 under, float3 color, float cover) {
                under.rgb = lerp(under.rgb, color, cover/max(cover + under.a*(1 - cover), 1e-4));
                under.a += cover*(1 - under.a);
            }

            float4 frag(Varyings i) : SV_Target {
                float2 p = i.uv*float2(_Canvas.x, 1);
                clip(float4(p - _Clip.xy, _Clip.zw - p));
                float4 color = 0;
                const float pitch = .0165;
                float2 center = DotCenter(p, pitch, .5);

                if (_Spray > .001) {
                    float arm = Twirl(center - _Focus.xy, 5, _Beat*.45);
                    Over(color, _Key0.rgb, Dot(p, center, pitch, (arm - .3)*_Spray));
                }
                if (_Burst.w > 0) {
                    float decay = exp(-3.2*_Burst.z);
                    float2 q = p - _Burst.xy;
                    float reach = (.2 + .09*_Burst.w)*(1 - exp(-11*_Burst.z));
                    float ray = Rays(q, 12, _Burst.z*.35, .62*decay)*Fill(length(q) - reach);
                    Over(color, _Key1.rgb, ray*step(.06, decay));
                }
                for (int n = 0; n < WAVES; n++) {
                    float4 wave = _Waves[n];
                    if (wave.w <= 0) continue;
                    float far = distance(center, wave.xy);
                    float front = .05 + wave.w*(1 - exp(-4.5*wave.z));
                    float ring = 1 - abs(far - front)/(.035 + .07*wave.w);
                    Over(color, _WaveColors[n].rgb, Dot(p, center, pitch, ring*1.2*exp(-2.6*wave.z)));
                }
                if (_Danger > .001) {
                    // Hazard stripes creep down from the overflow line.
                    float stripe = abs(frac((p.x + p.y)/.062 + _Beat*.22) - .5)*.062/1.414 - .0105;
                    float fall = _LossY - center.y;
                    float amount = (fall < 0 ? .85 : .85 - fall*4.2)*_Danger;
                    Over(color, _Key2.rgb, Fill(stripe)*Dot(p, center, pitch, amount*1.6));
                }
                return color;
            }
            ENDCG
        }

        Pass
        {
            Name "Echo"
            // Flat silhouettes repeated behind a fresh merge. They dissolve into dots.
            ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4x4 _DockProjection;
            float4 _DockTint, _Clip;
            float _Dissolve;

            struct Flat {
                float4 position : SV_POSITION;
                float2 p : TEXCOORD0;
            };
            Flat vert(float4 vertex : POSITION) {
                Flat o;
                float4 world = mul(unity_ObjectToWorld, vertex);
                o.position = mul(_DockProjection, world);
                o.p = world.xy/960;
                return o;
            }
            float4 frag(Flat i) : SV_Target {
                clip(float4(i.p - _Clip.xy, _Clip.zw - i.p));
                float2 center = DotCenter(i.p, .0125, .5);
                clip(.0095*(1 - _Dissolve) - distance(i.p, center));
                return float4(_DockTint.rgb, 1);
            }
            ENDCG
        }

        Pass
        {
            Name "Print"
            // Big hits knock the color plates out of register for a moment.
            ZTest Always
            CGPROGRAM
            #pragma vertex Quad
            #pragma fragment frag
            sampler2D _Stage;
            float4 _Shock;      // xy: center, z: age in seconds, w: strength
            float _Impact;

            float4 frag(Varyings i) : SV_Target {
                float2 p = i.uv*float2(_Canvas.x, 1);
                float2 q = p - _Shock.xy;
                float r = max(length(q), .001), w = r - _Shock.z*1.5;
                float2 bend = q/r*exp(-w*w*170 - _Shock.z*3.5)*_Shock.w*.035;
                float2 shift = float2(cos(_Beat*1.7), sin(_Beat*1.7))*_Impact*.011;
                float2 toUV = float2(1/_Canvas.x, 1);
                float2 uv = (p - bend)*toUV + .5;
                shift *= toUV;
                float3 color = float3(tex2D(_Stage, uv + shift).r, tex2D(_Stage, uv).g, tex2D(_Stage, uv - shift).b);

                float3 print = pow(max(color, 0), 1/2.2);
                float3 plates = floor(print*4.5 + .5)/4.5;
                print = lerp(print, plates, saturate(_Impact*1.4));
                float2 center = DotCenter(p, .0125, .26);
                float shadow = .62 - dot(print, float3(.3, .6, .1))*1.7;
                float3 ink = pow(_Key0.rgb, 1/2.2);
                print = lerp(print, ink, Dot(p, center, .0125, shadow*.4*saturate(_Impact - .25)));
                return float4(pow(print, 2.2), 1);
            }
            ENDCG
        }
    }
}
