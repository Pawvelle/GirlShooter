Shader "GirlShooter/HarborRecessedGlass"
{
    Properties
    {
        _MainTex ("Window coordinates", 2D) = "white" {}
        _Tint ("Interior light", Color) = (0.86, 0.58, 0.35, 1)
        _Strength ("Interior brightness", Range(0, 2)) = 0.7
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface Surf Standard
        #pragma target 3.0

        struct Input
        {
            float2 uv_MainTex;
            float3 viewDir;
        };

        half4 _Tint;
        half _Strength;

        void Surf(Input i, inout SurfaceOutputStandard o)
        {
            float2 uv = i.uv_MainTex;
            float3 view = normalize(i.viewDir);
            float usable = max(0.20, abs(view.z));
            float2 behind = uv - clamp(view.xy / usable, -2.0, 2.0) * 0.12;
            float2 inset = min(behind, 1.0 - behind);
            float cavity = smoothstep(-0.13, 0.14, min(inset.x, inset.y));
            float ceiling = exp(-10.0 * abs(behind.y - .72));
            float warmth = .38 + .57 * smoothstep(.03, .82, behind.y) + ceiling * .24;
            float bands = .92 + .08 * sin(behind.x * 31.0 + .38 * sin(behind.y * 8.0));
            float panelShadow = 1.0 - smoothstep(.05, .11, abs(behind.x - .23)) * .06;
            float fresnel = pow(1.0 - abs(view.z), 3.2);
            float3 room = _Tint.rgb * warmth * bands * lerp(.10, 1.0, cavity) * panelShadow;
            float3 sky = lerp(float3(.024,.035,.052), float3(.071,.100,.141), smoothstep(.16, .85, uv.y));
            o.Albedo = lerp(float3(.030,.042,.053), _Tint.rgb * .11, cavity * .75);
            o.Emission = lerp(room * _Strength, sky, fresnel * .62);
            o.Smoothness = .72;
            o.Metallic = .14;
            o.Alpha = 1.0;
        }
        ENDCG
    }

    FallBack "Standard"
}
