Shader "Hidden/Suika/Dock"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float4x4 _DockProjection;
            float4 _DockTint;
            float _Finish, _Sweep;

            struct Input {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float3 local : TEXCOORD2;
            };
            Output vert(Input v) {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                float4 p = mul(unity_ObjectToWorld, v.position);
                o.position = mul(_DockProjection, p);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.local = v.position.xyz;
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 frag(Output i) : SV_Target {
                // Packed material IDs from Blender: metal, gemstone, inset, scenery.
                if (i.color.a < .95) {
                    float3 baseColor = pow(i.color.rgb,2.2);
                    float3 n = normalize(i.normal + float3(i.local.xy*.42,0));
                    float3 r = reflect(float3(0,0,-1),n);
                    float band = r.y - r.x*.5 + i.local.y*.7;
                    float edge = pow(1-saturate(n.z),3);
                    float gleam = 1-smoothstep(.03,.18,abs(band-.43));
                    float light = .23 + .88*smoothstep(-.3,.24,band) + .66*gleam
                        + .74*(1-smoothstep(.04,.15,abs(band+.78)));
                    float3 lit = baseColor*light + gleam*gleam*.42 + edge*.16;
                    if (i.color.a > .63) lit = baseColor;
                    else {
                        if (i.color.a > .38) {
                            float facet = .5+.5*cos(dot(normalize(i.normal),float3(24,11,17)));
                            lit = baseColor*(.25+1.32*facet)*(.6+.55*light)
                                + .48*pow(facet,6) + .36*gleam + edge*.22;
                            // Broken studio reflections across the table of a cut stone.
                            float strip = abs(dot(i.local.xy,float2(1,-.64)) + .32*r.x + .21*r.y);
                            float flash = 1-smoothstep(.025,.048,strip);
                            flash += .55*(1-smoothstep(.006,.013,abs(strip-.071)));
                            lit += (.32*baseColor + .56*flash)*saturate(n.z*2);
                        }
                        if (_Finish >= 2) {
                            float phase = band*5+i.local.x*7+_Sweep;
                            float3 foil = _Finish >= 3 ? .52+.48*cos(phase+float3(0,2,4))
                                : float3(.55,.8,1)*(.7+.4*cos(phase));
                            lit = lerp(lit,foil*light,.62)+pow(saturate(cos(phase)),24)*.6;
                        }
                    }
                    return half4(lit*_DockTint.rgb,1);
                }
                // Continuous brushed steel. Fade fine lines when the pixel footprint grows.
                float brush = dot(i.local.xy, float2(.36, 2.7));
                float wear = .94 + .045 * sin(brush) * (1 - smoothstep(.65, 3, fwidth(brush)));
                float3 albedo = pow(i.color.rgb,2.2) * wear;
                float3 n = normalize(i.normal);
                float key = saturate(dot(n,normalize(float3(-.55,.7,.85))));
                float3 lit = albedo*(.32+1.1*key) + .055*pow(key,12);
                return half4(lit*_DockTint.rgb,1);
            }
            ENDCG
        }
    }
}
