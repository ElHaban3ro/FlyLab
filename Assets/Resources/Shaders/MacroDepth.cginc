#ifndef FLYLAB_MACRO_DEPTH
#define FLYLAB_MACRO_DEPTH
// Alpha encodes signed axial distance from the focal plane in millimetres.
// The optics pass consumes it before UI composition. This also works on
// transparent surfaces, which do not appear in Unity's opaque depth texture.
float _FlyFocus;
float AxialDepth(float3 world){
    float z=-mul(UNITY_MATRIX_V,float4(world,1.)).z;
    return saturate(.5+(z-_FlyFocus)*.25);
}
#endif
