Shader "GirlShooter/HarborEmissive"
{
    Properties
    {
        _MainTex ("Interior texture", 2D) = "white" {}
        [HDR] _Color ("Emitted colour", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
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

            struct Vertex
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            Vertex Vert(appdata_base v)
            {
                Vertex o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            half4 Frag(Vertex i) : SV_Target
            {
                half4 emission = half4(tex2D(_MainTex, i.uv).rgb * _Color.rgb, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, emission);
                return emission;
            }
            ENDCG
        }
    }
}
