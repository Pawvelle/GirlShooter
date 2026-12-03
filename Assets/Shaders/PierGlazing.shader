Shader "GirlShooter/Pier Vehicle Glazing"
{
    Properties
    {
        _Color ("Cabin absorption", Color) = (.125, .22, .28, 1)
        _SkyTint ("Reflected sky", Color) = (.38, .58, .73, 1)
        _Coating ("Architectural coating", Range(0, 1)) = 0
        [HideInInspector] _MainTex ("Pane UV", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Standard fullforwardshadows addshadow
        #pragma shader_feature_local _PIER_INTERIOR
        #include "UnityCG.cginc"

        half4 _Color, _SkyTint;
        half _Coating;
        struct Input
        {
            float3 worldNormal;
            float3 worldPos;
            #ifdef _PIER_INTERIOR
            float2 uv_MainTex;
            float3 viewDir;
            #endif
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
            #ifdef _PIER_INTERIOR
            // Intersect the view ray with a shallow room behind each opaque pane.
            float2 pane = saturate(input.uv_MainTex);
            float2 slope = -input.viewDir.xy / max(.06, input.viewDir.z);
            float2 limit = lerp(pane, 1.0 - pane, step(0.0, slope)) / max(.0001, abs(slope));
            float depth = min(.48, min(limit.x, limit.y));
            float2 hit = saturate(pane + slope * depth);
            half back = smoothstep(.46, .48, depth);
            half side = step(limit.x, limit.y);
            half3 plaster = lerp(half3(.145,.154,.143), half3(.065,.098,.107), side);
            half3 rear = lerp(half3(.052,.090,.100), half3(.157,.149,.111),
                smoothstep(.40,.46, hit.x - hit.y * .49));
            half dado = smoothstep(.26,.29,hit.y);
            half3 room = lerp(plaster, rear, back) * lerp(.55, 1.0, dado);
            half valance = 1.0 - smoothstep(.91,.93,pane.y);
            transmission = lerp(transmission * .62, room, valance) * (1.0-rim*.48);
            #endif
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
