Shader "GirlShooter/HarborSky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.02, 0.035, 0.095, 1)
        _Horizon ("Horizon", Color) = (0.08, 0.14, 0.30, 1)
        _HarborGlow ("Neon City Haze", Color) = (0.28, 0.12, 0.36, 1)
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
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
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

            float Stars(float3 d, float scale)
            {
                float2 uv = d.xz / max(0.22, d.y + 0.45) * scale;
                float2 cell = floor(uv);
                float2 f = frac(uv) - 0.5;
                float rnd = Hash(cell);
                if (rnd < 0.965) return 0.0;
                float dist = length(f - (float2(Hash(cell + 1.7), Hash(cell + 9.3)) - 0.5) * 0.6);
                float twinkle = 0.65 + 0.35 * sin(_Time.y * (1.5 + rnd * 3.0) + rnd * 20.0);
                return smoothstep(0.14, 0.01, dist) * twinkle * smoothstep(0.05, 0.35, d.y);
            }

            half4 Frag(SkyVertex i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float altitude = max(d.y, 0.0);

                // Midnight indigo-to-twilight sky gradient + dual neon city horizon bounce
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, smoothstep(0.0, 0.58, altitude));
                float cityMag = pow(saturate(dot(d, normalize(float3(-0.35, 0.02, 0.93)))), 3.0);
                float cityCyan = pow(saturate(dot(d, normalize(float3(0.42, 0.02, 0.90)))), 3.5);
                sky += _HarborGlow.rgb * (cityMag * exp(-altitude * 7.5) * 0.72);
                sky += float3(0.06, 0.28, 0.42) * (cityCyan * exp(-altitude * 8.0) * 0.55);
                sky = lerp(sky, _Horizon.rgb * 0.35, smoothstep(0.0, 0.30, max(-d.y, 0.0)));

                // Luminous anime moon + atmospheric halo
                float3 moonDir = normalize(float3(0.44, 0.34, 0.83));
                float moonDist = length(d - moonDir);
                float moonDisk = 1.0 - smoothstep(0.032, 0.036, moonDist);
                float moonHalo = exp(-moonDist * 8.5) * 0.42 + exp(-moonDist * 2.8) * 0.14;
                float3 moonCol = float3(0.84, 0.93, 1.0) * (moonDisk * 1.45) + float3(0.32, 0.54, 0.92) * moonHalo;
                sky += moonCol;

                // Twinkling multi-layer starfield
                float starVal = Stars(d, 48.0) * 0.85 + Stars(d + 0.13, 86.0) * 0.55;
                sky += float3(0.80, 0.90, 1.0) * starVal;

                // Stylized anime night clouds rim-lit by moonlight and neon horizon
                float2 plane = d.xz / max(0.12, d.y + 0.28);
                float2 p = float2(plane.x * 2.6 + plane.y * 0.6, plane.y * 5.8) + 14.7 + _Time.y * 0.008;
                float cloud = Cloud(p);
                float cover = smoothstep(0.50, 0.74, cloud) * smoothstep(0.02, 0.28, d.y);
                float edge = smoothstep(0.005, 0.12, cloud - Cloud(p - float2(0.10, 0.07)));
                float3 darkCloud = lerp(_Zenith.rgb * 0.95, _Horizon.rgb * 0.85, 0.45);
                float3 rimCloud = lerp(float3(0.32, 0.44, 0.72), float3(0.68, 0.84, 1.0), exp(-moonDist * 2.4));
                float3 cloudCol = lerp(darkCloud, rimCloud, 0.22 + edge * 0.62);

                return half4(lerp(sky, cloudCol, cover * 0.76), 1.0);
            }
            ENDCG
        }
    }
}
