#ifndef AMIRI_WORLD_LIGHTING_INCLUDED
#define AMIRI_WORLD_LIGHTING_INCLUDED
// Global light and atmospheric vectors updated by IslandEnvironment; no shadow atlas,
// extra lights, textures or full-screen passes. The uninitialized fallback supports editor previews.
float4 _AmiriAmbientSky,_AmiriAmbientGround,_AmiriDirectLight,_AmiriLightDirection;
float4 _AmiriSunDirection,_AmiriSunAzimuth,_AmiriSunVertical,_AmiriAtmosphere,_AmiriHazeColor;
half3 AmiriWorldLight(half3 normalWS){
    half hemisphere=saturate(normalWS.y*.5+.5);
    half3 ambient=lerp(_AmiriAmbientGround.rgb,_AmiriAmbientSky.rgb,hemisphere);
    half sun=saturate(dot(normalWS,_AmiriLightDirection.xyz));
    return lerp(half3(.45,.47,.51), ambient+_AmiriDirectLight.rgb*sun, saturate(_AmiriLightDirection.w));
}
half AmiriRadiantBands(float3 d){
    float2 aperture=float2(dot(d,_AmiriSunAzimuth.xyz),dot(d,_AmiriSunVertical.xyz));
    // Angular bands diverge from the sun; broad triangular bands with smooth edges,
    // combined at two frequencies to avoid regular hard spokes.
    aperture*=rsqrt(max(dot(aperture,aperture),.00003));
    half band1=1-abs(frac(aperture.x*3.47+aperture.y*1.83+.28)*2-1);
    half band2=1-abs(frac(aperture.x*5.31-aperture.y*4.76+.51)*2-1);
    return smoothstep(.30,.72,band1*.68+band2*.32);
}
half3 AmiriWorldFog(half3 col,half fogFactor,float3 world){
    half3 base=MixFog(col,fogFactor);
    if(_AmiriAtmosphere.x<=.001)return base;
    float3 ray=world-_WorldSpaceCameraPos.xyz;
    float dist=length(ray);
    half depth=smoothstep(35,230,dist);
    half low=saturate((_WorldSpaceCameraPos.y+45-world.y)/80);
    half haze=depth*low*_AmiriAtmosphere.x;
    base=lerp(base,_AmiriHazeColor.rgb,haze);
    if(_AmiriAtmosphere.y>.001){
        float3 d=ray/max(dist,.001);
        half alignment=smoothstep(.71,.985,dot(d,_AmiriSunDirection.xyz));
        half shaft=AmiriRadiantBands(d)*alignment*depth*low*_AmiriAtmosphere.y;
        base=lerp(base,_AmiriHazeColor.rgb,shaft);
    }
    return base;
}
#endif
