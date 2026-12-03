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
                half knee = max(0.0, peak - .60);
                half shoulder = .60 + .40 * knee / (.40 + knee);
                return color * lerp(1.0, shoulder / max(.001, peak), step(.60, peak));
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
                float2 texel = abs(_MainTex_TexelSize.xy);
                float2 radius = texel * min(19.0, 90.0 / max(1.0, center));
                float ao = Concavity(depthUv, float2(radius.x, 0.0), center)
                         + Concavity(depthUv, float2(0.0, radius.y), center)
                         + Concavity(depthUv, radius * 0.72, center)
                         + Concavity(depthUv, float2(-radius.x, radius.y) * 0.72, center);
                float contactFade = 1.0 - smoothstep(12.0, 31.0, center);
                value *= 1.0 - min(0.29, ao * 0.112) * contactFade;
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
    }
}
