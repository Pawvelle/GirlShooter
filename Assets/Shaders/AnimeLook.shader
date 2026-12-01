Shader "Hidden/GirlShooter/AnimeLook"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Contrast;
            float _Saturation;
            float _Brightness;
            float4 _Lift;
            float4 _Gain;
            float _Bloom;
            float _Vignette;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float2 px = _MainTex_TexelSize.xy;

                // multi-tap bloom for soft anime glow
                fixed3 b = 0;
                b += tex2D(_MainTex, i.uv + float2( 2.5, 0) * px).rgb;
                b += tex2D(_MainTex, i.uv + float2(-2.5, 0) * px).rgb;
                b += tex2D(_MainTex, i.uv + float2(0,  2.5) * px).rgb;
                b += tex2D(_MainTex, i.uv + float2(0, -2.5) * px).rgb;
                b += tex2D(_MainTex, i.uv + float2( 5.5,  3.5) * px).rgb;
                b += tex2D(_MainTex, i.uv + float2(-5.5, -3.5) * px).rgb;
                b += tex2D(_MainTex, i.uv + float2( 3.5, -5.5) * px).rgb;
                b += tex2D(_MainTex, i.uv + float2(-3.5,  5.5) * px).rgb;
                b *= 0.125;
                half luma = dot(b, half3(0.299, 0.587, 0.114));
                half bloomMask = saturate((luma - 0.55) * 2.4);
                c.rgb = lerp(c.rgb, max(c.rgb, b * 1.15), _Bloom * bloomMask);

                // punchy contrast + sat
                c.rgb = (c.rgb - 0.5) * _Contrast + 0.5;
                half g = dot(c.rgb, half3(0.299, 0.587, 0.114));
                c.rgb = lerp(half3(g, g, g), c.rgb, _Saturation);
                c.rgb *= _Brightness;

                // teal-shadow / warm-highlight split (Strinova grade)
                half tone = saturate(g);
                fixed3 cool = fixed3(0.92, 0.96, 1.08);
                fixed3 warm = fixed3(1.08, 1.02, 0.94);
                c.rgb *= lerp(cool, warm, tone);

                c.rgb = c.rgb * _Gain.rgb + _Lift.rgb;

                // soft vignette
                float2 vc = i.uv * 2.0 - 1.0;
                float vig = saturate(1.0 - dot(vc, vc) * (0.55 * _Vignette));
                c.rgb *= vig;

                return c;
            }
            ENDCG
        }
    }
}
