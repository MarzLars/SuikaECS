// Shifts colours a colour-blind player would confuse into ones they can tell apart (daltonization).
// Used as a UI Toolkit filter over a whole screen; see Access.cs.
Shader "Hidden/Suika/ColorVision"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always Blend One Zero

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "UnityUIEFilter.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Mode;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            v2f vert(UIEFilterAppData v)
            {
                UIEFilterVertex filter = UIEGetFilterVertex(v);
                v2f o;
                o.pos = filter.position;
                o.uv = filter.uv;
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float4 color = tex2D(_MainTex, i.uv);
                // The source is premultiplied.
                float3 c = color.rgb / max(color.a, 0.0001);

                // What the player sees (Machado et al. 2009, full severity).
                float3x3 seen = _Mode < 1.5
                    ? float3x3(0.152286, 1.052583, -0.204868, 0.114503, 0.786281, 0.099216, -0.003882, -0.048116, 1.051998)
                    : _Mode < 2.5
                    ? float3x3(0.367322, 0.860646, -0.227968, 0.280085, 0.672501, 0.047413, -0.011820, 0.042940, 0.968881)
                    : float3x3(1.255528, -0.076749, -0.178779, -0.078411, 0.930809, 0.147602, 0.004733, 0.691367, 0.303900);
                float3 lost = c - mul(seen, c);
                // Move the lost difference into channels the player still separates.
                float3 shift = _Mode < 2.5
                    ? float3(0, 0.7 * lost.r + lost.g, 0.7 * lost.r + lost.b)
                    : float3(lost.r + 0.7 * lost.b, lost.g + 0.7 * lost.b, 0);
                c = saturate(c + shift);
                if (UIEFilterOutputsLinear()) c = GammaToLinearSpace(c);
                return float4(c * color.a, color.a);
            }
            ENDCG
        }
    }
}
