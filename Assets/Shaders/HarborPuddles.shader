Shader "GirlShooter/HarborPuddles"
{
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

            sampler2D _HarborRoadMirror;
            float _HarborRoadMirrorReady;

            struct Vertex
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float4 screen : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            Vertex Vert(appdata_base v)
            {
                Vertex o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.screen = ComputeScreenPos(o.position);
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }

            half4 Frag(Vertex i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float edge = length(p) + sin(p.x * 15.9 + p.y * 4.1) * 0.048
                                       + cos(p.y * 24.0 - p.x * 4.0) * 0.049;
                half shape = 1.0 - smoothstep(0.57, 0.99, edge);
                half elevation = normalize(_WorldSpaceCameraPos.xyz - i.world).y;
                half fresnel = 0.25 + 0.75 * pow(1.0 - saturate(elevation), 2.35);
                float2 uv = i.screen.xy / max(0.01, i.screen.w);
                float2 ripple = float2(sin(i.world.z * 19.0 + i.world.x * 7.0 + _Time.y * 0.85),
                    cos(i.world.x * 26.0 + i.world.z * 5.0 - _Time.y)) * float2(0.0029, 0.00115);

                half3 image = tex2D(_HarborRoadMirror, saturate(uv + ripple)).rgb;
                half3 surface = lerp(half3(0.045, 0.065, 0.10), image * half3(0.86, 0.92, 1.0),
                    _HarborRoadMirrorReady * fresnel);
                half4 result = half4(surface, shape * (0.53 + 0.34 * fresnel));
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
}
