Shader "GirlShooter/HarborPuddles"
{
    Properties
    {
        _Tint ("Wet asphalt", Color) = (0.21, 0.23, 0.24, 1)
        _SkyTint ("Reflected overcast sky", Color) = (0.40, 0.46, 0.51, 1)
    }

    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            half4 _Tint, _SkyTint;

            struct Vertex
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            Vertex Vert(appdata_base v)
            {
                Vertex o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            half4 Frag(Vertex i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float2 world = i.world.xz;
                float edge = length(p) + 0.09 * sin(world.x * 11.0 + world.y * 7.0)
                                      * sin(world.y * 13.0 - world.x * 6.0);
                half mask = 1.0 - smoothstep(0.55, 0.97, edge);
                half3 view = normalize(_WorldSpaceCameraPos.xyz - i.world);
                half grazing = 1.0 - saturate(view.y);
                half reflectedSky = grazing * grazing * grazing * 0.36;
                half4 result = half4(lerp(_Tint.rgb * 0.52, _SkyTint.rgb, reflectedSky),
                                     mask * (0.33 + reflectedSky * 0.25));
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
}
