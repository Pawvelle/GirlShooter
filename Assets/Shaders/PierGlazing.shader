Shader "GirlShooter/Pier Vehicle Glazing"
{
    Properties
    {
        _Color ("Cabin absorption", Color) = (.14, .24, .32, 1)
        _SkyTint ("Reflected sky", Color) = (.62, .84, .98, 1)
        _Coating ("Architectural coating", Range(0, 1)) = 0
        [HideInInspector] _MainTex ("Pane UV", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Pier fullforwardshadows addshadow
        #pragma shader_feature_local _PIER_INTERIOR
        #include "UnityCG.cginc"
        #include "HarborDaylight.cginc"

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
            half ndv = saturate(dot(view, n));
            half rim = pow(1.0 - ndv, 2.75);

            // Crisp 2-band sky & horizon cloud reflection gradient across glazing
            half sky = smoothstep(-0.08, 0.58, reflected.y);
            half horizon = 1.0 - smoothstep(0.0, 0.24, abs(reflected.y));
            half3 zenithCol = _SkyTint.rgb * half3(0.68, 0.88, 1.12);
            half3 horCol = half3(0.95, 0.98, 1.02);
            half3 envReflect = lerp(zenithCol, horCol, horizon * 0.72) * (0.28 + 0.72 * sky);

            // Crisp directional sun glint on angled glass panes
            half3 sunDir = normalize(_WorldSpaceLightPos0.xyz);
            half sunSpec = pow(saturate(dot(reflected, sunDir)), lerp(96.0, 48.0, _Coating)) * lerp(1.15, 0.65, _Coating);

            half3 transmission = _Color.rgb * lerp(0.36, 0.68, _Coating);
            half reflectStrength = lerp(0.16 + rim * 0.52, 0.10 + rim * 0.36, _Coating);
            half3 overhead = envReflect * reflectStrength + half3(1.15, 0.96, 0.72) * sunSpec * 0.45;

            #ifdef _PIER_INTERIOR
            // Shallow parallax interior bays with warm Sixth-Street café / workshop lighting
            float2 pane = saturate(input.uv_MainTex);
            float2 slope = -input.viewDir.xy / max(0.06, input.viewDir.z);
            float2 limit = lerp(pane, 1.0 - pane, step(0.0, slope)) / max(0.0001, abs(slope));
            float depth = min(0.63, min(limit.x, limit.y));
            float2 hit = saturate(pane + slope * depth);
            half back = smoothstep(0.61, 0.63, depth);
            half side = step(limit.x, limit.y);

            half3 plaster = lerp(half3(0.28, 0.30, 0.29), half3(0.16, 0.22, 0.25), side);
            float bay = floor((unity_ObjectToWorld._m03 + unity_ObjectToWorld._m23 + hit.x * 0.35) * 1.73);
            half variation = frac(sin(bay * 37.31) * 193.17);
            half litBay = step(0.48, variation);

            half3 rearCool = half3(0.14, 0.21, 0.26);
            half3 rearWarm = half3(0.46, 0.36, 0.23);
            half3 rear = lerp(rearCool, rearWarm, variation * 0.85);
            half3 room = lerp(plaster, rear, back);

            // Interior desk / shop shelf silhouette & warm overhead light spill
            half bench = 1.0 - smoothstep(0.29, 0.32, hit.y);
            room *= 1.0 - back * bench * 0.48;
            half trim = 1.0 - smoothstep(0.008, 0.022, abs(hit.y - 0.33));
            room += half3(0.10, 0.075, 0.042) * trim * back;
            half ceilingGlow = exp(-pow((1.0 - hit.y) * 2.1, 2.0)) * litBay * back;
            room += half3(0.52, 0.34, 0.14) * ceilingGlow;

            float hem = lerp(0.66, 0.94, variation);
            half blind = smoothstep(hem, hem + 0.018, hit.y);
            room = lerp(room, half3(0.32, 0.34, 0.33) * (1.0 - 0.18 * smoothstep(0.005, 0.028, hit.y - hem)), blind);

            half valance = 1.0 - smoothstep(0.94, 0.97, pane.y);
            transmission = lerp(transmission * 0.58, room, valance) * (1.0 - rim * 0.32);
            overhead += room * litBay * 0.28;
            #endif

            surface.Albedo = transmission;
            surface.Emission = overhead;
            surface.Metallic = lerp(0.18, 0.04, _Coating);
            surface.Smoothness = lerp(0.92, 0.78, _Coating);
            surface.Occlusion = 0.95;
            surface.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
