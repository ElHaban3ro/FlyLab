Shader "FlyLab/AtlasPoints" {
 Properties { [HideInInspector] _Destination ("Destination", Float) = 6 }
 SubShader { Pass {
  ZTest Always Cull Off ZWrite Off Blend One [_Destination]
  CGPROGRAM
  #pragma target 4.5
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
  StructuredBuffer<float4> _Points;
  StructuredBuffer<int> _Last, _Type;
  float4 _FlyMotion[7];
  float _Scale, _Strength, _ContactRadius, _FerEditorial;
  int _TimeStep, _Selected, _PassMode, _View;
  struct v2f { float4 pos:SV_POSITION;float2 offset:TEXCOORD0;float4 color:TEXCOORD1; };
  v2f vert(uint id:SV_VertexID, uint index:SV_InstanceID){
    float4 p=_Points[_PassMode==1 ? index*3 : index];
    int k=_PassMode==2?0:(int)p.w;
    int role=_Type[k];
    float fade=saturate(1.-float(_TimeStep-_Last[k])/235.);
    float live=fade*fade;
    float tail=saturate(1.-float(_TimeStep-_Last[k])/600.);
    float3 color=lerp(float3(.22,.55,.7),float3(.44,.52,.78),saturate((p.x+310.)/620.));
    if(_FerEditorial>.5) color=float3(.71,.71,.71);
    float depth=mul(UNITY_MATRIX_V,float4(p.xyz,1)).z;
    float radius=1, strength=1;
    if(_PassMode>3){
        color=_PassMode==4 ? float3(.1,.85,.99):float3(1.,.32,.49);
        radius=6.5;strength=1.;
    }else if(_PassMode==2){
        radius=_ContactRadius; color=float3(1.,.77,.13);strength=1.;
    }else if(_PassMode==3){
        radius=11.;color=float3(.9,.98,1.);strength=1.;
    }else {
        bool isCloud=_PassMode==1;
        float fog=saturate((depth+1360.)/320.);
        radius=isCloud?.94:1.4;
        strength=isCloud?.079:.183;
        strength*=lerp(.52,1.,fog);
        float3 baseColor=color;
        if(role==1)color=float3(1.,.58,.105);
        if(role==2)color=float3(.16,1.,.8);
        if(role==3)color=float3(1.,.28,.48);
        if(role>=4)color=_FlyMotion[max(0,role-4)].rgb;
        color=lerp(baseColor,color,saturate(tail*2.));
        if(role>0 && !isCloud){strength=.23+tail*.60;radius=1.9+tail*1.5;}
        if(k==_Selected && !isCloud){strength=.76;radius=3.6;}
        if(live>0){
            if(role==0)color=lerp(color,lerp(float3(.38,.88,1.),1.,_FerEditorial),.88);
            strength+=live*(isCloud?.16:.91);radius+=live*(isCloud?1.:3.9);
        }
    }
    // One triangle circumscribes the disc. Coordinates are in screen pixels.
    float2 delta=id==0?float2(-1.733,-1.):id==1?float2(1.733,-1.):float2(0.,2.);
    v2f o;
    o.pos=UnityWorldToClipPos(p.xyz);
    o.pos.xy+=delta*(2.*radius*_Scale)*o.pos.w/_ScreenParams.xy;
    o.offset=delta;
    o.color=float4(color*strength*_Strength,(float)_PassMode);
    return o;
  }
  float4 frag(v2f i):SV_Target{
    float d=length(i.offset);
    float w=(1.-smoothstep(.08,.91,d));
    if(i.color.a>3.5)w=1.-smoothstep(.43,.92,d);
    else if(i.color.a>2.5)w=.78*(1.-smoothstep(.024,.12,abs(d-.74)));
    else if(i.color.a>1.5)w=1.-smoothstep(.23,.95,d);
    return float4(saturate(i.color.rgb*w),saturate(w*(1.+6.*_FerEditorial)));
  }
  ENDCG
 } }
}
