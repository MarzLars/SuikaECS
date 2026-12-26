Shader "Hidden/Suika/Dock"
{
    Properties { _MainTex ("Surface", 2D) = "white" {} }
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
            sampler2D _MainTex;
            float4x4 _DockProjection;
            float4 _DockTint;
            float _Mural;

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
                float3 albedo = tex2D(_MainTex,i.uv).rgb*i.color.rgb;
                if (_Mural > .5) {
                    float edge = smoothstep(.23,.36,abs(i.uv.x-.5));
                    return half4(albedo*lerp(.13,.48,edge),1);
                }
                bool prop = i.color.b < .999 || i.color.r < .999;
                if (prop) {
                    float2 grain = floor(i.local.xy * float2(.6,1.75));
                    float wear = frac(52.982 * frac(dot(grain,float2(.06711,.00584))));
                    albedo = pow(albedo,2.2) * (.68 + .32 * wear);
                    albedo += .12 * step(.965,wear);
                }
                float3 n = normalize(i.normal);
                float3 l = normalize(float3(-.55,.7,.85));
                float diffuse = saturate(dot(n,l));
                float shine = pow(saturate(dot(n,normalize(l+float3(0,0,1)))),32);
                float3 rim = float3(.02,.75,1)*saturate(-n.x)+float3(1,.02,.31)*saturate(n.x);
                float3 lit = albedo*(.44+.8*diffuse)+shine*(prop ? .14 : .26)+rim*(prop ? .1 : .28);
                return half4(lit*_DockTint.rgb,1);
            }
            ENDCG
        }
    }
}
