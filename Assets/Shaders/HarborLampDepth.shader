Shader "Hidden/GirlShooter/HarborLampDepth"
{
    SubShader
    {
        Pass
        {
            Cull Back ZWrite On
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct Surface
            {
                float4 position : SV_POSITION;
                float eyeDepth : TEXCOORD0;
            };
            Surface Vert(appdata_base v)
            {
                Surface o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.eyeDepth = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }
            float Frag(Surface i) : SV_Target
            {
                return i.eyeDepth * _ProjectionParams.w;
            }
            ENDCG
        }
    }
}
