Shader "FlyLab/Lens" {
 Properties { _MainTex ("Camera",2D)="white" {} }
 SubShader {
  Cull Off ZWrite Off ZTest Always
  CGINCLUDE
  #include "UnityCG.cginc"
  sampler2D _MainTex, _Bokeh;
  float4 _MainTex_TexelSize;
  float _Radius, _FerEditorial, _FerFigure, _FerMatte;
  float coc(float alpha){
   float dz=(alpha-.5)*4.; // axial separation from focus in millimetres
   return sign(dz)*smoothstep(.145,1.25,abs(dz));
  }
  float4 finish(float3 color,float2 uv){
   if(_FerMatte>.5)return float4(color,1.);
   float2 d=uv-.5;
   if(_FerEditorial>.5){
      float vignette=1.-smoothstep(.30,.58,length(d*float2(.86,1.)));
      float bright=max(max(color.r,color.g),color.b);
      color*=lerp(vignette,1.,smoothstep(.09,.33,bright));
      if(_FerFigure>.5){
        float2 edge=.5-abs(d);
        color*=smoothstep(0.,.071,min(edge.x,edge.y));
      }
      // Reveal the shared sky in the void, without putting stars on the fly.
      float mask=saturate(16.*max(color.r,max(color.g,color.b)));
      return float4(color/max(.003,mask),mask);
   }
   return float4(color*(1.-.47*dot(d,d)),1.);
  }
  ENDCG
  // The colour and focus signal share the same multisampled pixels.
  Pass {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #pragma target 3.5
   float4 frag(v2f_img i):SV_Target {
    float4 x=tex2D(_MainTex,i.uv);
    return float4(x.rgb,coc(x.a));
   }
   ENDCG
  }
  // Disc integration with distinct front and back layers. A defocused
  // foreground can spread over a sharp subject. Background cannot.
  Pass {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #pragma target 3.5
   float4 frag(v2f_img i):SV_Target {
    float4 x=tex2D(_MainTex,i.uv);
    float4 farSum=float4(x.rgb,1.);
    float4 nearSum=0.;
    float2 dir=float2(.37,.929);
    [unroll] for(int j=0;j<36;j++){
     float d=sqrt((j+.23)/36.);
     dir=mul(float2x2(-.737369,-.67549,.67549,-.737369),dir);
     float2 uv=i.uv+dir*(d*_Radius)*_MainTex_TexelSize.xy;
     float4 s=tex2Dlod(_MainTex,float4(uv,0.,0.));
     float nearW=saturate((-s.a-d)*_Radius+.7)*smoothstep(.01,.14,-s.a);
     float farW=saturate((min(abs(x.a),abs(s.a))-d)*_Radius+1.1);
     farW*=smoothstep(-.24,.04,s.a-x.a);
     float4 col=float4(s.rgb,1.);
     nearSum+=col*nearW;
     farSum+=col*farW;
    }
    float a=saturate(nearSum.w/32.);
    float3 bg=farSum.rgb/farSum.a;
    float3 fg=nearSum.rgb/max(.001,nearSum.w);
    return float4(lerp(bg,fg,a),a);
   }
   ENDCG
  }
  Pass {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #pragma target 3.5
   float4 frag(v2f_img i):SV_Target {
    float2 uv=i.uv;
    float4 sharp=tex2D(_MainTex,uv);
    float2 s=abs(_MainTex_TexelSize.xy)*.99;
    float4 soft=(tex2D(_Bokeh,uv+s)+tex2D(_Bokeh,uv-s)+tex2D(_Bokeh,uv+s*float2(1,-1))+tex2D(_Bokeh,uv+s*float2(-1,1)))*.25;
    float blend=max(smoothstep(.25,1.28,abs(coc(sharp.a))*_Radius),soft.a);
    return finish(lerp(sharp.rgb,soft.rgb,blend),uv);
   }
   ENDCG
  }
  Pass {
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   float4 frag(v2f_img i):SV_Target{return finish(tex2D(_MainTex,i.uv).rgb,i.uv);}
   ENDCG
  }
 }
}
