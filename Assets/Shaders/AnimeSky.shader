Shader "GirlShooter/AnimeSky"
{
    Properties
    {
        _Top ("Top", Color) = (0.35, 0.55, 0.95, 1)
        _Horizon ("Horizon", Color) = (0.78, 0.88, 1.0, 1)
        _Bottom ("Bottom", Color) = (0.55, 0.62, 0.78, 1)
        _Exponent ("Exponent", Range(0.2, 4)) = 1.35
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Top;
            fixed4 _Horizon;
            fixed4 _Bottom;
            half _Exponent;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half h = d.y;
                half up = saturate(pow(saturate(h), _Exponent));
                half down = saturate(pow(saturate(-h), _Exponent));
                fixed3 c = _Horizon.rgb;
                c = lerp(c, _Top.rgb, up);
                c = lerp(c, _Bottom.rgb, down);
                // soft sun glow toward light
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                half sun = pow(saturate(dot(d, L)), 28.0);
                c += sun * fixed3(1.0, 0.92, 0.78) * 0.55;
                half haze = pow(1.0 - abs(h), 3.0);
                c = lerp(c, _Horizon.rgb * 1.05, haze * 0.35);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
