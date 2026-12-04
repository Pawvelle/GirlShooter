Shader "GirlShooter/Harbor Surface"
{
    Properties
    {
        _Color ("Base tint", Color) = (0.7, 0.7, 0.7, 1)
        _MainTex ("Albedo and shared tiling", 2D) = "white" {}
        _AlbedoStrength ("Albedo texture influence", Range(0, 1)) = 0.72
        _WorldUVScale ("Planar world UV repeats per meter (0 = mesh UV)", Range(0, 3)) = 0
        [Toggle(_HARBOR_NORMAL)] _UseNormal ("Use normal map", Float) = 0
        [Normal][NoScaleOffset] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal scale", Range(0, 1)) = 0.35
        [Toggle(_HARBOR_MASK)] _UseMask ("Use packed surface map", Float) = 0
        [NoScaleOffset] _SurfaceMap ("Surface map (G: AO, A: smoothness)", 2D) = "white" {}
        _OcclusionStrength ("Baked occlusion influence", Range(0, 1)) = 0.55
        _Glossiness ("Smoothness", Range(0, 1)) = 0.28
        _Metallic ("Exposed metal", Range(0, 1)) = 0
        _Variation ("Surface variation", Range(0, 1)) = 0.20
        _Weathering ("Ground-level weathering", Range(0, 0.3)) = 0
        [NoScaleOffset] _RoadWear ("Freight traffic and curb dust", 2D) = "black" {}
        _MeshOcclusion ("Vertex baked contact influence", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 250

        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Pier fullforwardshadows addshadow vertex:Vertex
        #pragma shader_feature_local _HARBOR_ROAD
        #pragma shader_feature_local _HARBOR_NORMAL
        #pragma shader_feature_local _HARBOR_MASK
        #include "UnityStandardUtils.cginc"
        #include "HarborDaylight.cginc"

        sampler2D _MainTex, _BumpMap, _SurfaceMap;
        sampler2D _RoadWear;
        half4 _Color;
        half _AlbedoStrength, _WorldUVScale, _BumpScale, _OcclusionStrength, _Glossiness, _Metallic, _Variation, _Weathering, _MeshOcclusion;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
            half ambient;
        };

        void Vertex(inout appdata_full vertex, out Input output)
        {
            UNITY_INITIALIZE_OUTPUT(Input, output);
            output.ambient = vertex.color.r > 0.05 ? vertex.color.r : 1.0;
        }

        void Surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.worldPos;
            float2 uv = lerp(IN.uv_MainTex, p.xz * _WorldUVScale, step(0.001, _WorldUVScale));
            half3 texel = tex2D(_MainTex, uv).rgb;

            // Multi-scale world-space micro/macro breakup (prevents uniform plastic sheen)
            half macroVar = sin(dot(p, float3(0.41, 0.29, 0.53))) * sin(dot(p, float3(-0.37, 0.44, 0.27)));
            half midVar = sin(dot(p, float3(1.16, 0.81, 1.54))) * sin(dot(p, float3(-0.83, 1.22, 0.72)));
            half fineGrain = sin(dot(p, float3(7.3, 5.1, 8.7))) * sin(dot(p, float3(-6.4, 7.9, 4.3)));
            half variation = (macroVar * 0.52 + midVar * 0.34 + fineGrain * 0.14) * _Variation;

            half groundStain = _Weathering * (1.0 - smoothstep(0.02, 1.15, p.y));
            half dampBand = _Weathering * 0.55 * (1.0 - smoothstep(0.0, 0.32, p.y));

            o.Albedo = _Color.rgb * lerp(1.0, texel, _AlbedoStrength)
                     * (1.0 + variation * 0.28 - groundStain);
            o.Smoothness = saturate(_Glossiness + variation * 0.22 + dampBand * 0.25);

            #if defined(_HARBOR_ROAD)
            half3 wear = tex2D(_RoadWear, p.xz / float2(14.0, 66.0) + 0.5).rgb;
            o.Albedo *= 1.0 - wear.r * half3(0.28, 0.26, 0.22);
            o.Albedo += wear.g * half3(0.055, 0.044, 0.032);
            // Sunlit polished rubber wheel tracks & subtle damp aggregate sheen patches
            o.Smoothness = saturate(o.Smoothness + wear.r * 0.18 + wear.b * 0.09 - wear.g * 0.08);
            #endif

            o.Metallic = _Metallic;
            o.Occlusion = 1.0;

            #if defined(_HARBOR_NORMAL)
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale);
            #endif

            #if defined(_HARBOR_MASK)
            half4 mask = tex2D(_SurfaceMap, uv);
            o.Occlusion = lerp(1.0, mask.g, _OcclusionStrength);
            o.Smoothness = saturate(o.Smoothness + (mask.a - 0.5) * 0.36);
            #endif

            half ambient = lerp(1.0, IN.ambient, _MeshOcclusion);
            o.Occlusion *= ambient;
            o.Albedo *= lerp(1.0, ambient, 0.32);

            // Real PBR grazing Fresnel smoothness (no artificial additive shadow wash)
            float3 worldN = WorldNormalVector(IN, o.Normal);
            float3 viewW = normalize(_WorldSpaceCameraPos.xyz - p);
            half ndv = saturate(dot(worldN, viewW));
            half fres = pow(1.0 - ndv, 3.8);
            half skyFacing = smoothstep(-0.20, 0.85, worldN.y);
            o.Smoothness = saturate(o.Smoothness + fres * 0.14 * skyFacing);
            o.Emission = half3(0.0, 0.0, 0.0);
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
