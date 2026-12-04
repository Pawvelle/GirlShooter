Shader "GirlShooter/AnimeHero"
{
    Properties
    {
        [Enum(Face,0,Hair,1,ClothOrMetal,2,BodySkin,3)] _Mode ("Shading Mode", Float) = 2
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
        [NoScaleOffset] _FaceSDFTex ("Face SDF Map", 2D) = "gray" {}
        [NoScaleOffset] _RampTex ("Toon Ramp LUT", 2D) = "white" {}
        [NoScaleOffset] _LightMap ("LightMap (R=AO G=Spec B=Metal A=Ramp)", 2D) = "white" {}
        _UseFaceSDF ("Use Face SDF", Float) = 0.0
        _UseRampMap ("Use Toon Ramp", Float) = 0.0
        _UseLightMap ("Use LightMap", Float) = 0.0
        _UseVertexAO ("Use Vertex AO", Float) = 0.0
        _HeadForward ("Head Forward", Vector) = (0, 0, 1, 0)
        _HeadRight ("Head Right", Vector) = (1, 0, 0, 0)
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
            fixed4 _Color;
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
                fixed4 albedoSample = tex2D(_MainTex, i.uv) * _Color;
                clip(albedoSample.a - _Cutoff);
                half3 ink = _OutlineColor.rgb * lerp(half3(1.0, 1.0, 1.0), albedoSample.rgb, 0.55);
                return fixed4(ink, 1.0);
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

            sampler2D _MainTex, _BumpMap, _FaceSDFTex, _RampTex, _LightMap;
            float4 _MainTex_ST;
            float _Mode, _BumpScale, _ShadeThreshold, _ShadeSoftness;
            float _Metallic, _Smoothness, _AngelRingPower, _AngelRingOffset;
            float _RimPower, _RimStrength, _EmissionStrength, _Cutoff, _HitFlash;
            float _UseFaceSDF, _UseRampMap, _UseLightMap, _UseVertexAO;
            float4 _HeadForward, _HeadRight;
            fixed4 _Color, _ShadeColor, _MidColor, _SSSColor, _SpecularColor, _RimColor, _EmissionColor;

            struct AppData
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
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
                half ao : TEXCOORD7;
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
                o.ao = v.color.r;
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

                bool isFace = _Mode < 0.5;
                bool isHair = _Mode >= 0.5 && _Mode < 1.5;
                bool isCloth = _Mode >= 1.5 && _Mode < 2.5;
                bool isBodySkin = _Mode >= 2.5;

                // Face mode: soften cheek/nose polygon shadows for clean anime portrait clarity
                if (isFace)
                {
                    half3 softN = normalize(half3(worldN.x * 0.78, worldN.y * 0.35 + 0.12, worldN.z * 0.85));
                    worldN = normalize(lerp(worldN, softN, 0.55));
                }

                half3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                half3 L = normalize(_WorldSpaceLightPos0.xyz);
                half3 H = normalize(L + V);
                half atten = SHADOW_ATTENUATION(i);

                fixed4 lightMap = tex2D(_LightMap, i.uv);
                half creaseAO = _UseVertexAO > 0.5 ? lerp(0.54, 1.0, saturate(i.ao)) : 1.0;
                half aoFactor = creaseAO * (_UseLightMap > 0.5 ? lerp(1.0, lightMap.r, 0.40) : 1.0);

                half ndl = dot(worldN, L);
                half ndv = saturate(dot(worldN, V));
                half soft = max(0.01, _ShadeSoftness);
                half litRamp = smoothstep(_ShadeThreshold - soft, _ShadeThreshold + soft, ndl);
                half midRamp = smoothstep(_ShadeThreshold - soft * 2.5 - 0.14, _ShadeThreshold + 0.02, ndl);
                half shadowVis = lerp(0.32, 1.0, atten);
                half finalLit = litRamp * shadowVis;

                // HoYoverse Face SDF directionally follows HeadForward / HeadRight (eliminates jagged nose/cheek shadows)
                if (isFace && _UseFaceSDF > 0.5)
                {
                    half2 lightXZ = length(L.xz) > 1e-4 ? normalize(L.xz) : half2(0.0, 1.0);
                    half2 headF = length(_HeadForward.xz) > 1e-4 ? normalize(_HeadForward.xz) : half2(0.0, 1.0);
                    half2 headR = length(_HeadRight.xz) > 1e-4 ? normalize(_HeadRight.xz) : half2(1.0, 0.0);
                    half lDotF = dot(headF, lightXZ);
                    half lDotR = dot(headR, lightXZ);
                    half2 sdfUV = half2(lDotR >= 0.0 ? i.uv.x : (1.0 - i.uv.x), i.uv.y);
                    half sdfVal = tex2D(_FaceSDFTex, sdfUV).r;
                    half sdfThresh = 0.5 - 0.5 * lDotF;
                    half sdfLit = smoothstep(sdfThresh - 0.055, sdfThresh + 0.055, sdfVal);
                    finalLit = saturate(lerp(sdfLit, litRamp, 0.14)) * lerp(0.45, 1.0, atten);
                    midRamp = smoothstep(sdfThresh - 0.18, sdfThresh + 0.04, sdfVal);
                    litRamp = sdfLit;
                }

                half3 baseCol = albedoTex.rgb * aoFactor;
                if (isHair && facing < 0)
                {
                    baseCol *= 0.50;
                    finalLit *= 0.35;
                }
                half3 cel;
                if (_UseRampMap > 0.5)
                {
                    half rampV = (isFace || isBodySkin) ? 0.875 : (isHair ? 0.625 : ((_Metallic > 0.25 || (_UseLightMap > 0.5 && lightMap.b > 0.55)) ? 0.125 : 0.375));
                    half rampInput = isFace
                        ? saturate(finalLit * 0.92 + 0.04)
                        : saturate(lerp(smoothstep(-0.35, 0.45, ndl), finalLit, isCloth ? 0.55 : 0.65) * aoFactor);
                    half3 rampCol = tex2D(_RampTex, half2(rampInput, rampV)).rgb;
                    half3 manualShade = lerp(baseCol * _ShadeColor.rgb, baseCol, finalLit);
                    cel = lerp(manualShade, baseCol * rampCol, 0.78);
                    if ((isFace || isBodySkin) && !isFace)
                    {
                        half sssBand = exp(-pow((ndl - _ShadeThreshold) * 5.0, 2.0)) * 0.22;
                        cel += baseCol * _SSSColor.rgb * sssBand;
                    }
                }
                else if (isCloth)
                {
                    // Grounded ZZZ stylized PBR-anime shading for tactical cloth, leather, and metal
                    half wrapLit = smoothstep(-0.16, 0.52, ndl) * shadowVis;
                    cel = lerp(baseCol * _ShadeColor.rgb, baseCol, wrapLit);
                }
                else
                {
                    half3 shadowTint = baseCol * _ShadeColor.rgb;
                    half3 midTint = baseCol * _MidColor.rgb;
                    cel = lerp(shadowTint, midTint, midRamp);
                    cel = lerp(cel, baseCol, finalLit);

                    // Warm ZZZ anime skin terminator SSS band on Face & BodySkin
                    if (isFace || isBodySkin)
                    {
                        half sssBand = exp(-pow((ndl - _ShadeThreshold) * 5.0, 2.0)) * (isFace ? 0.24 : 0.30);
                        cel += baseCol * _SSSColor.rgb * sssBand;
                    }
                }

                // Daylight ZZZ ambient SH (luminous sky indirect, preserves shadow color richness)
                half3 sh = clamp(ShadeSH9(half4(worldN, 1.0)), half3(0.12, 0.14, 0.19), half3(0.54, 0.58, 0.66));
                half keyLuma = dot(_LightColor0.rgb, half3(0.2126, 0.7152, 0.0722));
                half3 lightCol = clamp(lerp(keyLuma.xxx, _LightColor0.rgb, 0.62), 0.24, 1.45);
                half3 litColor = baseCol * sh * 0.64 + cel * lightCol * (0.26 + 0.80 * finalLit);

                // Specular: Silky Hair Angel-Ring vs Stylized PBR+MatCap Cloth/Leather/Metal
                if (isHair)
                {
                    half3 tangentUp = normalize(half3(i.tSpace0.y, i.tSpace1.y, i.tSpace2.y));
                    half shift = sin(i.uv.x * 46.0) * 0.065 + _AngelRingOffset;
                    half3 shiftedH = normalize(H + tangentUp * shift);
                    half ndhHair = saturate(dot(worldN, shiftedH));
                    half ringMain = pow(ndhHair, _AngelRingPower) * 0.48;
                    half ringSec = pow(saturate(dot(worldN, normalize(H - tangentUp * 0.14))), _AngelRingPower * 2.2) * 0.24;
                    litColor += (ringMain + ringSec) * _SpecularColor.rgb * (0.42 + 0.58 * finalLit) * aoFactor;
                }
                else if (isCloth)
                {
                    half ndh = saturate(dot(worldN, H));
                    half specMask = _UseLightMap > 0.5 ? (0.65 + 0.70 * lightMap.g) : 1.0;
                    half specPow = exp2(9.5 * _Smoothness + 1.5);
                    half fresSpec = lerp(0.05, 1.0, pow(1.0 - ndv, 4.5));
                    half spec = pow(ndh, specPow) * (_Smoothness * 0.72 + 0.12) * lerp(0.50, 1.0, fresSpec) * specMask;
                    half sheen = pow(1.0 - ndv, 3.0) * (1.0 - _Metallic) * 0.065;
                    half3 specTint = lerp(_SpecularColor.rgb * 0.55, baseCol, _Metallic);

                    // Stylized view-space sky/ground MatCap sheen for metallic buckles & trim
                    half3 viewN = mul((float3x3)UNITY_MATRIX_V, worldN);
                    half matGrad = smoothstep(-0.35, 0.75, viewN.y);
                    half3 matCap = lerp(half3(0.28, 0.34, 0.46), half3(0.92, 0.96, 1.02), matGrad);
                    half specPeak = pow(saturate(dot(reflect(-V, worldN), L)), 14.0) * 0.65;

                    half metalEff = saturate(_Metallic + (_UseLightMap > 0.5 ? lightMap.b * 0.22 : 0.0));
                    litColor = lerp(litColor, litColor * 0.42 + matCap * baseCol * (0.68 + specPeak), metalEff * 0.75)
                        + spec * specTint * lightCol * (0.32 + 0.68 * shadowVis)
                        + sheen * _RimColor.rgb * (0.35 + 0.65 * shadowVis);
                }

                // ZZZ Dual Directional Rim Light (crisp warm sunlit key rim + cool sky silhouette fill)
                half crispRim = smoothstep(0.30, 0.82, pow(1.0 - ndv, _RimPower));
                half sunRimMask = saturate(ndl * 0.70 + 0.42) * lerp(0.35, 1.0, atten);
                half backRimMask = saturate(-ndl * 0.50 + 0.50) * 0.28;
                half3 warmRimCol = lerp(_RimColor.rgb, half3(1.0, 0.90, 0.72), 0.65);
                half3 coolFillRimCol = half3(0.54, 0.80, 1.00);
                litColor += crispRim * _RimStrength * (warmRimCol * sunRimMask + coolFillRimCol * backRimMask);

                // Emissive tech lines + combat hit flash
                litColor += _EmissionColor.rgb * _EmissionStrength;
                litColor += half3(.85,.30,.17) * _HitFlash * (.045 + .38 * crispRim);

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
