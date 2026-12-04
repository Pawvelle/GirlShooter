Shader "GirlShooter/AnimeHero"
{
    Properties
    {
        [Enum(Face,0,Hair,1,ClothOrMetal,2)] _Mode ("Shading Mode", Float) = 2
        _MainTex ("Albedo (RGBA)", 2D) = "white" {}
        [NoScaleOffset] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 0.5
        _Color ("Base Tint", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shadow Tint", Color) = (0.36, 0.34, 0.54, 1)
        _MidColor ("Midtone Tint", Color) = (0.78, 0.78, 0.90, 1)
        _SSSColor ("Skin Terminator SSS", Color) = (0.95, 0.42, 0.38, 1)
        _ShadeThreshold ("Shade Threshold", Range(-0.5, 0.8)) = 0.04
        _ShadeSoftness ("Shade Softness", Range(0.01, 0.5)) = 0.09
        _Metallic ("Metallic", Range(0, 1)) = 0.0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
        _SpecularColor ("Specular Color", Color) = (0.85, 0.92, 1.0, 1)
        _AngelRingPower ("Hair Angel Ring Sharpness", Range(2, 64)) = 18.0
        _AngelRingOffset ("Hair Angel Ring Shift", Range(-0.6, 0.6)) = 0.14
        _RimColor ("Rim Color", Color) = (0.35, 0.88, 1.0, 1)
        _RimPower ("Rim Power", Range(1.0, 10.0)) = 4.2
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.65
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionStrength ("Emission Strength", Range(0, 5)) = 0.0
        _OutlineColor ("Outline Color", Color) = (0.10, 0.08, 0.16, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.01)) = 0.0016
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.35
        [Enum(UnityEngine.Rendering.CullMode)] _CullMode ("Cull Mode", Float) = 2
        _HitFlash ("Hit Flash", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }

        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode"="Always" }
            Cull Front
            ZWrite On

            CGPROGRAM
            #pragma vertex VertOutline
            #pragma fragment FragOutline
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _OutlineColor;
            float _OutlineWidth;
            float _Cutoff;

            struct AppData
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings VertOutline(AppData v)
            {
                Varyings o;
                float dist = length(UnityObjectToViewPos(v.vertex));
                float width = _OutlineWidth * clamp(0.65 + dist * 0.18, 0.5, 1.8);
                float4 extruded = v.vertex;
                extruded.xyz += normalize(v.normal) * width;
                o.pos = UnityObjectToClipPos(extruded);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 FragOutline(Varyings i) : SV_Target
            {
                if (_OutlineWidth <= 0.00001) discard;
                fixed a = tex2D(_MainTex, i.uv).a;
                clip(a - _Cutoff);
                return _OutlineColor;
            }
            ENDCG
        }

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            Cull [_CullMode]
            ZWrite On

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex VertBase
            #pragma fragment FragBase
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "UnityStandardUtils.cginc"

            sampler2D _MainTex, _BumpMap;
            float4 _MainTex_ST;
            float _Mode, _BumpScale, _ShadeThreshold, _ShadeSoftness;
            float _Metallic, _Smoothness, _AngelRingPower, _AngelRingOffset;
            float _RimPower, _RimStrength, _EmissionStrength, _Cutoff, _HitFlash;
            fixed4 _Color, _ShadeColor, _MidColor, _SSSColor, _SpecularColor, _RimColor, _EmissionColor;

            struct AppData
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 tSpace0 : TEXCOORD2;
                float3 tSpace1 : TEXCOORD3;
                float3 tSpace2 : TEXCOORD4;
                SHADOW_COORDS(5)
                UNITY_FOG_COORDS(6)
            };

            Varyings VertBase(AppData v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wNormal = UnityObjectToWorldNormal(v.normal);
                float3 wTangent = UnityObjectToWorldDir(v.tangent.xyz);
                float3 wBinormal = cross(wNormal, wTangent) * v.tangent.w * unity_WorldTransformParams.w;
                o.tSpace0 = float3(wTangent.x, wBinormal.x, wNormal.x);
                o.tSpace1 = float3(wTangent.y, wBinormal.y, wNormal.y);
                o.tSpace2 = float3(wTangent.z, wBinormal.z, wNormal.z);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 FragBase(Varyings i, fixed facing : VFACE) : SV_Target
            {
                fixed4 albedoTex = tex2D(_MainTex, i.uv) * _Color;
                clip(albedoTex.a - _Cutoff);

                half3 tNormal = UnpackScaleNormal(tex2D(_BumpMap, i.uv), _BumpScale);
                half3 worldN = normalize(half3(
                    dot(i.tSpace0, tNormal),
                    dot(i.tSpace1, tNormal),
                    dot(i.tSpace2, tNormal)
                ));
                if (facing < 0) worldN = -worldN;

                // Face mode: soften cheek/nose polygon shadows for clean anime portrait clarity
                if (_Mode < 0.5)
                {
                    half3 softN = normalize(half3(worldN.x * 0.78, worldN.y * 0.35 + 0.12, worldN.z * 0.85));
                    worldN = normalize(lerp(worldN, softN, 0.55));
                }

                half3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                half3 L = normalize(_WorldSpaceLightPos0.xyz);
                half3 H = normalize(L + V);
                half atten = SHADOW_ATTENUATION(i);

                half ndl = dot(worldN, L);
                half soft = max(0.01, _ShadeSoftness);
                half litRamp = smoothstep(_ShadeThreshold - soft, _ShadeThreshold + soft, ndl);
                half midRamp = smoothstep(_ShadeThreshold - soft * 2.5 - 0.14, _ShadeThreshold + 0.02, ndl);
                half shadowVis = lerp(0.24, 1.0, atten);
                half finalLit = litRamp * shadowVis;

                half3 baseCol = albedoTex.rgb;
                half3 cel;
                if (_Mode >= 1.5)
                {
                    // Grounded semi-realistic PBR-anime shading for tactical cloth, leather, and metal
                    half wrapLit = smoothstep(-0.18, 0.55, ndl) * shadowVis;
                    cel = lerp(baseCol * _ShadeColor.rgb, baseCol, wrapLit);
                }
                else
                {
                    half3 shadowTint = baseCol * _ShadeColor.rgb;
                    half3 midTint = baseCol * _MidColor.rgb;
                    cel = lerp(shadowTint, midTint, midRamp);
                    cel = lerp(cel, baseCol, finalLit);

                    // Warm anime skin terminator SSS band on Face & Skin
                    if (_Mode < 0.5)
                    {
                        half sssBand = exp(-pow((ndl - _ShadeThreshold) * 5.5, 2.0)) * 0.24;
                        cel += baseCol * _SSSColor.rgb * sssBand;
                    }
                }

                // Natural night ambient SH (no artificial cyan shadow wash)
                half3 sh = clamp(ShadeSH9(half4(worldN, 1.0)), half3(0.06, 0.06, 0.08), half3(0.35, 0.36, 0.40));
                half keyLuma = dot(_LightColor0.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 lightCol = clamp(lerp(keyLuma.xxx, _LightColor0.rgb, 0.42), 0.22, 1.0);
                half3 litColor = baseCol * sh * .79 + cel * lightCol * (.22 + .80 * finalLit);

                // Specular: Hair Angel-Ring vs Cloth/Leather/Metal Fresnel+GGX-style lobe
                if (_Mode > 0.5 && _Mode < 1.5)
                {
                    half3 tangentUp = normalize(half3(i.tSpace0.y, i.tSpace1.y, i.tSpace2.y));
                    half shift = sin(i.uv.x * 42.0) * 0.07 + _AngelRingOffset;
                    half3 shiftedH = normalize(H + tangentUp * shift);
                    half ndhHair = saturate(dot(worldN, shiftedH));
                    half ringMain = pow(ndhHair, _AngelRingPower) * 0.34;
                    half ringSec = pow(saturate(dot(worldN, normalize(H - tangentUp * 0.12))), _AngelRingPower * 2.4) * 0.16;
                    litColor += (ringMain + ringSec) * _SpecularColor.rgb * (0.35 + 0.55 * finalLit);
                }
                else if (_Mode >= 1.5)
                {
                    half ndv = saturate(dot(worldN, V));
                    half ndh = saturate(dot(worldN, H));
                    half specPow = exp2(9.5 * _Smoothness + 1.5);
                    half fresSpec = lerp(0.04, 1.0, pow(1.0 - ndv, 5.0));
                    half spec = pow(ndh, specPow) * (_Smoothness * 0.58 + 0.09) * lerp(0.45, 1.0, fresSpec);
                    half sheen = pow(1.0 - ndv, 3.2) * (1.0 - _Metallic) * 0.045;
                    half3 specTint = lerp(_SpecularColor.rgb * 0.40, baseCol, _Metallic);
                    litColor = lerp(litColor, litColor * 0.34, _Metallic * 0.62)
                        + spec * specTint * lightCol * (0.30 + 0.70 * shadowVis)
                        + sheen * _RimColor.rgb * (0.35 + 0.65 * shadowVis);
                }

                // Stylized anime Fresnel rim light
                half fres = pow(1.0 - saturate(dot(worldN, V)), _RimPower);
                half rimMask = .16 + .52 * saturate(ndl + .18) * atten;
                litColor += fres * _RimStrength * rimMask * _RimColor.rgb;

                // Emissive tech lines + combat hit flash
                litColor += _EmissionColor.rgb * _EmissionStrength;
                litColor += half3(.85,.30,.17) * _HitFlash * (.045 + .38 * fres);

                half4 result = half4(litColor, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }

        Pass
        {
            Name "FORWARD_DELTA"
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            Cull [_CullMode]

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex VertAdd
            #pragma fragment FragAdd
            #pragma multi_compile_fwdadd_fullshadows
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            #include "UnityStandardUtils.cginc"

            sampler2D _MainTex, _BumpMap;
            float4 _MainTex_ST;
            float _Mode, _BumpScale, _Smoothness, _Metallic, _Cutoff;
            fixed4 _Color, _SpecularColor;

            struct AppData
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 tSpace0 : TEXCOORD2;
                float3 tSpace1 : TEXCOORD3;
                float3 tSpace2 : TEXCOORD4;
                LIGHTING_COORDS(5, 6)
            };

            Varyings VertAdd(AppData v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wNormal = UnityObjectToWorldNormal(v.normal);
                float3 wTangent = UnityObjectToWorldDir(v.tangent.xyz);
                float3 wBinormal = cross(wNormal, wTangent) * v.tangent.w * unity_WorldTransformParams.w;
                o.tSpace0 = float3(wTangent.x, wBinormal.x, wNormal.x);
                o.tSpace1 = float3(wTangent.y, wBinormal.y, wNormal.y);
                o.tSpace2 = float3(wTangent.z, wBinormal.z, wNormal.z);
                TRANSFER_VERTEX_TO_FRAGMENT(o);
                return o;
            }

            half4 FragAdd(Varyings i, fixed facing : VFACE) : SV_Target
            {
                fixed4 albedoTex = tex2D(_MainTex, i.uv) * _Color;
                clip(albedoTex.a - _Cutoff);

                half3 tNormal = UnpackScaleNormal(tex2D(_BumpMap, i.uv), _BumpScale);
                half3 worldN = normalize(half3(
                    dot(i.tSpace0, tNormal),
                    dot(i.tSpace1, tNormal),
                    dot(i.tSpace2, tNormal)
                ));
                if (facing < 0) worldN = -worldN;

                half3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                half3 L = normalize(UnityWorldSpaceLightDir(i.worldPos));
                half3 H = normalize(L + V);
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);

                half ndl = dot(worldN, L);
                half cel = smoothstep(-0.15, 0.38, ndl);
                half3 diff = albedoTex.rgb * (cel * atten * 0.32);

                half specPow = exp2(9.0 * _Smoothness + 1.0);
                half spec = pow(saturate(dot(worldN, H)), specPow) * _Smoothness * 0.25 * atten;
                half fres = pow(1.0 - saturate(dot(worldN, V)), 3.2) * saturate(ndl * 0.5 + 0.5) * 0.18 * atten;

                half3 localLight = _LightColor0.rgb;
                half localLuma = dot(localLight, half3(0.2126, 0.7152, 0.0722));
                localLight = lerp(localLuma.xxx, localLight, 0.45);
                half3 col = min(half3(0.34, 0.34, 0.34),
                    diff * localLight * 0.65 + (_SpecularColor.rgb * spec + fres) * localLight * 0.75);
                return half4(col, 0.0);
            }
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull [_CullMode]
            ZWrite On

            CGPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Cutoff;

            struct AppData
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
            };

            Varyings VertShadow(AppData v)
            {
                Varyings o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            float4 FragShadow(Varyings i) : SV_Target
            {
                fixed a = tex2D(_MainTex, i.uv).a * _Color.a;
                clip(a - _Cutoff);
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    Fallback "Transparent/Cutout/Diffuse"
}
