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
                const half threshold = 1.45;
                const half knee = 0.26;
                half soft = clamp(br - threshold + knee, 0.0, 2.0 * knee);
                soft = (soft * soft) / (4.0 * knee + 0.0001);
                half weight = max(soft, br - threshold) / max(br, 0.0001);
                return half4(c * max(0.0, weight), 1.0);
            }
            ENDCG
        }

        // Pass 1: compact blur at quarter resolution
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

        // Pass 2: scene-referred contact shading, tone curve and gameplay feedback.
        Pass
        {
            CGPROGRAM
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

            half3 HarborTone(half3 color)
            {
                const half3 weights = half3(0.2126, 0.7152, 0.0722);
                half luminance = dot(color, weights);
                half peak = max(color.r, max(color.g, color.b));
                half shoulder = 1.0 + 0.40 * luminance + 0.24 * peak;
                half saturation = lerp(0.97, 0.84, smoothstep(0.65, 2.25, peak));
                return saturate(lerp(luminance.xxx, color, saturation) / shoulder);
            }

            half3 AfternoonTone(half3 color)
            {
                half peak = max(color.r, max(color.g, color.b));
                half knee = max(0.0, peak - .46);
                half shoulder = .46 + .54 * knee / (.54 + knee);
                half3 compressed = color * lerp(1.0, shoulder / max(.001, peak), step(.46, peak));
                half luma = dot(compressed, half3(.2126,.7152,.0722));
                return lerp(compressed, luma.xxx, lerp(.095,.04,smoothstep(.045,.58,luma)));
            }

            half ReadContact(float2 uv, float center)
            {
                float2 pixel = uv * _HarborContact_TexelSize.zw - .5;
                float2 location = (floor(pixel) + .5) * _HarborContact_TexelSize.xy;
                float2 f = frac(pixel);
                float sum = 0, weight = 0;
                [unroll]
                for (int y=0; y<2; y++)
                {
                    [unroll]
                    for (int x=0; x<2; x++)
                    {
                        float2 data = tex2D(_HarborContact, location + float2(x,y)*_HarborContact_TexelSize.xy).rg;
                        float w = lerp(1-f.x,f.x,x) * lerp(1-f.y,f.y,y);
                        w *= saturate(1.0 - abs(center-data.g) / (.17 + center*.008));
                        sum += data.r*w;
                        weight += w;
                    }
                }
                return sum / max(weight,.009);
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
                    value = tex2D(_MainTex, i.uv).rgb;
                }

                float center = Depth(depthUv);
                if (_UseHarborContact > .5)
                    value *= 1.0 - ReadContact(i.uv, center)*.63;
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
                value += tex2D(_HarborGlow, i.uv).rgb * lerp(.11, .041, _Daylight);
                value = _Daylight > .5 ? AfternoonTone(value) : HarborTone(value);

                float2 vig = i.uv * 2.0 - 1.0;
                float radialDist = dot(vig, vig);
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
        // Pass 3: metric-radius, normal-facing ambient occlusion in half-resolution view space.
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
                // Point-sampled depth belongs to the texel centre. Using the unsnapped
                // ray reconstructs a serrated plane on oblique walls and roads.
                float2 pixel = clamp(floor(uv / texel), 0.0, 1.0 / texel - 1.0);
                float2 sampleUv = (pixel + .5) * texel;
                float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, sampleUv));
                return float3((sampleUv * 2.0 - 1.0) * _ProjectionScale, 1.0) * depth;
            }

            float3 AxisDelta(float2 uv, float2 axis, float2 texel, float3 center)
            {
                float3 positive = SamplePosition(uv + axis, texel) - center;
                float3 negative = center - SamplePosition(uv - axis, texel);
                return abs(positive.z) < abs(negative.z) ? positive : negative;
            }

            half4 Contact(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0) uv.y=1.0-uv.y;
                #endif
                float2 px = abs(_MainTex_TexelSize.xy);
                float3 center = SamplePosition(uv, px);
                float z = center.z;
                if (z > 37.0) return half4(0,z,0,1);
                float3 dx = AxisDelta(uv, float2(px.x * 2.0, 0), px, center);
                float3 dy = AxisDelta(uv, float2(0, px.y * 2.0), px, center);
                float3 n = cross(dy,dx);
                n *= rsqrt(max(1e-14,dot(n,n)));
                float2 radius = .74 / max(.05,2.0*z*_ProjectionScale);
                const float2 offsets[8] = {
                    float2(.38,0), float2(.58,.58), float2(0,.39), float2(-.58,.58),
                    float2(-.38,0), float2(-.58,-.58), float2(0,-.39), float2(.58,-.58)
                };
                float hits = 0;
                [unroll]
                for(int i=0;i<8;i++)
                {
                    float2 tap = uv + offsets[i]*radius;
                    float3 delta = SamplePosition(tap, px) - center;
                    float sq = dot(delta, delta);
                    float above = dot(delta, n);
                    float angle = above * rsqrt(max(sq, 1e-5));
                    hits += saturate((angle - .09) * 2.2) * smoothstep(.012, .034, above)
                          * (1.0 - smoothstep(.058, .50, sq));
                }
                return half4(saturate(hits*.205)*(1.0-smoothstep(16.0,37.0,z)),z,0,1);
            }
            ENDCG
        }
    }
}
