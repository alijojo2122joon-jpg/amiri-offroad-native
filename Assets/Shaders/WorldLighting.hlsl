#ifndef AMIRI_WORLD_LIGHTING_INCLUDED
#define AMIRI_WORLD_LIGHTING_INCLUDED
// Shared world-space environment, with a matching scene-space filmic grade.
// No post-process target, LUT or extra texture. HUD and controller art are untouched.
float4 _AmiriAmbientSky,_AmiriAmbientGround,_AmiriDirectLight,_AmiriLightDirection;
float4 _AmiriSunDirection,_AmiriSunAzimuth,_AmiriSunVertical,_AmiriAtmosphere,_AmiriHazeColor,_AmiriShaftColor,_AmiriGrade;
float4 _AmiriSkyMist; // rgb cold atmospheric scattering, w sky-only switch
half3 AmiriWorldLight(half3 normalWS){
    half hemisphere=saturate(normalWS.y*.5+.5);
    half3 ambient=lerp(_AmiriAmbientGround.rgb,_AmiriAmbientSky.rgb,hemisphere);
    half sun=saturate(dot(normalWS,_AmiriLightDirection.xyz));
    return lerp(half3(.45,.47,.51), ambient+_AmiriDirectLight.rgb*sun, saturate(_AmiriLightDirection.w));
}
half3 AmiriColorGrade(half3 c){
    // Use scene luminance to separate dark cyan shadows from soft amber highlights.
    // Avoid a hard S-curve that would crush night visibility or paint the whole scene orange.
    half3 original=c;half l=dot(max(c,0),half3(.2126,.7152,.0722));
    half highlight=smoothstep(.22,.76,l),warm=_AmiriGrade.x,overcast=_AmiriGrade.z;
    half green=max(0,c.g-max(c.r,c.b));
    c=lerp(c,l.xxx,.06+.06*overcast)+half3(green*.022,-green*.095,green*.042);
    half3 cool=half3(.92-.05*warm,1.015,1.075);
    half3 gold=half3(1.035+.08*warm,1.015,.96-.11*warm);
    c*=lerp(cool,gold,highlight);
    // Raise the dimmest values only very slightly: dark foliage still has readable detail.
    c+=half3(.001,.0035,.0055)*(1-highlight);
    half maximum=max(c.r,max(c.g,c.b));
    c*=rcp(1+max(0,maximum-.85)*.62);
    return lerp(original,max(c,0),saturate(_AmiriGrade.w));
}
half AmiriRadiantBands(float3 d){
    float2 aperture=float2(dot(d,_AmiriSunAzimuth.xyz),dot(d,_AmiriSunVertical.xyz));
    aperture*=rsqrt(max(dot(aperture,aperture),.00003));
    half band1=1-abs(frac(aperture.x*3.47+aperture.y*1.83+.28)*2-1);
    half band2=1-abs(frac(aperture.x*5.31-aperture.y*4.76+.51)*2-1);
    return smoothstep(.27,.75,band1*.68+band2*.32);
}
half3 AmiriWorldFog(half3 col,half fogFactor,float3 world){
    half3 base=MixFog(col,fogFactor);
    if(_AmiriSkyMist.w>.5){
        // Bounded analytic height fog: distant cliffs and low ravines disappear,
        // while the immediate road remains readable. No marching or postprocess.
        float distanceToCamera=length(world-_WorldSpaceCameraPos.xyz);
        half low=1-smoothstep(139,208,world.y);
        half bands=.5+.5*sin(world.x*.027+world.z*.018+world.y*.047+_Time.y*.09);
        half density=.0028+low*(.012+.007*bands);
        half veil=1-exp(-max(0,distanceToCamera-8)*density);
        base=lerp(base,_AmiriSkyMist.rgb,veil);
        // Small directional in-scattering over the same fog that hides the abyss.
        // This is the distant atmospheric glow; localized canopy beams are native geometry.
        float3 direction=(world-_WorldSpaceCameraPos.xyz)/max(distanceToCamera,.001);
        half facing=smoothstep(.70,.98,dot(direction,_AmiriSunDirection.xyz));
        half scatter=AmiriRadiantBands(direction)*facing*veil*_AmiriSunDirection.w*.11;
        base=lerp(base,_AmiriShaftColor.rgb,scatter);
        return AmiriColorGrade(base);
    }
    if(_AmiriAtmosphere.x<=.001)return AmiriColorGrade(base);
    float3 ray=world-_WorldSpaceCameraPos.xyz;
    float dist=length(ray);
    half depth=smoothstep(23,210,dist);
    half low=saturate((_WorldSpaceCameraPos.y+46-world.y)/80);
    half haze=depth*low*_AmiriAtmosphere.x;
    base=lerp(base,_AmiriHazeColor.rgb,haze);
    if(_AmiriAtmosphere.y>.001){
        float3 d=ray/max(dist,.001);
        half alignment=smoothstep(.70,.977,dot(d,_AmiriSunDirection.xyz));
        half shaft=AmiriRadiantBands(d)*alignment*depth*low*_AmiriAtmosphere.y;
        base=lerp(base,_AmiriShaftColor.rgb,shaft);
    }
    return AmiriColorGrade(base);
}
#endif
