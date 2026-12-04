#ifndef HARBOR_DAYLIGHT_INCLUDED
#define HARBOR_DAYLIGHT_INCLUDED
#include "UnityPBSLighting.cginc"

sampler3D _HarborIrradiance;
float4 _HarborFieldMin, _HarborFieldScale;

inline void HarborIndirect(inout UnityGI gi, float3 position, half3 normal, half occlusion)
{
    if (_HarborFieldScale.w < .5) return;
    float3 uv = (position + normal * .52 - _HarborFieldMin.xyz) * _HarborFieldScale.xyz;
    half4 transport = tex3D(_HarborIrradiance, saturate(uv));
    float3 border = min(uv, 1.0 - uv);
    half weight = saturate(min(border.x, border.z) * 24.0) * saturate((1.0 - uv.y) * 12.0);
    half cover = (1.0 - transport.a) * weight;
    // ZZZ chiaroscuro: deep cool sapphire-teal skylight shadows + warm bounced sunlight
    gi.indirect.diffuse *= 1.0 - cover * half3(0.68, 0.52, 0.34);
    gi.indirect.diffuse += transport.rgb * half3(1.18, 0.96, 0.72) * (weight * occlusion);
    gi.indirect.specular *= 1.0 - cover * 0.32;
}

inline half4 LightingPier(SurfaceOutputStandard s, half3 v, UnityGI gi) { return LightingStandard(s, v, gi); }
inline void LightingPier_GI(SurfaceOutputStandard s, UnityGIInput d, inout UnityGI gi)
{
    LightingStandard_GI(s, d, gi);
    HarborIndirect(gi, d.worldPos, s.Normal, s.Occlusion);
}
inline half4 LightingPierSkin(SurfaceOutputStandardSpecular s, half3 v, UnityGI gi) { return LightingStandardSpecular(s, v, gi); }
inline void LightingPierSkin_GI(SurfaceOutputStandardSpecular s, UnityGIInput d, inout UnityGI gi)
{
    LightingStandardSpecular_GI(s, d, gi);
    HarborIndirect(gi, d.worldPos, s.Normal, s.Occlusion);
}
#endif
