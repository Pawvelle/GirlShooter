Shader "GirlShooter/Canister Blast"
{
    Properties { _Style ("Layer", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            half _Style;

            struct App
            {
                float4 vertex : POSITION;
                half4 color : COLOR;
                float3 uvAge : TEXCOORD0;
            };

            struct Varying
            {
                float4 clip : SV_POSITION;
                half4 color : COLOR;
                float3 uvAge : TEXCOORD0;
                float4 screen : TEXCOORD1;
                half3 viewLight : TEXCOORD2;
            };

            Varying Vert(App input)
            {
                Varying output;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.screen = ComputeScreenPos(output.clip);
                output.screen.z = -UnityObjectToViewPos(input.vertex).z;
                output.uvAge = input.uvAge;
                output.color = input.color;
                output.viewLight = mul((float3x3)UNITY_MATRIX_V, normalize(_WorldSpaceLightPos0.xyz));
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(.3183,.3679));
                p += dot(p,p+19.17);
                return frac(p.x*p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f*f*(3.0-2.0*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }

            half4 Frag(Varying input) : SV_Target
            {
                float2 q = input.uvAge.xy * 2.0 - 1.0;
                half age = saturate(input.uvAge.z);
                float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(input.screen)));
                half intersection = smoothstep(.0, _Style < 2.5 ? .36 : .13, depth - input.screen.z);
                half radius = length(q);
                half alpha;
                half3 color;
                if (_Style > 4.5)
                {
                    half uneven = radius - Noise(q*3.92 + age)*.14;
                    alpha = (1.0-smoothstep(.36,.93,uneven)) * (1.0-smoothstep(.22,1.0,age));
                    color = lerp(half3(1.9,.43,.035),half3(8.0,6.5,3.9),1.0-smoothstep(.26,.77,uneven));
                }
                else if (_Style > 3.5)
                {
                    alpha = smoothstep(.69,.83,radius) * (1.0-smoothstep(.87,1.0,radius));
                    alpha *= (.55+.45*Noise(q*11.0)) * (1.0-age)* (1.0-age);
                    color = half3(.68,.44,.25);
                }
                else if (_Style > 2.5)
                {
                    alpha = (1.0-smoothstep(.08,.77,abs(q.x))) * (1.0-smoothstep(.45,1.0,abs(q.y)));
                    alpha *= 1.0-smoothstep(.42,1.0,age);
                    color = lerp(half3(3.1,1.58,.39), half3(1.21,.19,.022), age);
                }
                else
                {
                    float2 flow = q * 2.5 + float2(age*.57, -age*.89);
                    half lobes = Noise(flow)*.63 + Noise(flow*2.18+13.3)*.24 + Noise(flow*4.29-5.4)*.13;
                    half volume = 1.0 - radius + (lobes-.5)*.53;
                    half3 n = normalize(float3(q.x,q.y,sqrt(saturate(1.0-dot(q,q)))));
                    half light = saturate(dot(n,input.viewLight)*.54+.46);
                    if (_Style < .5)
                    {
                        half hot = saturate((volume-.21)*1.62 + (lobes-.38)*1.31 - age*.82);
                        color = lerp(half3(.76,.074,.009),half3(5.3,3.39,1.01),hot*hot);
                        color += half3(.41,.10,.012) * light;
                        alpha = smoothstep(.02,.24,volume) * (1.0-smoothstep(.48,1.0,age));
                    }
                    else
                    {
                        half dust = step(1.5,_Style);
                        half3 shadow = lerp(half3(.037,.041,.047), half3(.25,.21,.16), dust);
                        half3 sun = lerp(half3(.31,.29,.25),half3(.57,.47,.34),dust);
                        color = lerp(shadow,sun,saturate(light*.74 + lobes*.34));
                        half fade = smoothstep(0.0,.17,age) * (1.0-smoothstep(.35,1.0,age));
                        alpha = smoothstep(.02,.43,volume) * fade * lerp(.84,.54,dust);
                    }
                }
                alpha *= intersection * input.color.a;
                return half4(color * alpha,alpha);
            }
            ENDCG
        }
    }
}
