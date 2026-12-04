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
            half ambient;
        };

        void Vertex(inout appdata_full vertex, out Input output)
        {
            UNITY_INITIALIZE_OUTPUT(Input, output);
            // A missing vertex stream should leave unrelated materials unchanged.
            output.ambient = vertex.color.r > .05 ? vertex.color.r : 1.0;
        }

        void Surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.worldPos;
            float2 uv = lerp(IN.uv_MainTex, p.xz * _WorldUVScale, step(0.001, _WorldUVScale));
            half3 texel = tex2D(_MainTex, uv).rgb;
            half pattern = sin(dot(p, float3(1.16, 0.81, 1.54))) * sin(dot(p, float3(-0.83, 1.22, 0.72)));
            half variation = pattern * _Variation;
            half groundStain = _Weathering * (1.0 - smoothstep(0.03, 1.5, p.y));
            o.Albedo = _Color.rgb * lerp(1.0, texel, _AlbedoStrength) * (1.0 + variation * 0.23 - groundStain);
            o.Smoothness = saturate(_Glossiness + variation * 0.24);
            #if defined(_HARBOR_ROAD)
            half2 wear = tex2D(_RoadWear, p.xz / float2(14,66) + .5).rg;
            o.Albedo *= 1.0 - wear.r * half3(.30,.27,.23);
            o.Albedo += wear.g * half3(.032,.021,.011);
            o.Smoothness += wear.r * .045;
            #endif
            o.Metallic = _Metallic;
            o.Occlusion = 1.0;
            #if defined(_HARBOR_NORMAL)
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale);
            #endif
            #if defined(_HARBOR_MASK)
            half4 mask = tex2D(_SurfaceMap, uv);
            o.Occlusion = lerp(1.0, mask.g, _OcclusionStrength);
            o.Smoothness = saturate(o.Smoothness + (mask.a - 0.5) * 0.30);
            #endif
            half ambient = lerp(1.0, IN.ambient, _MeshOcclusion);
            o.Occlusion *= ambient;
            o.Albedo *= lerp(1.0, ambient, .19);
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
