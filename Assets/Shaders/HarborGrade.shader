Shader "Hidden/GirlShooter/HarborGrade"
{
    Properties
    {
        _MainTex ("Source", 2D) = "black" {}
        _HarborGlow ("Bloom", 2D) = "black" {}
        _HarborHaze ("Light scattering", 2D) = "black" {}
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            half3 Highlights(float2 uv)
            {
                half3 value = tex2D(_MainTex, uv).rgb;
                half light = max(value.r, max(value.g, value.b));
                return value * smoothstep(0.76, 1.53, light);
            }

            half4 Frag(v2f_img i) : SV_Target
            {
                float2 px = abs(_MainTex_TexelSize.xy) * 4.5;
                half3 total = 2.0 * Highlights(i.uv);
                total += Highlights(i.uv + px);
                total += Highlights(i.uv - px);
                total += Highlights(i.uv + float2(-px.x, px.y));
                total += Highlights(i.uv + float2(px.x, -px.y));
                return half4(total / 6.0, 1.0);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            sampler2D _HarborGlow;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _MainTex_TexelSize;
            float4 _HarborGlow_TexelSize;
            sampler2D _HarborHaze;
            float4 _HarborHaze_TexelSize;
            float _HarborHazeEnabled;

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
                    float4 sample = tex2D(_HarborHaze, baseUv + float2(x, y) * _HarborHaze_TexelSize.xy);
                    float weight = lerp(1.0 - blend.x, blend.x, x) * lerp(1.0 - blend.y, blend.y, y);
                    weight *= exp(-abs(sample.a * 70.0 - depth) * 1.8);
                    total += weight;
                    scatter += sample.rgb * weight;
                }
                // With no matching depth, suppress the low-resolution sample at the edge.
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
                // In perspective projection the inverse depth changes linearly across a flat surface.
                float localPlane = (2.0 * a * b) / max(0.01, a + b);
                float nearSide = abs(min(a, b) - center);
                float farSide = abs(max(a, b) - center);
                if (nearSide > 0.82 || farSide > 1.45) return 0.0;
                return smoothstep(0.021, 0.17, center - localPlane);
            }

            half4 Frag(v2f_img i) : SV_Target
            {
                float2 depthUv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0.0) depthUv.y = 1.0 - depthUv.y;
                #endif
                float center = Depth(depthUv);
                float2 texel = abs(_MainTex_TexelSize.xy);
                float2 radius = texel * min(21.0, 95.0 / max(1.0, center));
                float ao = Concavity(depthUv, float2(radius.x, 0.0), center)
                         + Concavity(depthUv, float2(0.0, radius.y), center)
                         + Concavity(depthUv, radius * 0.72, center)
                         + Concavity(depthUv, float2(-radius.x, radius.y) * 0.72, center);
                half3 value = tex2D(_MainTex, i.uv).rgb * (1.0 - ao * 0.037);
                float2 g = _HarborGlow_TexelSize.xy * 2.1;
                half3 bloom = tex2D(_HarborGlow, i.uv).rgb * 0.22
                            + tex2D(_HarborGlow, i.uv + float2(g.x, 0)).rgb * 0.16
                            + tex2D(_HarborGlow, i.uv - float2(g.x, 0)).rgb * 0.16
                            + tex2D(_HarborGlow, i.uv + float2(0, g.y)).rgb * 0.16
                            + tex2D(_HarborGlow, i.uv - float2(0, g.y)).rgb * 0.16
                            + tex2D(_HarborGlow, i.uv + g * 1.66).rgb * 0.07
                            + tex2D(_HarborGlow, i.uv - g * 1.66).rgb * 0.07;
                value += bloom * 0.25;
                if (_HarborHazeEnabled > 0.5) value += Haze(i.uv, min(center, 70.0)) * .57;
                half luma = dot(value, half3(.2126,.7152,.0722));
                half3 balance = lerp(half3(.96,1.013,1.036), half3(1.026,1.006,.982),
                    smoothstep(.09,.64,luma));
                value *= balance;
                // Compress bright pools with a shared luminance curve so warm fixtures keep their hue.
                half peak = max(value.r,max(value.g,value.b));
                half rolloff = .57 + .37 * (1.0-exp(-max(0.0,peak-.57)*2.17));
                value *= peak > .57 ? rolloff / peak : 1.0;
                value *= lerp(1.13,1.016,smoothstep(.045,.64,luma));
                value += half3(.009,.014,.022) * (1.0 - smoothstep(.025,.26,luma));
                float2 vignette = i.uv * 2.0 - 1.0;
                value *= 1.0 - saturate(dot(vignette, vignette) * .4) * .076;
                float grain = frac(52.9829189 * frac(dot(floor(i.uv * _MainTex_TexelSize.zw), float2(0.06711056, 0.00583715))));
                value = max(0.0, value + (grain - 0.5) * .0065);
                return half4(value, 1.0);
            }
            ENDCG
        }
    }
}
