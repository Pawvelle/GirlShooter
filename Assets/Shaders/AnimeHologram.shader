Shader "GirlShooter/AnimeHologram"
{
    Properties
    {
        _MainTex ("Hologram Graphic", 2D) = "white" {}
        [HDR] _Color ("Tint", Color) = (0.25, 0.92, 1.0, 1.0)
        _ScanDensity ("Scanline Density", Float) = 90.0
        _ScanSpeed ("Scan Speed", Float) = 2.6
        _Alpha ("Base Opacity", Range(0, 1)) = 0.86
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            half4 _Color;
            float _ScanDensity, _ScanSpeed, _Alpha;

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
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            Varyings Vert(AppData v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.uv);
                half scan = 0.80 + 0.20 * sin(i.uv.y * _ScanDensity - _Time.y * _ScanSpeed);
                half pulse = 0.92 + 0.08 * sin(_Time.y * 3.1 + i.worldPos.x * 0.4);
                half3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                half fres = pow(1.0 - abs(dot(normalize(i.worldNormal), V)), 2.5);

                half3 col = tex.rgb * _Color.rgb * scan * pulse + _Color.rgb * fres * 0.35;
                half alpha = saturate(tex.a * _Alpha * (0.85 + 0.15 * scan));
                half4 outCol = half4(col, alpha);
                UNITY_APPLY_FOG(i.fogCoord, outCol);
                return outCol;
            }
            ENDCG
        }
    }
}
