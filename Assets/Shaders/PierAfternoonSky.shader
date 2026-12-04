Shader "GirlShooter/Pier Afternoon Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.11, 0.39, 0.72, 1)
        _Horizon ("Horizon", Color) = (0.78, 0.90, 0.96, 1)
        _Cloud ("Cloud illumination", Color) = (1.0, 0.97, 0.92, 1)
        [NoScaleOffset] _Weather ("Maritime cloud transport", 2D) = "black" {}
        _Sun ("Sun direction", Vector) = (0.45, 0.67, -0.58, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            half4 _Zenith, _Horizon, _Cloud;
            float4 _Sun;
            sampler2D _Weather;

            struct Sky
            {
                float4 clip : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Sky Vert(appdata_base input)
            {
                Sky output;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.direction = input.vertex.xyz;
                return output;
            }

            half4 Frag(Sky input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float3 sunDir = normalize(_Sun.xyz);
                float y = max(dir.y, 0.0);
                float aligned = saturate(dot(dir, sunDir));
                float sunHoriz = saturate(dot(normalize(float3(dir.x, 0.0, dir.z) + 1e-5),
                                              normalize(float3(sunDir.x, 0.0, sunDir.z) + 1e-5)));

                // ZZZ 3-stop crisp afternoon sky gradient (deep cerulean zenith so clouds & horizon pop cleanly)
                half3 midAzure = lerp(_Zenith.rgb, _Horizon.rgb, 0.30);
                half3 baseSky = lerp(_Horizon.rgb, midAzure, smoothstep(0.0, 0.16, y));
                baseSky = lerp(baseSky, _Zenith.rgb, pow(saturate((y - 0.10) * 1.32), 0.68));

                // Luminous coastal horizon veil & subtle warm apricot sunward scatter (kept compact near horizon)
                half horizonMist = pow(1.0 - saturate(y * 5.8), 2.0);
                half3 warmHorizon = half3(1.04, 0.86, 0.68);
                baseSky = lerp(baseSky, lerp(_Horizon.rgb, warmHorizon, pow(sunHoriz, 2.5) * 0.52), horizonMist * 0.65);

                // Subtle iconic New Eridu iridescent high-altitude shimmer arc in the northern harbor sky
                float northMask = smoothstep(0.05, 0.55, dir.z) * smoothstep(-0.35, 0.35, 0.5 - abs(dir.x));
                float arcDist = abs(y - (0.145 - dir.x * dir.x * 0.16));
                float arcBand = exp(-pow(arcDist * 26.0, 2.0)) * northMask;
                float prismPhase = saturate((y - (0.115 - dir.x * dir.x * 0.16)) * 18.0);
                half3 prismCol = half3(0.5 + 0.5 * cos(6.2831 * (prismPhase + 0.0)),
                                       0.5 + 0.5 * cos(6.2831 * (prismPhase + 0.33)),
                                       0.5 + 0.5 * cos(6.2831 * (prismPhase + 0.67)));
                baseSky += prismCol * (arcBand * 0.14);

                // Painterly 3-channel volumetric cumulus panorama (R: alpha, G: sunlit crown, B: silver rim)
                float2 uv = float2(0.5 + atan2(dir.x, dir.z) * 0.15915494, asin(saturate(y)) * 0.63661977);
                half3 cloud = tex2D(_Weather, uv).rgb;
                half cloudAlpha = cloud.r;
                half cloudLit = cloud.g;
                half cloudRim = cloud.b;

                // Crisp ZZZ cloud palette: sculpted cool periwinkle undersides -> warm cream-peach crowns
                half3 cloudShade = lerp(_Zenith.rgb * 0.82 + half3(0.14, 0.18, 0.28), half3(0.42, 0.54, 0.76), 0.58);
                half3 cloudHighlight = _Cloud.rgb * half3(1.14, 1.06, 0.94);
                half3 mieRimTint = half3(1.18, 0.88, 0.64) * (0.22 + 0.78 * pow(aligned, 3.0));
                half3 cloudColor = lerp(cloudShade, cloudHighlight, smoothstep(0.08, 0.82, cloudLit))
                                 + cloudRim * mieRimTint * 0.24;

                // Blend cloud bank cleanly from low horizon mist up into crisp sky
                half horizonBlend = smoothstep(0.015, 0.085, y);
                half3 sky = lerp(baseSky, cloudColor, saturate(cloudAlpha * 1.15) * horizonBlend);

                // Sun disc + Mie atmospheric corona (HDR values trigger ACES bloom cleanly)
                half sunHalo = pow(aligned, 6.0) * 0.22 + pow(aligned, 42.0) * 0.68;
                half sunCore = smoothstep(0.9978, 0.9993, aligned) * 2.6;
                half sunOcclusion = 1.0 - cloudAlpha * 0.76;
                sky += half3(1.15, 0.86, 0.56) * sunHalo * (0.35 + 0.65 * sunOcclusion);
                sky += half3(1.35, 1.18, 0.92) * sunCore * sunOcclusion;

                // Keep lower hemisphere coherent for reflection probes
                if (dir.y < 0.0)
                    sky = lerp(baseSky, half3(0.16, 0.34, 0.44), saturate(-dir.y * 2.6));

                return half4(sky, 1.0);
            }
            ENDCG
        }
    }
}
