Shader "Hidden/Suika/StreetFoil"
{
    Properties { _MainTex ("Token Atlas", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Prism, _Clock, _Tilt;

            float4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float2 p = frac(uv * float2(3,2)) * 2 - 1;
                float r = length(p);
                float3 baseColor = tex2D(_MainTex, uv).rgb;
                float lum = dot(baseColor, float3(.21,.72,.07));
                // A convex foil surface under a moving virtual eye.
                float3 n = normalize(float3(p * .74, 1 - .38*r*r));
                float3 eye = normalize(float3(_Tilt + .32*sin(_Clock), .23*cos(_Clock), 1));
                float3 ray = reflect(-eye,n);
                float phase = dot(ray.xy,float2(.67,.39)) + .11*_Clock;
                float3 spectrum = .5 + .5*cos(6.283185*(phase + float3(0,.667,.333)));
                float3 foil = lerp(lerp(float3(.02,.28,1),float3(.06,1,.91),spectrum.g), spectrum, _Prism);
                // Three printing inks with a shifting halftone threshold.
                float2 cell = frac(float2(p.x+p.y,p.y-p.x)*14 + .15*ray.xy) - .5;
                float tone = lum + .16*(.32-length(cell));
                float3 ink = lerp(float3(.008,.009,.035), foil, smoothstep(.08,.13,tone));
                ink = lerp(ink, float3(1,.96,.79), smoothstep(.57,.67,tone));
                float glint = pow(saturate(1-abs(ray.x+.42*ray.y)),12);
                float rim = smoothstep(.855,.89,r);
                float3 color = lerp(baseColor,ink,.34+.28*_Prism);
                color += foil*(.14+.54*rim) + glint*(.2+.6*lum);
                if (_Prism > .5)
                    color += .6*step(.5,cos(atan2(p.y,p.x)*24+_Clock*2))*rim;
                return float4(saturate(color),1);
            }
            ENDCG
        }
    }
}
