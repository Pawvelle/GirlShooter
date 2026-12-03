Shader "GirlShooter/Pier Vehicle Glazing"
{
    Properties
    {
        _Color ("Cabin absorption", Color) = (.125, .22, .28, 1)
        _SkyTint ("Reflected sky", Color) = (.38, .58, .73, 1)
        _Coating ("Architectural coating", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Standard fullforwardshadows addshadow
        #include "UnityCG.cginc"

        half4 _Color, _SkyTint;
        half _Coating;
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
            half sky = smoothstep(-.04, .50, reflected.y);
            half horizon = 1.0 - smoothstep(.0, .26, abs(reflected.y));
            half3 transmission = _Color.rgb * lerp(.32, .71, _Coating);
            half3 overhead = _SkyTint.rgb * sky * (.022 + rim*.063 + _Coating*.14);
            half3 horizonTint = _SkyTint.rgb * horizon * rim * .10 * _Coating;
            surface.Albedo = transmission;
            surface.Emission = overhead + horizonTint;
            surface.Metallic = lerp(.19, .0, _Coating);
            surface.Smoothness = lerp(.83, .59, _Coating);
            surface.Occlusion = .9;
            surface.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
