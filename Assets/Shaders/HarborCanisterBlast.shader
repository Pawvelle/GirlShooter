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
                if (_Style > 6.5)
                {
                    half taper = lerp(.17,.65,saturate(q.y*.5+.5));
                    alpha = (1.0-smoothstep(taper*.35,taper,abs(q.x)))
                          * (1.0-smoothstep(.37,.98,abs(q.y)))
                          * (1.0-smoothstep(.12,1.0,age));
                    color = lerp(half3(2.4,.51,.047),half3(7.2,4.9,2.04),1.0-age);
                }
                else if (_Style > 4.5)
                {
                    // Coordinate-aligned wedges turn the ignition into a short, legible flash.
                    half ray = max(abs(q.x), abs(q.y)) - min(abs(q.x),abs(q.y))*2.35;
                    half diagonal = abs(q.x+q.y)*.48 - abs(q.x-q.y)*1.63;
                    half points = max(ray, diagonal*.72);
                    half edge = .29 + max(0.0, points)*.80 + (Noise(q*8.2)-.5)*.10;
                    alpha = (1.0-smoothstep(edge-.06,edge+.02,radius))
                          * (1.0-smoothstep(.11,1.0,age));
                    color = lerp(half3(2.5,.52,.031),half3(9.0,7.8,4.7),1.0-smoothstep(.11,.55,radius));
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
                    // Roll the hot core through the rim as it expands, then cool into pockets of soot.
                    float twist = (.82 - radius) * (.34 + age * 1.40);
                    float s, c;
                    sincos(twist, s, c);
                    float2 flow = float2(c*q.x - s*q.y, s*q.x + c*q.y) * 2.5 + float2(age*.57, -age*.89);
                    half lobes = Noise(flow)*.63 + Noise(flow*2.18+13.3)*.24 + Noise(flow*4.29-5.4)*.13;
                    half volume = .92 - radius + (lobes-.48)*.93;
                    half3 n = normalize(float3(q.x + (lobes-.5)*.45,q.y,sqrt(saturate(1.0-dot(q,q)))));
                    half light = saturate(dot(n,input.viewLight)*.63+.33);
                    if (_Style < .5)
                    {
                        half hot = (volume-.21)*1.30 + (lobes-.38)*1.52 - age*.77;
                        half3 orange = lerp(half3(.42,.035,.010),half3(3.0,.54,.044),smoothstep(.01,.33,hot));
                        half seam = smoothstep(.41,.67,lobes) * smoothstep(.16,.54,age);
                        color = lerp(orange,half3(6.1,3.8,1.27),smoothstep(.39,.72,hot));
                        color = lerp(color,half3(.20,.057,.031),seam*.83);
                        alpha = smoothstep(.02,.19,volume) * (1.0-smoothstep(.39,1.0,age));
                    }
                    else
                    {
                        half dust = step(1.5,_Style);
                        half3 shadow = lerp(half3(.025,.028,.034), half3(.25,.21,.16), dust);
                        half3 sun = lerp(half3(.34,.33,.30),half3(.57,.47,.34),dust);
                        color = lerp(shadow,sun,saturate(light*.74 + lobes*.34));
                        half glow = (1.0 - dust) * (1.0 - smoothstep(.07,.32,age))
                                  * smoothstep(.37,.68,lobes) * smoothstep(.10,.52,volume);
                        color += half3(1.02,.27,.046) * glow;
                        half fade = smoothstep(0.0,.17,age) * (1.0-smoothstep(.35,1.0,age));
                        alpha = smoothstep(.04,.37,volume) * fade * lerp(.84,.54,dust);
                    }
                }
                alpha *= intersection * input.color.a;
                return half4(color * alpha,alpha);
            }
            ENDCG
        }
    }
}
