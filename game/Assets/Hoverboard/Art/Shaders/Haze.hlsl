#ifndef HOVERBOARD_HAZE_INCLUDED
#define HOVERBOARD_HAZE_INCLUDED

// Set by WorldLook for the whole scene. The alpha is how thick it gets; zero is none.
float4 _HazeColor;
// Where it starts, and one over the metres it takes to be at its thickest.
float4 _HazeRange;

half3 Haze(half3 color, float3 positionWS)
{
    float away = distance(positionWS, _WorldSpaceCameraPos);
    return lerp(color, _HazeColor.rgb, saturate((away - _HazeRange.x) * _HazeRange.y) * _HazeColor.a);
}

#endif
