#ifndef AMIRI_VEHICLE_LIGHTING_INCLUDED
#define AMIRI_VEHICLE_LIGHTING_INCLUDED
// Two local analytic cone lights. No extra shadow map or full-screen pass.
float4 _AmiriHeadlampLeft,_AmiriHeadlampRight,_AmiriHeadlampDirection;
half AmiriCone(float3 p,half3 n,float3 origin,float3 direction){
    float3 v=p-origin;float d2=dot(v,v);
    if(d2>2025.0||d2<.02)return 0;
    float inv=rsqrt(d2);float3 ray=v*inv;
    half cone=smoothstep(.87,.98,dot(ray,direction));
    half facing=saturate(dot(n,-ray)*5.5);
    half fade=1-smoothstep(24.0,45.0,sqrt(d2));
    return cone*facing*fade*(8.0/(1+d2*.011));
}
half3 AmiriHeadlamps(float3 p,half3 n){
    if(_AmiriHeadlampLeft.w<.5)return 0;
    half s=AmiriCone(p,n,_AmiriHeadlampLeft.xyz,_AmiriHeadlampDirection.xyz)+AmiriCone(p,n,_AmiriHeadlampRight.xyz,_AmiriHeadlampDirection.xyz);
    return min(s,3.2)*half3(1,.88,.66);
}
#endif
