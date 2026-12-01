Shader "GirlShooter/AnimeCel"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Lit Color", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Color", Color) = (0.55, 0.58, 0.72, 1)
        _MidColor ("Mid Tone", Color) = (0.82, 0.84, 0.9, 1)
        _ShadeThreshold ("Shade Threshold", Range(-0.2, 0.8)) = 0.05
        _MidThreshold ("Mid Threshold", Range(-0.2, 0.8)) = 0.45
        _ShadeSoft ("Shade Softness", Range(0.001, 0.45)) = 0.12
        _RimColor ("Rim Color", Color) = (0.75, 0.88, 1, 0.45)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3.5
        _Specular ("Specular", Range(0, 1)) = 0.28
        _SpecPower ("Spec Power", Range(2, 128)) = 42
        _OutlineColor ("Outline Color", Color) = (0.12, 0.1, 0.14, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.04)) = 0.0028
        _Saturation ("Saturation", Range(0.5, 1.8)) = 1.12
        _Brightness ("Brightness", Range(0.6, 1.6)) = 1.02
        _Occlusion ("Soft AO", Range(0, 1)) = 0.22
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode" = "Always" }
            Cull Front
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _OutlineWidth;
            fixed4 _OutlineColor;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert(appdata v)
            {
                v2f o;
                float3 norm = normalize(v.normal);
                float4 pos = v.vertex;
                float dist = length(UnityObjectToViewPos(pos));
                // thinner, distance-stable outline (less "ink comic", more soft anime-3D)
                float w = _OutlineWidth * (0.7 + dist * 0.028);
                pos.xyz += norm * w;
                o.pos = UnityObjectToClipPos(pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return _OutlineColor; }
            ENDCG
        }

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode" = "ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _ShadeColor;
            fixed4 _MidColor;
            half _ShadeThreshold;
            half _MidThreshold;
            half _ShadeSoft;
            fixed4 _RimColor;
            half _RimPower;
            half _Specular;
            half _SpecPower;
            half _Saturation;
            half _Brightness;
            half _Occlusion;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                SHADOW_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed3 SatBright(fixed3 c, half sat, half bri)
            {
                half g = dot(c, half3(0.299, 0.587, 0.114));
                c = lerp(half3(g, g, g), c, sat);
                return c * bri;
            }

            half Band(half ndl, half thr, half soft)
            {
                return smoothstep(thr - soft, thr + soft, ndl);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv) * _Color;
                float3 N = normalize(i.worldNormal);
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 H = normalize(L + V);
                half ndlRaw = dot(N, L);
                half ndl = ndlRaw * 0.5 + 0.5; // half-lambert for softer 3D volume
                half atten = SHADOW_ATTENUATION(i);

                half soft = max(_ShadeSoft, 0.001);
                // softer hybrid: cel mid-band + continuous half-lambert blend
                half litMask = Band(ndlRaw, _MidThreshold, soft);
                half midMask = Band(ndlRaw, _ShadeThreshold, soft * 1.35);
                half wrap = saturate(ndl);

                fixed3 deep = tex.rgb * _ShadeColor.rgb;
                fixed3 mid = tex.rgb * _MidColor.rgb;
                fixed3 lit = tex.rgb;
                fixed3 cel = lerp(deep, mid, midMask);
                cel = lerp(cel, lit, litMask);
                // mix a little continuous lighting for 3D volume
                fixed3 softLit = lerp(deep, lit, wrap);
                fixed3 col = lerp(cel, softLit, 0.42);

                // soft occlusion toward underside
                half ao = saturate(N.y * 0.5 + 0.5);
                col *= lerp(1.0 - _Occlusion, 1.0, ao);

                fixed3 shadowCol = deep * fixed3(0.9, 0.92, 1.04);
                col = lerp(shadowCol, col, saturate(atten * 0.85 + 0.15));

                // soft specular (hair/fabric sheen)
                half spec = pow(saturate(dot(N, H)), _SpecPower) * _Specular * saturate(litMask + 0.35) * atten;
                col += spec * _LightColor0.rgb;

                half fres = 1.0 - saturate(dot(N, V));
                half rim = pow(fres, _RimPower) * (0.25 + 0.75 * (1.0 - litMask));
                col += rim * _RimColor.rgb * _RimColor.a;

                // more ambient fill for readable 3D form
                col += ShadeSH9(half4(N, 1)) * 0.16 * tex.rgb;
                col *= _LightColor0.rgb * 0.82 + 0.18;
                col = SatBright(col, _Saturation, _Brightness);
                col = col / (1.0 + max(col - 1.0, 0) * 0.55);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
