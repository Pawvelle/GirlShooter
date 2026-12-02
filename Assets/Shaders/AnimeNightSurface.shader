Shader "GirlShooter/AnimeNightSurface"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.6
        _OcclusionMap ("Occlusion", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = 0.6
        _MetallicGlossMap ("Metallic Gloss", 2D) = "white" {}
        _GlossMapScale ("Gloss Scale", Range(0, 1)) = 0.75
        _Glossiness ("Smoothness", Range(0, 1)) = 0.45
        _Metallic ("Metallic", Range(0, 1)) = 0.1
        _Wetness ("Rain Wetness", Range(0, 1)) = 0.45
        _MoonRim ("Moon Rim Tint", Color) = (0.28, 0.56, 0.96, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300

        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Standard fullforwardshadows
        #include "UnityStandardUtils.cginc"

        sampler2D _MainTex, _BumpMap, _OcclusionMap, _MetallicGlossMap;
        fixed4 _Color;
        half _BumpScale, _OcclusionStrength, _GlossMapScale, _Glossiness, _Metallic, _Wetness;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void Surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            half3 tNorm = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);

            half3 wGeomNorm = WorldNormalVector(IN, half3(0.0, 0.0, 1.0));
            half upFace = saturate((wGeomNorm.y - 0.65) * 3.5);
            half splashDarken = lerp(0.76, 1.0, saturate(IN.worldPos.y * 1.1));

            half occ = LerpOneTo(tex2D(_OcclusionMap, IN.uv_MainTex).g, _OcclusionStrength);
            half mg = tex2D(_MetallicGlossMap, IN.uv_MainTex).a;

            // Organic 2-octave puddle mask: water pools flatten coarse asphalt bumps so highlights mirror cleanly
            float2 wp = IN.worldPos.xz;
            half n1 = sin(wp.x * 0.31 + cos(wp.y * 0.24) * 1.7) * 0.5 + 0.5;
            half n2 = cos(wp.y * 0.68 - sin(wp.x * 0.53) * 1.4) * 0.5 + 0.5;
            half puddleRaw = lerp(n1, n2, 0.42);
            half wetness = saturate(_Wetness * 1.5);
            half puddle = smoothstep(0.58, 0.78, puddleRaw) * wetness * upFace;
            half damp = saturate(puddleRaw * 0.65 + 0.25) * wetness * upFace;

            o.Normal = lerp(tNorm, half3(0.0, 0.0, 1.0), puddle * 0.92);
            o.Albedo = c.rgb * splashDarken * (1.0 - damp * 0.18 - puddle * 0.28);
            o.Metallic = saturate(_Metallic);
            half baseSmooth = lerp(_Glossiness, _Glossiness * 0.5 + mg * 0.4, 0.35);
            half dampSmooth = lerp(baseSmooth, max(baseSmooth, 0.48), damp);
            o.Smoothness = saturate(lerp(dampSmooth, 0.90, puddle));
            o.Occlusion = occ;
            o.Emission = 0;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
