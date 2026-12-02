Shader "Hidden/GirlShooter/HarborLightShafts"
{
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _MainTex_TexelSize;
            float4 _HarborLamps[6];          // xyz: source, w: range
            float4 _HarborLampDirs[6];       // xyz: direction, w: cosine of the outer half angle
            float4 _HarborLampColors[6];     // rgb: scattering colour, w: cosine of the inner half angle
            int _HarborLampCount;
            UNITY_DECLARE_TEX2DARRAY(_HarborShadowMap);
            float _HarborShadowEnabled;
            float4x4 _HarborShadowMatrix[6];
            float _HarborShadowSlice[6];

            float3 _HarborRayBase, _HarborRayRight, _HarborRayUp, _HarborViewForward;

            float Noise(float3 p)
            {
                float3 c = cos(p);
                return (c.x * c.y + c.y * c.z + c.z * c.x) * 0.1667 + 0.5;
            }

            float Visibility(int index, float3 world, float along, float range)
            {
                if (_HarborShadowEnabled < .5) return 1.0;
                float4 p = mul(_HarborShadowMatrix[index], float4(world, 1.0));
                float2 uv = p.xy / max(.01, p.w) * .5 + .5;
                if (any(uv < 0.0) || any(uv > 1.0)) return 1.0;
                float layer = _HarborShadowSlice[index];
                float spread = lerp(.0034, .0095, smoothstep(2.0, 9.6, along));
                float a = UNITY_SAMPLE_TEX2DARRAY_LOD(_HarborShadowMap, float3(uv + float2(spread, spread), layer), 0).r;
                float b = UNITY_SAMPLE_TEX2DARRAY_LOD(_HarborShadowMap, float3(uv - float2(spread, spread), layer), 0).r;
                float c = UNITY_SAMPLE_TEX2DARRAY_LOD(_HarborShadowMap, float3(uv + float2(-spread,spread), layer), 0).r;
                float d = UNITY_SAMPLE_TEX2DARRAY_LOD(_HarborShadowMap, float3(uv + float2(spread,-spread), layer), 0).r;
                float depth = (along - .084) / range;
                return lerp(.13, 1.0, dot(smoothstep(depth - .022, depth + .007,float4(a,b,c,d)), float4(.25,.25,.25,.25)));
            }

            half4 Frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                #if UNITY_UV_STARTS_AT_TOP
                if (_MainTex_TexelSize.y < 0.0) uv.y = 1.0 - uv.y;
                #endif
                float eyeDepth = min(LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv)), 70.0);
                float3 ray = normalize(_HarborRayBase + i.uv.x * _HarborRayRight + i.uv.y * _HarborRayUp);
                float distance = eyeDepth / max(0.12, dot(ray, _HarborViewForward));
                float3 accumulated = 0.0;

                [loop]
                for (int lamp = 0; lamp < _HarborLampCount; lamp++)
                {
                    float4 source = _HarborLamps[lamp];
                    float4 direction = _HarborLampDirs[lamp];
                    float4 color = _HarborLampColors[lamp];
                    float3 center = source.xyz + direction.xyz * (source.w * 0.58);
                    float radius = source.w * 0.69;
                    float3 delta = _WorldSpaceCameraPos.xyz - center;
                    float projected = dot(ray, delta);
                    float determinant = projected * projected - dot(delta, delta) + radius * radius;
                    if (determinant <= 0.0) continue;
                    float root = sqrt(determinant);
                    float enter = max(0.0, -projected - root);
                    float leave = min(distance, -projected + root);
                    if (leave <= enter) continue;

                    const int samples = 26;
                    float stride = (leave - enter) / samples;
                    float beam = 0.0;
                    [loop]
                    for (int sample = 0; sample < samples; sample++)
                    {
                        float t = enter + (sample + 0.5) * stride;
                        float3 world = _WorldSpaceCameraPos.xyz + ray * t;
                        float3 fromLight = world - source.xyz;
                        float along = dot(fromLight, direction.xyz);
                        float range = length(fromLight);
                        float cone = smoothstep(direction.w, color.w, along / max(0.04, range));
                        if (cone < .002) continue;
                        float falloff = 1.0 - smoothstep(source.w * 0.55, source.w, range);
                        float intensity = rcp(0.95 + range * range * 0.035);
                        float density = lerp(0.45, 1.0, Noise(world * float3(0.53, 0.97, 0.65) + _Time.y * 0.075));
                        beam += cone * falloff * intensity * density * Visibility(lamp, world, along, source.w);
                    }
                    accumulated += color.rgb * (beam * stride);
                }
                float peak = max(accumulated.r, max(accumulated.g, accumulated.b));
                // Preserve the far silhouettes when multiple spotlight cones overlap.
                accumulated /= 1.0 + 0.62 * peak;
                return half4(accumulated, eyeDepth * (1.0 / 70.0));
            }
            ENDCG
        }
    }
}
