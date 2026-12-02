Shader "Hidden/GirlShooter/HarborGrade"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _HarborGlow ("Bloom", 2D) = "black" {}
        _HarborHaze ("Light scattering", 2D) = "black" {}
        _DashPulse ("Dash Chromatic Pulse", Range(0, 1)) = 0.0
        _DeathWeight ("Death Screen Weight", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // Pass 0: HDR Bloom Prefilter + Soft Knee
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragPrefilter
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            half3 SampleClamp(float2 uv)
            {
                half3 c = tex2D(_MainTex, uv).rgb;
                return min(c, half3(8.0, 8.0, 8.0));
            }

            half4 FragPrefilter(v2f_img i) : SV_Target
            {
                float2 px = _MainTex_TexelSize.xy;
                half3 c = SampleClamp(i.uv) * 0.4
                        + SampleClamp(i.uv + float2(px.x, px.y)) * 0.15
                        + SampleClamp(i.uv + float2(-px.x, px.y)) * 0.15
                        + SampleClamp(i.uv + float2(px.x, -px.y)) * 0.15
                        + SampleClamp(i.uv + float2(-px.x, -px.y)) * 0.15;

                half br = max(c.r, max(c.g, c.b));
                const half threshold = 1.18;
                const half knee = 0.26;
                half soft = clamp(br - threshold + knee, 0.0, 2.0 * knee);
                soft = (soft * soft) / (4.0 * knee + 0.0001);
                half weight = max(soft, br - threshold) / max(br, 0.0001);
                return half4(c * max(0.0, weight), 1.0);
            }
            ENDCG
        }

        // Pass 1: Dual-Kawase Downsample Blur
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragDown
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            half4 FragDown(v2f_img i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * 1.5;
                half3 sum = tex2D(_MainTex, i.uv).rgb * 0.5;
                sum += tex2D(_MainTex, i.uv + float2(d.x, d.y)).rgb * 0.125;
                sum += tex2D(_MainTex, i.uv + float2(-d.x, d.y)).rgb * 0.125;
                sum += tex2D(_MainTex, i.uv + float2(d.x, -d.y)).rgb * 0.125;
                sum += tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb * 0.125;
                return half4(sum, 1.0);
            }
            ENDCG
        }

        // Pass 2: Dual-Kawase Upsample Blur + Detail Merge
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragUp
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _BloomDown;
            float4 _MainTex_TexelSize;

            half4 FragUp(v2f_img i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * 1.25;
                half3 sum = tex2D(_MainTex, i.uv + float2(-d.x * 2.0, 0.0)).rgb * (1.0 / 12.0);
                sum += tex2D(_MainTex, i.uv + float2(-d.x, d.y)).rgb * (2.0 / 12.0);
                sum += tex2D(_MainTex, i.uv + float2(0.0, d.y * 2.0)).rgb * (1.0 / 12.0);
                sum += tex2D(_MainTex, i.uv + float2(d.x, d.y)).rgb * (2.0 / 12.0);
                sum += tex2D(_MainTex, i.uv + float2(d.x * 2.0, 0.0)).rgb * (1.0 / 12.0);
                sum += tex2D(_MainTex, i.uv + float2(d.x, -d.y)).rgb * (2.0 / 12.0);
                sum += tex2D(_MainTex, i.uv + float2(0.0, -d.y * 2.0)).rgb * (1.0 / 12.0);
                sum += tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb * (2.0 / 12.0);
                half3 detail = tex2D(_BloomDown, i.uv).rgb;
                return half4(sum * 0.48 + detail * 0.36, 1.0);
            }
            ENDCG
        }

        // Pass 3: Final ACES Filmic Tone Mapping + AO + Volumetric Shafts + Chromatic Dash Pulse
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragComposite
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _HarborGlow;
            sampler2D _HarborHaze;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _MainTex_TexelSize;
            float4 _HarborHaze_TexelSize;
            float _HarborHazeEnabled;
            float _DashPulse;
            float _DeathWeight;

            half3 ACESFilm(half3 x)
            {
                half a = 2.51;
                half b = 0.03;
                half c = 2.43;
                half d = 0.59;
                half e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            half3 Haze(float2 uv, float depth)
            {
                float2 pos = uv * _HarborHaze_TexelSize.zw - 0.5;
                float2 blend = frac(pos);
                float2 baseUv = (floor(pos) + 0.5) * _HarborHaze_TexelSize.xy;
                float3 scatter = 0.0;
                float total = 0.0;
                [unroll]
                for (int y = 0; y < 2; y++)
                [unroll]
                for (int x = 0; x < 2; x++)
                {
                    float4 s = tex2D(_HarborHaze, baseUv + float2(x, y) * _HarborHaze_TexelSize.xy);
                    float weight = lerp(1.0 - blend.x, blend.x, x) * lerp(1.0 - blend.y, blend.y, y);
                    weight *= exp(-abs(s.a * 70.0 - depth) * 1.8);
                    total += weight;
                    scatter += s.rgb * weight;
                }
                return scatter / max(0.09, total);
            }

            float Depth(float2 uv)
            {
                return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, saturate(uv)));
            }

            float Concavity(float2 uv, float2 span, float center)
            {
                float a = Depth(uv + span);
                float b = Depth(uv - span);
                float localPlane = (2.0 * a * b) / max(0.01, a + b);
                float nearSide = abs(min(a, b) - center);
                float farSide = abs(max(a, b) - center);
                if (nearSide > 0.82 || farSide > 1.45) return 0.0;
                return smoothstep(0.021, 0.17, center - localPlane);
            }

            half4 FragComposite(v2f_img i) : SV_Target
            {
                float2 depthUv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0.0) depthUv.y = 1.0 - depthUv.y;
                #endif

                float2 dir = i.uv - 0.5;
                float radial = dot(dir, dir);
                float caOffset = (_DashPulse * 0.014 + _DeathWeight * 0.009) * radial;
                half3 value;
                if (caOffset > 0.0001)
                {
                    value.r = tex2D(_MainTex, i.uv - dir * caOffset).r;
                    value.g = tex2D(_MainTex, i.uv).g;
                    value.b = tex2D(_MainTex, i.uv + dir * caOffset).b;
                }
                else
                {
                    value = tex2D(_MainTex, i.uv).rgb;
                }

                float center = Depth(depthUv);
                float2 texel = abs(_MainTex_TexelSize.xy);
                float2 radius = texel * min(19.0, 90.0 / max(1.0, center));
                float ao = Concavity(depthUv, float2(radius.x, 0.0), center)
                         + Concavity(depthUv, float2(0.0, radius.y), center)
                         + Concavity(depthUv, radius * 0.72, center)
                         + Concavity(depthUv, float2(-radius.x, radius.y) * 0.72, center);
                value *= (1.0 - ao * 0.068);

                half3 bloom = tex2D(_HarborGlow, i.uv).rgb;
                value += bloom * 0.25;
                if (_HarborHazeEnabled > 0.5) value += Haze(i.uv, min(center, 70.0)) * 0.28;

                // Luminous anime night grading + balanced ACES Filmic Tone Mapping (vibrant, zero wash-out)
                half luma = dot(value, half3(0.2126, 0.7152, 0.0722));
                value *= lerp(half3(0.95, 0.99, 1.06), half3(1.02, 1.00, 0.98), smoothstep(0.08, 0.72, luma));
                value = ACESFilm(value * 1.13);

                half postLuma = dot(value, half3(0.2126, 0.7152, 0.0722));
                value = lerp(half3(postLuma, postLuma, postLuma), value, 1.12);

                // Subtle vignette, death crimson-noir filter & film dither
                float2 vig = i.uv * 2.0 - 1.0;
                float radialDist = dot(vig, vig);
                value *= 1.0 - saturate(radialDist * 0.36) * 0.14;
                if (_DeathWeight > 0.001)
                {
                    half deathLuma = dot(value, half3(0.2126, 0.7152, 0.0722));
                    half3 deathDesat = lerp(value, half3(deathLuma, deathLuma, deathLuma) * half3(0.84, 0.89, 1.00), _DeathWeight * 0.64);
                    float crimsonEdge = smoothstep(0.28, 1.38, radialDist) * _DeathWeight;
                    deathDesat = lerp(deathDesat, half3(0.46, 0.035, 0.055), crimsonEdge * 0.74);
                    deathDesat *= 1.0 - saturate((radialDist - 0.35) * 0.48) * _DeathWeight * 0.42;
                    value = deathDesat;
                }
                float grain = frac(52.9829189 * frac(dot(floor(i.uv * _MainTex_TexelSize.zw), float2(0.06711056, 0.00583715))));
                value = max(0.0, value + (grain - 0.5) * 0.005);
                return half4(value, 1.0);
            }
            ENDCG
        }
    }
}
