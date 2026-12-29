Shader "FlyLab/Population" {
 SubShader { Pass {
  ZTest Always Cull Off ZWrite Off Blend One OneMinusSrcAlpha
  CGPROGRAM
  #pragma target 4.5
  #pragma vertex vert
  #pragma fragment frag
  #include "UnityCG.cginc"
  StructuredBuffer<float> _Branches;
  StructuredBuffer<int> _Type, _Last;
  float4 _FlyMotion[7];
  float _Light, _FerEditorial;
  int _Selected, _TimeStep;
  struct v2f {float4 pos:SV_POSITION; float4 color:TEXCOORD0;};
  v2f vert(uint id:SV_VertexID,uint index:SV_InstanceID) {
    int j=index*7+id*3;
    float3 p=float3(_Branches[j],_Branches[j+1],_Branches[j+2]);
    int k=(int)_Branches[index*7+6];
    int type=_Type[k];
    float depth=saturate((mul(UNITY_MATRIX_V,float4(p,1.)).z+1360.)/320.);
    float3 col=type==1?float3(1.,.63,.13):type==2?float3(.08,1.,.71):
               type==3?float3(1.,.25,.45):float3(.32,.59,.92);
    if(type>=4)col=_FlyMotion[max(0,type-4)].rgb;
    float pulse=saturate(1.-(_TimeStep-_Last[k])/350.);
    if(_FerEditorial>.5)col=lerp(.56, type==0?float3(1.,1.,1.):col,.25+.75*pulse);
    float a=(type==1?.10:type>1?.20:.043)*(1.+.75*pulse);
    if(k==_Selected){
        a=.39;
        if(type==0)col=float3(.16,.96,1.);
    }
    v2f o;
    o.pos=UnityWorldToClipPos(p);
    float opacity=min(.9,a*_Light)*lerp(.68,1.,depth);
    o.color=float4(saturate(col+float3(.18,.15,.07)*pulse)*opacity,opacity);
    return o;
  }
  float4 frag(v2f i):SV_Target {return i.color;}
  ENDCG
 } }
}
