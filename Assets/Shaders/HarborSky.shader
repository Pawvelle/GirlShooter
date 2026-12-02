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

                float3 sun = normalize(float3(0.58, 0.10, 0.80));
                float distanceToSun = length(d - sun);
                float3 sunTint = float3(1.0, .66, .47);
                float disk = (1.0 - smoothstep(.021, .024, distanceToSun)) * .37;
                float warmth = exp(-distanceToSun * 4.15) * .40;
                sky += sunTint * (disk + warmth);

                float2 plane = d.xz / max(0.11, d.y + 0.30);
                float2 p = float2(plane.x * 3.0 + plane.y * 0.8, plane.y * 6.5) + 17.3;
                float cloud = Cloud(p);
                float cover = smoothstep(0.48, 0.70, cloud) * smoothstep(0.015, 0.26, d.y);
                float edge = smoothstep(0.005, 0.13, cloud - Cloud(p - float2(0.11, 0.075)));
                float3 darkCloud = lerp(_Zenith.rgb, _Horizon.rgb, .52);
                float3 cloudLight = lerp(float3(.73,.78,.84), float3(1.0,.72,.60),
                    exp(-distanceToSun*2.2) * .72);
                float3 cloudColor = lerp(darkCloud*.82, cloudLight, .34 + edge*.61);
                return half4(lerp(sky, cloudColor, cover * .83), 1);
            }
            ENDCG
        }
    }
}
