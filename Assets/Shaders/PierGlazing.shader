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
            // The Standard BRDF receives the local cubemap. Keep the cabin contribution
            // dark and add only the portion of skylight the pane actually faces.
            half sky = smoothstep(.15,.78,reflected.y);
            surface.Albedo = _Color.rgb * .32;
            surface.Emission = _SkyTint.rgb * sky * (.018 + rim*.03);
            surface.Metallic = .19;
            surface.Smoothness = .83;
            surface.Occlusion = .9;
            surface.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
