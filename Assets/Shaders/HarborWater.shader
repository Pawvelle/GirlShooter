Shader "GirlShooter/Harbor Water"
{
    Properties
    {
        _Color ("Water absorption", Color) = (0.09, 0.36, 0.42, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface Surf Standard fullforwardshadows
        #include "UnityCG.cginc"

        half4 _Color;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void Surf(Input input, inout SurfaceOutputStandard surface)
        {
            float2 xz = input.worldPos.xz;
            float t = _Time.y;

            // Multi-scale coastal harbor swells + crisp wind capillary ripples
            float a = dot(xz, float2(0.48, 1.35)) - t * 1.15 + sin(xz.x * 0.24) * 0.65;
            float b = dot(xz, float2(-0.98, 1.18)) + t * 0.92 + cos(xz.y * 0.19) * 0.45;
            float c = dot(xz, float2(0.64, -2.45)) - t * 1.65;
            float d = dot(xz, float2(2.35, 1.85)) + t * 2.15;
            float e = dot(xz, float2(-3.10, 2.75)) - t * 2.60;

            half2 slope = float2(0.062, 0.088) * cos(a)
                        + float2(-0.048, 0.068) * cos(b)
                        + float2(0.036, -0.046) * cos(c)
                        + float2(0.026, 0.022) * cos(d)
                        + float2(-0.020, 0.024) * cos(e);

            // Note: top quad faces +Y; surface tangent space aligns normal.z with +Y
            surface.Normal = normalize(half3(slope.x, slope.y, 1.0));
            half3 worldN = WorldNormalVector(input, surface.Normal);
            half3 viewW = normalize(_WorldSpaceCameraPos.xyz - input.worldPos);
            half3 sunDir = normalize(_WorldSpaceLightPos0.xyz);
            half3 reflected = reflect(-viewW, worldN);

            half ndv = saturate(dot(worldN, viewW));
            half fresnel = pow(1.0 - ndv, 3.4);

            // Rich deep Port Elpis teal water + narrow turquoise coastal rim near pier walls
            half nearPierEdge = exp(-pow((abs(xz.y) - 34.0) * 0.28, 2.0)) * step(abs(xz.x), 34.0);
            half nearQuayEdge = exp(-pow((abs(xz.x) - 32.0) * 0.25, 2.0)) * step(abs(xz.y), 36.0);
            half shallows = saturate(nearPierEdge + nearQuayEdge);

            half3 deepCol = _Color.rgb * half3(0.42, 0.68, 0.82);
            half3 shallowCol = _Color.rgb * half3(0.68, 1.08, 1.04);
            half3 baseWater = lerp(deepCol, shallowCol, shallows);
            baseWater *= 0.84 + 0.16 * sin(a * 0.7 + b * 0.5);

            // Animated seafoam near quay walls (around z = +-32.5 and z = +-47, x = +-30.6)
            float waveEdge = sin(xz.x * 1.4 + t * 1.6) * 0.45 + cos(xz.y * 1.7 - t * 1.2) * 0.35;
            half wallFoamZ = exp(-pow((abs(xz.y) - 32.8 + waveEdge * 0.5) * 1.6, 2.0));
            half quayFoamZ = exp(-pow((abs(xz.y) - 48.2 + waveEdge * 0.45) * 1.5, 2.0)) * step(abs(xz.x), 36.0);
            half wallFoamX = exp(-pow((abs(xz.x) - 30.8 + waveEdge * 0.5) * 1.6, 2.0)) * step(abs(xz.y), 33.5);
            half foamMask = saturate((wallFoamZ + quayFoamZ + wallFoamX) * (0.52 + 0.48 * sin(d * 0.8 + e * 0.7)));
            foamMask = smoothstep(0.32, 0.78, foamMask);

            // Crisp Fresnel sky reflection + golden ZZZ Port Elpis solar water sparkles
            half skyGrad = smoothstep(-0.05, 0.65, reflected.y);
            half3 skyReflect = lerp(half3(0.64, 0.82, 0.94), half3(0.24, 0.54, 0.82), skyGrad);
            half sunGlintSharp = pow(saturate(dot(reflected, sunDir)), 200.0) * 2.4;
            half sunGlintBroad = pow(saturate(dot(reflected, sunDir)), 32.0) * 0.22;
            half3 sparkles = half3(1.15, 0.94, 0.64) * (sunGlintSharp + sunGlintBroad);

            surface.Albedo = lerp(baseWater, half3(0.84, 0.92, 0.94), foamMask * 0.62);
            surface.Emission = skyReflect * (0.04 + 0.36 * fresnel) * (1.0 - foamMask * 0.7) + sparkles * (1.0 - foamMask);
            surface.Metallic = 0.08;
            surface.Smoothness = lerp(0.88 - 0.08 * shallows, 0.25, foamMask);
            surface.Occlusion = 1.0;
            surface.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
