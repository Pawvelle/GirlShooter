Shader "GirlShooter/Pier Afternoon Sky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.09, 0.27, 0.49, 1)
        _Horizon ("Horizon", Color) = (0.39, 0.62, 0.72, 1)
        _Cloud ("Cloud illumination", Color) = (0.91, 0.89, 0.78, 1)
        [NoScaleOffset] _Weather ("Maritime cloud transport", 2D) = "black" {}
        _Sun ("Sun direction", Vector) = (0.3, 0.67, -0.69, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            half4 _Zenith, _Horizon, _Cloud;
            float4 _Sun;
            sampler2D _Weather;
            struct Sky
            {
                float4 clip : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Sky Vert(appdata_base input)
            {
                Sky output;
                output.clip = UnityObjectToClipPos(input.vertex);
                output.direction = input.vertex.xyz;
                return output;
            }

            half4 Frag(Sky input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float y = max(dir.y, 0.0);
                half3 baseColor = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(y * 1.58), .59));
                float2 uv = float2(.5 + atan2(dir.x,dir.z) * .15915494, asin(saturate(y)) * .63661977);
                half2 cloud = tex2D(_Weather,uv).rg;
                half3 shaded = _Cloud.rgb * half3(.44,.55,.68);
                half3 sky = baseColor * (1.0-cloud.r) + shaded * cloud.r + (_Cloud.rgb-shaded) * cloud.g;
                float aligned = saturate(dot(normalize(_Sun.xyz),dir));
                sky += (1.0-cloud.r) * half3(.18,.14,.085) * pow(aligned,28.0);
                return half4(sky, 1);
            }
            ENDCG
        }
    }
}
