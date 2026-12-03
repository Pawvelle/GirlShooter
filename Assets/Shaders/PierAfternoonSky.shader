Shader "GirlShooter/Pier Afternoon Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.09, 0.27, 0.49, 1)
        _Horizon ("Horizon", Color) = (0.39, 0.62, 0.72, 1)
        _Cloud ("Cloud illumination", Color) = (0.91, 0.89, 0.78, 1)
        _Sun ("Sun direction", Vector) = (0.3, 0.67, -0.69, 0)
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

            half4 _Zenith, _Horizon, _Cloud;
            float4 _Sun;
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

            float Hash(float2 p)
            {
                p = frac(p * float2(0.3183, 0.3679));
                p += dot(p, p + 19.17);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1,0)), f.x),
                    lerp(Hash(cell + float2(0,1)), Hash(cell + 1.0), f.x), f.y);
            }

            float Cloud(float2 p)
            {
                return .56 * Noise(p) + .255 * Noise(p * 2.04 + 3.7)
                    + .13 * Noise(p * 4.13 - 6.2) + .055 * Noise(p * 8.07 + 12.8);
            }

            half4 Frag(Sky input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float y = max(dir.y, 0.0);
                half3 baseColor = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(y * 1.58), .59));
                float2 p = dir.xz / max(.20, dir.y + .31) * float2(2.85, 3.72) + float2(4.77, 9.56);
                float cloud = Cloud(p);
                float coverage = smoothstep(.485, .66, cloud) * smoothstep(-.015, .105, y);
                float shade = smoothstep(-.035,.115, cloud - Cloud(p + _Sun.xz * .19));
                half3 cloudColor = lerp(_Cloud.rgb * half3(.68,.77,.88), _Cloud.rgb, shade);
                half3 sky = lerp(baseColor, cloudColor, coverage);
                float equator = 1.0 - smoothstep(.0,.23,y);
                sky += half3(.035,.028,.014) * equator * pow(saturate(dot(normalize(_Sun.xyz),dir)),3.0);
                return half4(sky, 1);
            }
            ENDCG
        }
    }
}
