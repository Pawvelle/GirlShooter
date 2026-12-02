Shader "GirlShooter/HarborWorldLettering"
{
    Properties { _MainTex ("Font atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        ZTest LEqual
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            struct Letter
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 tint : COLOR;
                UNITY_FOG_COORDS(1)
            };

            Letter Vert(appdata_full v)
            {
                Letter o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.tint = v.color;
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            fixed4 Frag(Letter i) : SV_Target
            {
                fixed4 color = i.tint;
                color.a *= tex2D(_MainTex, i.uv).a;
                UNITY_APPLY_FOG(i.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
}
