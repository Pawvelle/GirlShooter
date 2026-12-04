Shader "GirlShooter/Tailored Fabric"
{
    Properties
    {
        _Color ("Dye", Color) = (.31,.40,.56,1)
        _MainTex ("Fabric dye variation", 2D) = "white" {}
        _BumpMap ("Weave normal", 2D) = "bump" {}
        _BumpScale ("Weave depth", Range(0,1)) = .28
        _Glossiness ("Surface polish", Range(0,1)) = .38
        _Sheen ("Fiber sheen", Range(0,1)) = .35
        [HideInInspector] _Metallic ("Metallic", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Pier fullforwardshadows
        #include "UnityStandardUtils.cginc"
        #include "HarborDaylight.cginc"

        sampler2D _MainTex;
        sampler2D _BumpMap;
        fixed4 _Color;
        half _BumpScale, _Glossiness, _Sheen;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float3 viewDir;
            fixed4 color : COLOR;
        };

        void Surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 uv = i.uv_MainTex;
            half3 dyed = tex2D(_MainTex, uv).rgb * _Color.rgb;
            half3 fibers = UnpackScaleNormal(tex2D(_BumpMap, i.uv_BumpMap), _BumpScale);
            half bias = sin(uv.y * 28.5 + 1.6 * sin(uv.x * 19.0));
            half crease = smoothstep(.67, 1.0, bias) * .06;
            half NdotV = saturate(dot(normalize(i.viewDir), fibers));
            half fuzz = pow(1.0 - NdotV, 3.4) * _Sheen;
            half weave = tex2D(_BumpMap, i.uv_BumpMap).g - .5;

            o.Normal = fibers;
            o.Albedo = dyed * (1.0 - crease) * lerp(.79, 1.04, saturate(i.color.r))
                       + fuzz * dyed * half3(.18,.22,.30);
            o.Occlusion = lerp(.72, 1.0, saturate(i.color.r));
            o.Metallic = .0;
            o.Smoothness = saturate(_Glossiness + weave * .18 - crease + fuzz * .19);
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Standard"
}
