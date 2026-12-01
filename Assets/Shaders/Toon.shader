Shader "GirlShooter/Toon"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Shade ("Shade", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Toon addshadow
        sampler2D _MainTex;
        fixed4 _Color;
        half _Shade;
        struct Input { float2 uv_MainTex; };
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = c.rgb;
            o.Alpha = c.a;
        }
        half4 LightingToon(SurfaceOutput s, half3 lightDir, half atten)
        {
            half ndot = dot(s.Normal, lightDir);
            half ramp = ndot > 0.2 ? 1 : _Shade;
            return half4(s.Albedo * ramp * _LightColor0.rgb * atten, s.Alpha);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
