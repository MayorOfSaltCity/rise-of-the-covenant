#ifndef COVENANT_TERRAIN_SURFACE_WEATHER
#define COVENANT_TERRAIN_SURFACE_WEATHER
float _CovenantWetness, _CovenantSnow, _CovenantPuddles;
float _CovenantRainWetness, _CovenantRainPuddles;
sampler2D _CovenantFootprintMask;
float4 _CovenantFootprintRegion; // world XZ origin, inverse size, enabled

inline float CovenantWeatherHash(float2 p)
{
    p=frac(p*float2(.1031,.1030)); p+=dot(p,p.yx+33.33);
    return frac((p.x+p.y)*p.x);
}
inline float CovenantWeatherNoise(float2 p)
{
    float2 i=floor(p), f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(CovenantWeatherHash(i),CovenantWeatherHash(i+float2(1,0)),f.x),
                lerp(CovenantWeatherHash(i+float2(0,1)),CovenantWeatherHash(i+1),f.x),f.y);
}
// Inputs: unperturbed world normal, baked depression mask, existing terrain surface.
// Call before splat pass weighting, including additive terrain passes.
inline void CovenantApplyTerrainWeather(float3 worldPos, float3 geometricNormal,
    half basin, inout half3 albedo, inout half3 tangentNormal, inout half smoothness)
{
    half wet=saturate(_CovenantWetness);
    half snowAmount=saturate(_CovenantSnow);
    half rain=saturate(_CovenantRainWetness);
    half pool=saturate(max(_CovenantPuddles,_CovenantRainPuddles));
    if(max(max(wet,snowAmount),max(rain,pool))<.001 || worldPos.y<18.4) return;
    float2 p=worldPos.xz;
    half flat=smoothstep(.65,.97,saturate(geometricNormal.y));
    half patch=CovenantWeatherNoise(p*.72);
    // Accumulated climate snow drives coverage in both directions:
    // sheltered depressions retain snow longer as the climate amount falls.
    half retention=saturate(flat*.75+basin*.25);
    half threshold=lerp(.72,.06,retention)*lerp(.65,1.15,patch);
    half snow=smoothstep(threshold,threshold+.18,snowAmount);
    snow*=smoothstep(.35,.78,saturate(geometricNormal.y));
    half snowDepth=saturate((snowAmount-threshold)*1.6)*snow;
    half puddle=smoothstep(.15,.65,pool*saturate(basin)*flat*(.65+patch*.7))*(1-snow);
    half footprint=0;
    float2 uv=(p-_CovenantFootprintRegion.xy)*_CovenantFootprintRegion.z;
    #ifndef COVENANT_DISTANT_TERRAIN
    if(_CovenantFootprintRegion.w>.5 && all(uv>=0) && all(uv<=1))
        footprint=tex2D(_CovenantFootprintMask,uv).r;
    #endif
    half mud=footprint*wet*flat*(1-snow);
    snow*=1-footprint*.7;
    snowDepth*=1-footprint*.8;
    albedo*=lerp(1,.58,max(wet,rain)*(1-snow));
    albedo*=1-mud*.28;
    albedo=lerp(albedo,albedo*.55,puddle);
    half3 snowColor=lerp(half3(.73,.80,.87),half3(.94,.96,.98),saturate(snowDepth*.7+patch*.3));
    albedo=lerp(albedo,snowColor,snow);
    smoothness=lerp(smoothness,.62,max(wet,rain)*(1-snow));
    smoothness=lerp(smoothness,.94,puddle);
    smoothness=lerp(smoothness,lerp(.48,.22,snowDepth),snow);
    #ifndef COVENANT_DISTANT_TERRAIN
    // Two staggered ripple fields avoid synchronized, repeating rain rings.
    // Fade subpixel ripples to prevent distant shimmer and wasted work.
    float2 ripple=0;
    float pixelWidth=max(length(ddx(p)),length(ddy(p)));
    float rippleDetail=1-smoothstep(.025,.085,pixelWidth);
    if(puddle>.001 && rain>.001 && rippleDetail>.001)
    {
        [unroll] for(int layer=0;layer<2;layer++)
        {
            float2 q=p*(layer==0?11.0:16.0)+layer*float2(.37,.71);
            float2 cell=floor(q);
            float2 center=.5+(float2(CovenantWeatherHash(cell+19.1),
                CovenantWeatherHash(cell+47.3))-.5)*.24;
            float2 offset=frac(q)-center;
            float radius=length(offset);
            float phase=frac(_Time.y*(layer==0?1.45:1.91)+CovenantWeatherHash(cell+layer*31.0));
            float delta=radius-phase*.58;
            float envelope=exp(-abs(delta)*26)*sin(phase*3.14159265);
            envelope*=1-smoothstep(.24,.37,radius);
            float wave=sin(delta*48)*envelope;
            ripple+=offset/max(radius,.001)*wave*.075;
        }
        ripple*=rain*rippleDetail;
    }
    half3 waterNormal=normalize(half3(ripple.x,ripple.y,1));
    tangentNormal=normalize(lerp(tangentNormal,waterNormal,puddle));
    // Snow accumulation softens the original relief rather than displacing terrain.
    half3 snowNormal=half3(0,0,1);
    if(snow>.001 && pixelWidth<.085)
    {
        // Fine granular relief, attenuated as the surface becomes subpixel.
        float grain=CovenantWeatherNoise(p*24);
        float2 gradient=float2(ddx(grain),ddy(grain));
        float2 dx=ddx(p),dy=ddy(p);
        float determinant=dx.x*dy.y-dx.y*dy.x;
        if(abs(determinant)>1e-9)
        {
            float2 slope=float2(dy.y*gradient.x-dx.y*gradient.y,
                dx.x*gradient.y-dy.x*gradient.x)/determinant;
            snowNormal=normalize(half3(clamp(-slope*.006,-.18,.18)*rippleDetail,1));
        }
    }
    tangentNormal=normalize(lerp(tangentNormal,snowNormal,snow*lerp(.45,.92,snowDepth)));
    // The footprint field is a depression: derive its slope from adjacent texels.
    // Use the known 512-pixel field resolution, independent of global texture metadata.
    UNITY_BRANCH
    if(footprint>.001 && _CovenantFootprintRegion.w>.5 && rippleDetail>.001 &&
        max(wet,snowAmount)>.02 && all(uv>1.0/512.0) && all(uv<1-1.0/512.0))
    {
        const float stepUV=1.0/512.0;
        float2 gx=float2(stepUV,0), gz=float2(0,stepUV);
        float2 gradient=float2(
            tex2D(_CovenantFootprintMask,uv+gx).r-tex2D(_CovenantFootprintMask,uv-gx).r,
            tex2D(_CovenantFootprintMask,uv+gz).r-tex2D(_CovenantFootprintMask,uv-gz).r);
        half strength=lerp(.22,.38,saturate(snowAmount))*max(wet,snowAmount)*flat*rippleDetail;
        // Unity terrain tangent points along +X and bitangent along +Z.
        tangentNormal=normalize(tangentNormal+half3(gradient*strength,0));
    }
    #endif
}
#endif
