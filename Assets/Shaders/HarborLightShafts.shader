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
            float4 _HarborLamps[4];          // xyz: source, w: range
            float4 _HarborLampDirs[4];       // xyz: direction, w: cosine of the outer half angle
            float4 _HarborLampColors[4];     // rgb: scattering colour, w: cosine of the inner half angle
            int _HarborLampCount;
            float3 _HarborRayBase, _HarborRayRight, _HarborRayUp, _HarborViewForward;

            float Noise(float3 p)
            {
                float3 c = cos(p);
                return (c.x * c.y + c.y * c.z + c.z * c.x) * 0.1667 + 0.5;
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
                        float falloff = 1.0 - smoothstep(source.w * 0.55, source.w, range);
                        float intensity = rcp(0.95 + range * range * 0.035);
                        float density = lerp(0.45, 1.0, Noise(world * float3(0.53, 0.97, 0.65) + _Time.y * 0.075));
                        beam += cone * falloff * intensity * density;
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
