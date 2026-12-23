#ifndef COVENANT_SURFACE_BOUNCE
#define COVENANT_SURFACE_BOUNCE
sampler2D _CovenantBounceMap;
float4 _CovenantBounceBounds,_CovenantBounceWeights;
float4 _CovenantBounceRadiance;
float _CovenantBounceEnabled;
half3 CovenantSurfaceBounce(float3 worldPos)
{
 float2 uv=(worldPos.xz-_CovenantBounceBounds.xy)/max(_CovenantBounceBounds.zw,float2(1,1));
 float valid=step(0,uv.x)*step(uv.x,1)*step(0,uv.y)*step(uv.y,1)*_CovenantBounceEnabled;
 float transfer=dot(tex2D(_CovenantBounceMap,saturate(uv)),_CovenantBounceWeights);
 // Indirect diffuse radiance only: never brighten in the absence of incident energy, never bloom.
 return min(.40,transfer)*_CovenantBounceRadiance.rgb*valid;
}
#endif
