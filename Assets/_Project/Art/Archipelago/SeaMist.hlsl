#ifndef COUCH_GUYS_SEA_MIST
#define COUCH_GUYS_SEA_MIST
// Radial distance keeps visibility stable while panning across the horizon.
// Fully fogged geometry can still silhouette against the sky. Keep only elevated terrain.
void CullInSeaMist(float3 world)
{
#if defined(FOG_LINEAR)
    float visibility = distance(world, _WorldSpaceCameraPos) * unity_FogParams.z + unity_FogParams.w;
    clip(max(visibility, world.y - 12));
#endif
}

half3 SeaMist(half3 colour, float3 world)
{
#if defined(FOG_LINEAR)
    float range = distance(world, _WorldSpaceCameraPos);
    float clarity = smoothstep(0, 1, range * unity_FogParams.z + unity_FogParams.w);
    // Only the high cliff, cascade and summit extend above the marine layer.
    float high = smoothstep(12, 40, world.y);
    float crest = high * .18 * (1 - smoothstep(840, 970, range));
    return lerp(unity_FogColor.rgb, colour, max(clarity, crest));
#else
    return MixFog(colour, ComputeFogFactor(TransformWorldToHClip(world).z));
#endif
}
#endif
