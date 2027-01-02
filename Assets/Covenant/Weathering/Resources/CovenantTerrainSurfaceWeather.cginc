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
    half snow=smoothstep(.025,.19,snowAmount-(1-patch)*.66)*flat;
    half puddle=smoothstep(.15,.65,pool*saturate(basin)*flat*(.65+patch*.7))*(1-snow);
    half footprint=0;
    float2 uv=(p-_CovenantFootprintRegion.xy)*_CovenantFootprintRegion.z;
    if(_CovenantFootprintRegion.w>.5 && all(uv>=0) && all(uv<=1))
        footprint=tex2D(_CovenantFootprintMask,uv).r;
    half mud=footprint*wet*flat*(1-snow);
    snow*=1-footprint*.7;
    albedo*=lerp(1,.58,max(wet,rain)*(1-snow));
    albedo*=1-mud*.28;
    albedo=lerp(albedo,albedo*.55,puddle);
    albedo=lerp(albedo,lerp(half3(.73,.80,.87),half3(.94,.96,.98),patch),snow);
    smoothness=lerp(smoothness,.62,max(wet,rain)*(1-snow));
    smoothness=lerp(smoothness,.94,puddle);
    smoothness=lerp(smoothness,.25,snow);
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
    tangentNormal=normalize(lerp(tangentNormal,half3(0,0,1),snow*.8));
}
#endif
