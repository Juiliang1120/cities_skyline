#ifndef METROPOLIS_ATMOSPHERE
#define METROPOLIS_ATMOSPHERE
// All map materials use the same distance in metres and display-space palette.
float3 AerialPerspective(float3 rgb, float dist)
{
    float air = 1.0-exp2(-max(0.,dist-120.)*.00042);
    float3 sky = lerp(float3(.31,.47,.54),float3(.76,.85,.87),smoothstep(1650.,4700.,dist));
    return lerp(rgb,sky,max(air,smoothstep(3400.,5100.,dist)));
}
#endif
