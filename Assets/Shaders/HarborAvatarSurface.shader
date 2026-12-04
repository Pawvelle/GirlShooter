Shader "GirlShooter/Harbor Avatar Surface"
{
    Properties
    {
        _Color ("Dye", Color) = (1,1,1,1)
        _MainTex ("Painted albedo", 2D) = "white" {}
        [Normal] _BumpMap ("Painted normal", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0,1)) = .55
        _Smoothness ("Surface smoothness", Range(0,1)) = .44
        _Fiber ("Hair sheen", Range(0,1)) = 0
        _Cutoff ("Alpha cutoff",Range(0,1)) = .48
        [Enum(UnityEngine.Rendering.CullMode)] _CullMode ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull [_CullMode]
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf PierSkin fullforwardshadows addshadow alphatest:_Cutoff
        #include "UnityStandardUtils.cginc"
        #include "HarborDaylight.cginc"

        sampler2D _MainTex, _BumpMap;
        fixed4 _Color;
        half _BumpScale, _Smoothness, _Fiber;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float3 viewDir;
        };

        void Surf(Input i,inout SurfaceOutputStandardSpecular o)
        {
            fixed4 paint = tex2D(_MainTex,i.uv_MainTex) * _Color;
            half3 surfaceNormal = UnpackScaleNormal(tex2D(_BumpMap,i.uv_BumpMap),_BumpScale);
            half3 view = normalize(i.viewDir);
            half edge = pow(1.0-saturate(dot(surfaceNormal,view)),4.1);
            half direction = saturate(1.0 - abs(view.y));
            o.Albedo = paint.rgb * (1.0 - edge * .055);
            o.Normal = surfaceNormal;
            o.Specular = lerp(half3(.030,.027,.031),half3(.083,.10,.13),_Fiber*(.31+.69*direction));
            o.Smoothness = saturate(_Smoothness + edge*_Fiber*.135);
            o.Occlusion = lerp(.94,1.0,saturate(paint.g+.21));
            o.Emission = paint.rgb * .025 + edge * _Fiber * half3(.016,.021,.032);
            o.Alpha = paint.a;
        }
        ENDCG
    }

    Fallback "Transparent/Cutout/Diffuse"
}
