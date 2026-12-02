#ifndef KITCHEN_CEL_LIGHTING_INCLUDED
#define KITCHEN_CEL_LIGHTING_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

half3 KitchenCelColor(half3 albedo, half3 normal, float3 positionWS, half portraitLight)
{
    half3 key = lerp(GetMainLight().direction, normalize(GetWorldSpaceViewDir(positionWS)), saturate(portraitLight));
    half lit = step(.02, dot(normal, key));
    half3 color = albedo * lerp(half3(.52,.49,.45), 1, lit);
    #if defined(_ADDITIONAL_LIGHTS)
    half3 localLight = 0;
    uint count = GetAdditionalLightsCount();
    for (uint index = 0; index < count; ++index)
    {
        Light lamp = GetAdditionalLight(index, positionWS);
        localLight += lamp.color * (half)lamp.distanceAttenuation * saturate(dot(normal, lamp.direction));
    }
    color += albedo * min(localLight, .35h) * (1 - saturate(portraitLight));
    #endif
    return saturate(color);
}
#endif
