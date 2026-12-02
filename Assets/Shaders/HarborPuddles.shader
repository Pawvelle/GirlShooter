Shader "GirlShooter/HarborPuddles"
{
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _HarborRoadMirror;
            float _HarborRoadMirrorReady;

            struct Vertex
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float4 screen : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            Vertex Vert(appdata_base v)
            {
                Vertex o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.screen = ComputeScreenPos(o.position);
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float RainRing(float2 worldXZ, float2 seed)
            {
                float2 cell = floor(worldXZ * 1.45 + seed);
                float rnd = frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
                float phase = frac(_Time.y * 0.72 + rnd);
                float2 local = frac(worldXZ * 1.45 + seed) - 0.5;
                float dist = length(local);
                float ring = exp(-pow((dist - phase * 0.40) * 32.0, 2.0)) * (1.0 - phase);
                return ring;
            }

            half4 Frag(Vertex i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float2 nCoord = i.world.xz * 0.55;
                float fbm = Noise2D(nCoord) * 0.58 + Noise2D(nCoord * 2.3 + 4.1) * 0.28 + Noise2D(nCoord * 5.1 - 1.7) * 0.14;
                float edge = length(p) + (fbm - 0.5) * 0.46;
                half shape = 1.0 - smoothstep(0.56, 0.94, edge);
                half elevation = normalize(_WorldSpaceCameraPos.xyz - i.world).y;
                half fresnel = 0.08 + 0.84 * pow(1.0 - saturate(elevation), 2.8);
                float2 uv = i.screen.xy / max(0.01, i.screen.w);

                // Flat glassy water surface with delicate raindrop rings (no heavy wavy UV warp)
                float r1 = RainRing(i.world.xz, float2(0.0, 0.0));
                float r2 = RainRing(i.world.xz * 1.12, float2(4.7, 2.3));
                float2 ripple = float2(sin(i.world.z * 7.0 + i.world.x * 5.0 + _Time.y * 0.7),
                    cos(i.world.x * 9.0 + i.world.z * 6.0 - _Time.y * 0.85)) * float2(0.00022, 0.00016)
                    + (r1 - r2) * float2(0.00045, 0.00038);

                half3 image = tex2D(_HarborRoadMirror, saturate(uv + ripple)).rgb * 0.86;
                half3 surface = lerp(half3(0.020, 0.030, 0.048), image * half3(0.94, 0.98, 1.04),
                    _HarborRoadMirrorReady * fresnel);
                half4 result = half4(surface, shape * (0.28 + 0.52 * fresnel));
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
}
