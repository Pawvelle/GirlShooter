Shader "GirlShooter/HarborSky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.02, 0.035, 0.09, 1)
        _Horizon ("Horizon", Color) = (0.09, 0.13, 0.25, 1)
        _HarborGlow ("City haze", Color) = (0.22, 0.12, 0.21, 1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float4 _Zenith, _Horizon, _HarborGlow;

            struct SkyVertex
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            SkyVertex Vert(appdata_base v)
            {
                SkyVertex o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(124.61, 298.75))) * 46375.73);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + 1.0), f.x), f.y);
            }

            float Cloud(float2 p)
            {
                return 0.54 * Noise(p) + 0.27 * Noise(p * 2.03 + 5.2)
                      + 0.13 * Noise(p * 4.31 - 12.3) + 0.06 * Noise(p * 8.5);
            }

            half4 Frag(SkyVertex i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float altitude = max(d.y, 0.0);
                float city = pow(saturate(dot(d, normalize(float3(0.23, 0.03, 0.97)))), 4.0);
                float haze = city * exp(-altitude * 9.2);
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, smoothstep(0.0, 0.58, altitude));
                sky = lerp(sky, _HarborGlow.rgb, 0.54 * haze);
                sky = lerp(sky, _Horizon.rgb * 0.42, smoothstep(0.0, 0.30, max(-d.y, 0.0)));

                float3 moon = normalize(float3(-0.13, 0.34, 0.93));
                float moonDistance = length(d - moon);
                float3 moonColor = float3(0.81, 0.89, 1.0);
                float disk = (1.0 - smoothstep(0.013, 0.015, moonDistance))
                    * (0.78 + 0.22 * Noise(d.xz * 1610.0));
                float halo = exp(-moonDistance * 22.0) * 0.18;
                sky += moonColor * (disk * 1.26 + halo);

                float2 dome = float2(atan2(d.x, d.z), d.y) * float2(255.0, 191.0);
                float2 tile = floor(dome);
                float2 off = float2(Hash(tile + 7.1), Hash(tile + 37.2)) * 0.66 + 0.17;
                float star = (1.0 - smoothstep(0.018, 0.085, length(frac(dome) - off)))
                    * step(0.991, Hash(tile)) * smoothstep(0.18, 0.55, d.y);
                sky += moonColor * star * 0.52;

                float2 plane = d.xz / max(0.11, d.y + 0.30);
                float2 p = float2(plane.x * 3.0 + plane.y * 0.8, plane.y * 6.5) + 17.3;
                float cloud = Cloud(p);
                float cover = smoothstep(0.48, 0.70, cloud) * smoothstep(0.015, 0.26, d.y);
                float edge = smoothstep(0.005, 0.13, cloud - Cloud(p - float2(0.11, 0.075)));
                float3 cloudColor = lerp(_Zenith.rgb * 0.67, _Horizon.rgb * 0.74, 0.46 + 0.38 * edge);
                cloudColor += moonColor * exp(-moonDistance * 7.0) * edge * 0.17;
                return half4(lerp(sky, cloudColor, cover * 0.78), 1);
            }
            ENDCG
        }
    }
}
