Shader "GirlShooter/Pier Vehicle Glazing"
{
    Properties
    {
        _Color ("Cabin absorption", Color) = (.125, .22, .28, 1)
        _SkyTint ("Reflected sky", Color) = (.38, .58, .73, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Standard fullforwardshadows addshadow
        #include "UnityCG.cginc"

        half4 _Color, _SkyTint;
        struct Input
        {
            float3 worldNormal;
            float3 worldPos;
        };

        void Surf(Input input, inout SurfaceOutputStandard surface)
        {
            half3 n = normalize(input.worldNormal);
            half3 view = normalize(_WorldSpaceCameraPos.xyz - input.worldPos);
            half3 reflected = reflect(-view, n);
            half rim = pow(1.0 - saturate(dot(view, n)), 3.0);
            // Soft sky bands break up large planar panes while the BRDF supplies the local specular response.
            half sky = smoothstep(-.05, .53, reflected.y);
            half shoulder = smoothstep(.21, .37, reflected.y) * (1.0 - smoothstep(.44, .57, reflected.y));
            surface.Albedo = _Color.rgb * (.34 + sky * .19);
            surface.Emission = _SkyTint.rgb * (.045 + sky * .17 + shoulder * .034 + rim * .086);
            surface.Metallic = .04;
            surface.Smoothness = .63;
            surface.Occlusion = .9;
            surface.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
