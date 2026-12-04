Shader "Hidden/GirlShooter/HarborGrade"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _HarborGlow ("Bloom", 2D) = "black" {}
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
            float _Daylight;

            half3 SampleClamp(float2 uv)
            {
                half3 c = tex2D(_MainTex, uv).rgb;
                return min(c, half3(6.5, 6.5, 6.5));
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
                half threshold = lerp(1.32, 1.15, _Daylight);
                const half knee = 0.34;
                half soft = clamp(br - threshold + knee, 0.0, 2.0 * knee);
                soft = (soft * soft) / (4.0 * knee + 0.0001);
                half weight = max(soft, br - threshold) / max(br, 0.0001);
                return half4(c * max(0.0, weight), 1.0);
            }
            ENDCG
        }

        // Pass 1: 9-tap Tent Blur
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragBlur
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurSpread;

            half4 FragBlur(v2f_img i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * max(1.0, _BlurSpread);
                half3 sum = tex2D(_MainTex, i.uv).rgb * 0.25;
                sum += tex2D(_MainTex, i.uv + float2(d.x, 0.0)).rgb * 0.125;
                sum += tex2D(_MainTex, i.uv + float2(-d.x, 0.0)).rgb * 0.125;
                sum += tex2D(_MainTex, i.uv + float2(0.0, d.y)).rgb * 0.125;
                sum += tex2D(_MainTex, i.uv + float2(0.0, -d.y)).rgb * 0.125;
                sum += tex2D(_MainTex, i.uv + float2(d.x, d.y)).rgb * 0.0625;
                sum += tex2D(_MainTex, i.uv + float2(-d.x, d.y)).rgb * 0.0625;
                sum += tex2D(_MainTex, i.uv + float2(d.x, -d.y)).rgb * 0.0625;
                sum += tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb * 0.0625;
                return half4(sum, 1.0);
            }
            ENDCG
        }

        // Pass 2: ZZZ AAA composite (contact AO, aerial perspective, sun bloom, ACES Filmic, vibrance, micro-sharpen)
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment FragComposite
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _HarborGlow;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _MainTex_TexelSize;
            float _DashPulse;
            float _DeathWeight;
            float _Daylight;
            float _UseHarborContact;
            sampler2D _HarborContact;
            float4 _HarborContact_TexelSize;
            float2 _ProjectionScale;
            float4 _SunDir, _CamForward, _CamRight, _CamUp, _CamPos;
            float _FarClip;

            half3 HarborTone(half3 color)
            {
                const half3 weights = half3(0.2126, 0.7152, 0.0722);
                half luminance = dot(color, weights);
                half peak = max(color.r, max(color.g, color.b));
                half shoulder = 1.0 + 0.40 * luminance + 0.24 * peak;
                half saturation = lerp(0.97, 0.84, smoothstep(0.65, 2.25, peak));
                return saturate(lerp(luminance.xxx, color, saturation) / shoulder);
            }

            half3 ACESFilm(half3 x)
            {
                const half a = 2.51;
                const half b = 0.03;
                const half c = 2.43;
                const half d = 0.59;
                const half e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            half3 ZZZGrade(half3 color)
            {
                // ZZZ split-tone ACES Filmic chiaroscuro: deep cool-blue shadows, warm sunlit highlights
                half3 exposed = color * 0.96;
                half3 graded = ACESFilm(exposed);
                graded = pow(max(graded, 0.0001), 1.04);
                half luma = dot(graded, half3(0.2126, 0.7152, 0.0722));
                half3 splitTint = lerp(half3(0.92, 0.97, 1.06), half3(1.04, 1.00, 0.94), smoothstep(0.12, 0.78, luma));
                graded = saturate(graded * splitTint);
                half maxC = max(graded.r, max(graded.g, graded.b));
                half minC = min(graded.r, min(graded.g, graded.b));
                half vib = 0.08 * (1.0 - (maxC - minC));
                return saturate(lerp(luma.xxx, graded, 1.0 + vib));
            }

            half ReadContact(float2 uv, float center)
            {
                float2 pixel = uv * _HarborContact_TexelSize.zw - 0.5;
                float2 location = (floor(pixel) + 0.5) * _HarborContact_TexelSize.xy;
                float2 f = frac(pixel);
                float sum = 0.0, weight = 0.0;
                [unroll]
                for (int y = 0; y < 2; y++)
                {
                    [unroll]
                    for (int x = 0; x < 2; x++)
                    {
                        float2 data = tex2D(_HarborContact, location + float2(x, y) * _HarborContact_TexelSize.xy).rg;
                        float w = lerp(1.0 - f.x, f.x, x) * lerp(1.0 - f.y, f.y, y);
                        w *= saturate(1.0 - abs(center - data.g) / (0.17 + center * 0.01));
                        sum += data.r * w;
                        weight += w;
                    }
                }
                return sum / max(weight, 0.009);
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
                float sameSurface = (1.0 - smoothstep(0.34, 0.88, nearSide))
                                  * (1.0 - smoothstep(0.75, 1.65, farSide));
                return sameSurface * smoothstep(0.018, 0.19, center - localPlane);
            }

            half4 FragComposite(v2f_img i) : SV_Target
            {
                float2 depthUv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0.0) depthUv.y = 1.0 - depthUv.y;
                #endif

                float2 dir = i.uv - 0.5;
                float radial = dot(dir, dir);
                float caOffset = (_DashPulse * 0.004 + _DeathWeight * 0.003) * radial;
                half3 value;
                if (caOffset > 0.0001)
                {
                    value.r = tex2D(_MainTex, i.uv - dir * caOffset).r;
                    value.g = tex2D(_MainTex, i.uv).g;
                    value.b = tex2D(_MainTex, i.uv + dir * caOffset).b;
                }
                else
                {
                    half3 c0 = tex2D(_MainTex, i.uv).rgb;
                    if (_Daylight > 0.5)
                    {
                        // Contrast-adaptive subtle micro-sharpening in scene linear space
                        float2 px = abs(_MainTex_TexelSize.xy);
                        half3 n1 = tex2D(_MainTex, i.uv + float2(px.x, 0.0)).rgb;
                        half3 n2 = tex2D(_MainTex, i.uv - float2(px.x, 0.0)).rgb;
                        half3 n3 = tex2D(_MainTex, i.uv + float2(0.0, px.y)).rgb;
                        half3 n4 = tex2D(_MainTex, i.uv - float2(0.0, px.y)).rgb;
                        half3 blurAvg = 0.25 * (n1 + n2 + n3 + n4);
                        half3 detail = clamp(c0 - blurAvg, -0.07, 0.07);
                        value = max(0.0, c0 + detail * 0.22);
                    }
                    else
                    {
                        value = c0;
                    }
                }

                float center = Depth(depthUv);

                // Hue-shifted ZZZ contact ambient occlusion (cool slate-blue shadows instead of flat black)
                if (_UseHarborContact > 0.5)
                {
                    half ao = ReadContact(i.uv, center);
                    half3 aoTint = lerp(half3(1.0, 1.0, 1.0), half3(0.32, 0.42, 0.58), ao * 0.62);
                    value *= aoTint;
                }
                else
                {
                    float2 texel = abs(_MainTex_TexelSize.xy);
                    float2 radius = texel * min(19.0, 90.0 / max(1.0, center));
                    float ao = Concavity(depthUv, float2(radius.x, 0.0), center)
                             + Concavity(depthUv, float2(0.0, radius.y), center)
                             + Concavity(depthUv, radius * 0.72, center)
                             + Concavity(depthUv, float2(-radius.x, radius.y) * 0.72, center);
                    float contactFade = 1.0 - smoothstep(12.0, 31.0, center);
                    value *= 1.0 - min(0.29, ao * 0.112) * contactFade;
                }

                // ZZZ Atmospheric depth + height aerial perspective & warm sun in-scattering (keep skybox untouched)
                if (_Daylight > 0.5 && center < _FarClip * 0.94)
                {
                    float2 ndc = depthUv * 2.0 - 1.0;
                    float3 viewRay = float3(ndc * _ProjectionScale, 1.0);
                    float3 worldDir = normalize(_CamRight.xyz * viewRay.x + _CamUp.xyz * viewRay.y + _CamForward.xyz * viewRay.z);
                    float3 worldPos = _CamPos.xyz + worldDir * center;

                    float distFog = 1.0 - exp(-max(0.0, center - 22.0) * 0.0062);
                    float heightAtten = exp(-max(0.0, worldPos.y - 1.5) * 0.025);
                    float fogFactor = saturate(distFog * lerp(0.55, 1.0, heightAtten) * 0.74);

                    float sunAlign = saturate(dot(worldDir, normalize(_SunDir.xyz)));
                    half3 coolHaze = half3(0.56, 0.76, 0.94);
                    half3 warmScatter = half3(1.04, 0.86, 0.68);
                    half3 fogColor = lerp(coolHaze, warmScatter, pow(sunAlign, 4.0) * 0.48);
                    value = lerp(value, fogColor, fogFactor);
                }

                // Multi-stage sunlit halation & glow bloom
                value += tex2D(_HarborGlow, i.uv).rgb * lerp(0.11, 0.16, _Daylight);
                value = _Daylight > 0.5 ? ZZZGrade(value) : HarborTone(value);

                float2 vig = i.uv * 2.0 - 1.0;
                float radialDist = dot(vig, vig);
                if (_Daylight > 0.5)
                    value *= 1.0 - smoothstep(0.65, 1.85, radialDist) * 0.075;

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
                value = max(0.0, value + (grain - 0.5) * 0.002 * (1.0 - _Daylight));
                return half4(value, 1.0);
            }
            ENDCG
        }

        // Pass 3: 12-tap interleaved-gradient-rotated metric-radius view-space SSAO
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment Contact
            #include "UnityCG.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _MainTex_TexelSize;
            float2 _ProjectionScale;

            float3 SamplePosition(float2 uv, float2 texel)
            {
                float2 pixel = clamp(floor(uv / texel), 0.0, 1.0 / texel - 1.0);
                float2 sampleUv = (pixel + 0.5) * texel;
                float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sampleUv));
                return float3((sampleUv * 2.0 - 1.0) * _ProjectionScale, 1.0) * depth;
            }

            float3 AxisDelta(float2 uv, float2 axis, float2 texel, float3 center)
            {
                float3 positive = SamplePosition(uv + axis, texel) - center;
                float3 negative = center - SamplePosition(uv - axis, texel);
                return abs(positive.z) < abs(negative.z) ? positive : negative;
            }

            float IGN(float2 pix)
            {
                return frac(52.9829189 * frac(dot(pix, float2(0.06711056, 0.00583715))));
            }

            half4 Contact(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0.0) uv.y = 1.0 - uv.y;
                #endif
                float2 px = abs(_MainTex_TexelSize.xy);
                float3 center = SamplePosition(uv, px);
                float z = center.z;
                if (z > 46.0) return half4(0.0, z, 0.0, 1.0);

                float3 dx = AxisDelta(uv, float2(px.x * 2.0, 0.0), px, center);
                float3 dy = AxisDelta(uv, float2(0.0, px.y * 2.0), px, center);
                float3 n = cross(dy, dx);
                n *= rsqrt(max(1e-14, dot(n, n)));

                float2 radius = 0.85 / max(0.05, 2.0 * z * _ProjectionScale);
                float angleNoise = IGN(uv * _MainTex_TexelSize.zw) * 6.2831853;
                float sA = sin(angleNoise), cA = cos(angleNoise);
                float2x2 rot = float2x2(cA, -sA, sA, cA);

                const float2 offsets[12] = {
                    float2(0.32, 0.08),  float2(-0.14, 0.34), float2(-0.32, -0.10), float2(0.12, -0.34),
                    float2(0.62, 0.16),  float2(0.36, 0.56),  float2(-0.18, 0.64),  float2(-0.58, 0.32),
                    float2(-0.62, -0.22), float2(-0.30, -0.58), float2(0.24, -0.60), float2(0.58, -0.34)
                };

                float hits = 0.0;
                [unroll]
                for (int i = 0; i < 12; i++)
                {
                    float2 tap = uv + mul(rot, offsets[i]) * radius;
                    float3 delta = SamplePosition(tap, px) - center;
                    float sq = dot(delta, delta);
                    float above = dot(delta, n);
                    float angle = above * rsqrt(max(sq, 1e-5));
                    hits += saturate((angle - 0.08) * 2.15) * smoothstep(0.012, 0.036, above)
                          * (1.0 - smoothstep(0.06, 0.62, sq));
                }
                half ao = saturate(hits * 0.145) * (1.0 - smoothstep(22.0, 46.0, z));
                return half4(ao, z, 0.0, 1.0);
            }
            ENDCG
        }

        // Pass 4: Edge-preserving 3x3 depth-aware bilateral SSAO denoiser
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment FragBilateral
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            half4 FragBilateral(v2f_img i) : SV_Target
            {
                float2 px = abs(_MainTex_TexelSize.xy);
                float2 centerData = tex2D(_MainTex, i.uv).rg;
                float centerZ = centerData.g;
                if (centerZ > 46.0) return half4(0.0, centerZ, 0.0, 1.0);

                float sum = 0.0;
                float weightSum = 0.0;
                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 sampleData = tex2D(_MainTex, i.uv + float2(x, y) * px).rg;
                        float spatial = (x == 0 && y == 0) ? 1.0 : ((x == 0 || y == 0) ? 0.72 : 0.45);
                        float dz = abs(sampleData.g - centerZ);
                        float depthW = exp(-dz / (0.045 + centerZ * 0.015));
                        float w = spatial * depthW;
                        sum += sampleData.r * w;
                        weightSum += w;
                    }
                }
                return half4(sum / max(weightSum, 0.001), centerZ, 0.0, 1.0);
            }
            ENDCG
        }

        // Pass 5: Upsample & combine wide halo (_MainTex) with crisp bloom (_BloomDetail)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragBloomCombine
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _BloomDetail;
            float4 _MainTex_TexelSize;

            half4 FragBloomCombine(v2f_img i) : SV_Target
            {
                float2 d = abs(_MainTex_TexelSize.xy) * 1.25;
                half3 wide = tex2D(_MainTex, i.uv).rgb * 0.25
                           + tex2D(_MainTex, i.uv + float2(d.x, 0.0)).rgb * 0.125
                           + tex2D(_MainTex, i.uv - float2(d.x, 0.0)).rgb * 0.125
                           + tex2D(_MainTex, i.uv + float2(0.0, d.y)).rgb * 0.125
                           + tex2D(_MainTex, i.uv - float2(0.0, d.y)).rgb * 0.125
                           + tex2D(_MainTex, i.uv + float2(d.x, d.y)).rgb * 0.0625
                           + tex2D(_MainTex, i.uv + float2(-d.x, d.y)).rgb * 0.0625
                           + tex2D(_MainTex, i.uv + float2(d.x, -d.y)).rgb * 0.0625
                           + tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb * 0.0625;
                half3 detail = tex2D(_BloomDetail, i.uv).rgb;
                return half4(detail * 0.48 + wide * 0.56, 1.0);
            }
            ENDCG
        }
    }
}
