Shader "GirlShooter/Harbor Water"
{
    Properties
    {
        _Color ("Water absorption", Color) = (.09,.25,.29,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Standard fullforwardshadows
        #include "UnityCG.cginc"

        half4 _Color;
        struct Input { float3 worldPos; };
        void Surf(Input input, inout SurfaceOutputStandard surface)
        {
            float2 xz = input.worldPos.xz;
            float a = dot(xz,float2(.53,1.41)) - _Time.y*1.02 + sin(xz.x*.274)*.55;
            float b = dot(xz,float2(-1.05,1.23)) + _Time.y*.83;
            float c = dot(xz,float2(.46,2.82)) - _Time.y*1.54;
            half2 slope = float2(.047,.069)*cos(a) + float2(-.032,.054)*cos(b) + float2(.021,.031)*cos(c);
            half shallows = 1.0-smoothstep(35.0,52.0,abs(xz.y));
            surface.Albedo = _Color.rgb*(.73 + .045*sin(a*.55+b*.34) + .35*shallows);
            surface.Normal = normalize(half3(slope,1));
            surface.Metallic = .05;
            surface.Smoothness = .75 - .13*shallows;
            surface.Occlusion = 1;
            surface.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
