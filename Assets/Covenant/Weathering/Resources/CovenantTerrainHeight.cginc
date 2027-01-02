#ifndef COVENANT_TERRAIN_HEIGHT
#define COVENANT_TERRAIN_HEIGHT
// Explicit bindings: the built-in terrain renderer does not supply TerrainLayer mask maps.
UNITY_DECLARE_TEX2DARRAY(_CovenantHeightMaps);
half _HeightRelief, _CovenantHeightEnabled;
inline half CovenantTerrainRelief(float2 uv, half4 control)
{
    if (_CovenantHeightEnabled < .5 || _HeightRelief < .001) return 1;
    // Exactly eight layers are supported: the primary pass draws 0-3, the single
    // additive pass draws 4-7. Reuse Unity's normalized weights and splat UVs.
    #ifdef TERRAIN_SPLAT_ADDPASS
    const int first = 4;
    #else
    const int first = 0;
    #endif
    half height = 0;
    #define COVENANT_HEIGHT(W, N) if (W > .001) height += W * UNITY_SAMPLE_TEX2DARRAY(_CovenantHeightMaps, float3(TRANSFORM_TEX(uv, _Splat##N), first + N)).r;
    COVENANT_HEIGHT(control.r, 0)
    COVENANT_HEIGHT(control.g, 1)
    COVENANT_HEIGHT(control.b, 2)
    COVENANT_HEIGHT(control.a, 3)
    #undef COVENANT_HEIGHT
    height /= max(dot(control, half4(1,1,1,1)), .001);
    return 1 - _HeightRelief * saturate(.5 - height) * 2;
}
#endif
