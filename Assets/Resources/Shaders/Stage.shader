Shader "FlyLab/Stage" {
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass{
   Tags {"LightMode"="ForwardBase"}
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fwdbase nolightmap nodynlightmap nodirlightmap novertexlight
   #pragma target 3.5
   #include "UnityCG.cginc"
   #include "AutoLight.cginc"
   #include "MacroDepth.cginc"
   float _Arena, _FerEditorial;
   float _Explore;
   float _Scent;
   float4 _Body,_Fruit,_Tarsi[6];
   float4 _Posts[8];
   struct v2f {float4 pos:SV_POSITION;float3 p:TEXCOORD0; SHADOW_COORDS(1)};
   v2f vert(appdata_base v){
    v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.p=mul(unity_ObjectToWorld,v.vertex).xyz;
    TRANSFER_SHADOW(o)
    return o;
   }
   float contact(float2 p,float2 x,float2 y,float w){
     float2 h=p-x,j=y-x; float t=saturate(dot(h,j)/dot(j,j));
     float2 q=h-j*t;return exp(-dot(q,q)/(w*w));
   }
   float grain(float2 p) {
    float3 a=frac(p.xyx*.1031);a+=dot(a,a.yzx+33.33);return frac((a.x+a.y)*a.z);
   }
   // A dark-field plate. Millimetre markings are in world space, so the
   // reference stays still as the camera follows the articulated thorax.
   float ruled(float d,float w) {
      float pixel=max(fwidth(d),.0008);
      return saturate(.5+(w-abs(d))/pixel)*min(1.,2.*w/pixel);
   }
   float3 field(float2 p,float shade) {
      bool walk=_Explore>.5;
      float2 center=walk?_Body.xy:float2(0.,0.);
      float2 axis=walk?_Body.zw:float2(1.,0.);
      float2 border=float2(15.,11.)-abs(p);
      float margin=walk?min(border.x,border.y):4.-length(p);
      float2 local=p-center;
      float2 a=center-axis*1.24,b=center+axis*.73;
      
      float pool=exp(-.24*dot(local,local));
      float mid=exp(-.045*dot(local,local));
      float top=smoothstep(.60,.97,normalize(_WorldSpaceCameraPos-float3(p.x,0,p.y)).y);
      float tone=(.067*pool+.035*mid+.025*top);
      float2 tick=frac(p+.5)-.5;
      float2 big=abs(frac(p*.2+.5)-.5)*5.;
      float2 lines=float2(ruled(tick.x,.0038),ruled(tick.y,.0038));
      float plus=max(lines.x*(1.-smoothstep(.032,.056,abs(tick.y))),
                     lines.y*(1.-smoothstep(.032,.056,abs(tick.x))));
      float axes=max(lines.x*(1.-smoothstep(.12,.23,big.y)),lines.y*(1.-smoothstep(.12,.23,big.x)));
      tone+=(.028*max(lines.x,lines.y)+.17*plus+.13*axes)*max(pool,top);
      tone+=(grain(floor(p*214.))-.5)*(.016*mid+.009*pool);
      tone*=1.-.68*contact(p,a,b,.65)-.21*contact(p+float2(.27,-.29),a,b,.87);
      if(walk){
        [unroll]for(int l=0;l<6;l++) {
          float2 v=p-_Tarsi[l].xy;
          tone*=1.-.92*exp(-dot(v,v)/.009)*saturate(1.3-6*_Tarsi[l].z);
        }
      }else{
        float2 v=float2(p.x,abs(p.y));
        tone*=1.-.88*saturate(contact(v,float2(1.17,.52),float2(1.63,.68),.051)
           +contact(v,float2(-.13,1.1),float2(-.20,1.59),.058)
           +contact(v,float2(-1.34,.84),float2(-1.77,1.18),.051));
      }
      tone*=.48+.52*shade;
      float ruler=walk?min(abs(tick.x)*step(border.y,border.x)+abs(tick.y)*step(border.x,border.y),1.):
                      abs(frac(atan2(p.x,p.y)*19.0986+.5)-.5);
      float rule=ruled(margin-.12,.016)+.35*ruled(margin-.25,.009);
      rule+=.63*ruled(ruler,.036)*step(.12,margin)*(1.-smoothstep(.27,.34,margin));
      tone+=rule*lerp(.12,.72,top);
      if(walk||_Arena>.5) {
        [unroll]for(int k=0;k<8;k++){
          if(walk&&k>=5)continue;
          float2 v=p-_Posts[k].xy;
          float rad=walk?_Posts[k].z:.32;
          float d=length(v)-rad;
          tone*=1.-.53*exp(-abs(d)*7.)-.28*contact(v,float2(0,0),float2(-.74,.85),rad*.8);
          tone+=.27*ruled(d-.06,.008+.012*top);
          tone+=.09*exp(-12.*abs(d));
        }
      }
      float3 base=tone.xxx*float3(.97,.985,1.);
      if(walk&&_Fruit.w>.5){
        float2 fruit=p-_Fruit.xy;
        float q=length(fruit)-_Fruit.z;
        base+=float3(1.,.79,.49)*(.19*exp(-max(q,0.)*2.3)+.32*ruled(q-.125,.013));
        if(_Scent>.5) {
          float c=rcp(1.+dot(fruit,fruit)/42.);
          float level=10.*c;
          float isoline=abs(frac(level+.5)-.5)/max(fwidth(level),.002);
          base+=float3(1.,.805,.535)*(.132*c+(.16+.54*c)*(1.-smoothstep(.12,1.,isoline)));
        }
      }
      return base*smoothstep(-.03,.075,margin);
   }
   fixed4 frag(v2f i):SV_Target{
    float2 p=i.p.xz;
    if(_FerEditorial>.5)return float4(field(p,SHADOW_ATTENUATION(i)),AxialDepth(i.p));
    if(_Explore>.5) {
      float2 border=float2(15,11)-abs(p);
      float margin=min(border.x,border.y);
      float2 dp=p-_Body.xy;
      float spotlight=exp(-.027*dot(dp,dp));
      float illumination=.84+.16*spotlight;
      float2 n=p/float2(15,11);
      float3 base=lerp(float3(.29,.405,.434),float3(.153,.253,.292),saturate(.59*dot(n,n)));
      float2 grid=abs(frac(p+.5)-.5)/max(fwidth(p),float2(.002,.002));
      float2 crosshair=abs(frac(p/5.+.5)-.5)*5.;
      float minor=(1.-saturate(min(grid.x,grid.y)));
      float major=(1.-smoothstep(.045,.066,max(crosshair.x,crosshair.y)))*minor;
      base+=minor*.024+major*.14;
      float edge=abs(margin-.55);
      base+=float3(.14,.17,.17)*(1.-smoothstep(.011,.016+fwidth(edge),edge));
      base+=.08*minor*(1.-smoothstep(.05,.16,edge));
      base+=(grain(floor(p*202))-.5)*.039;
      float2 start=_Body.xy-_Body.zw*1.22;
      float2 end=_Body.xy+_Body.zw*.71;
      float ao=contact(p,start,end,.72);
      float shadow=contact(p+float2(.30,-.34),start,end,.65);
      float feet=0;
      [unroll]for(int l=0;l<6;l++){
          float2 delta=p-_Tarsi[l].xy;
          feet+=exp(-dot(delta,delta)/.008)*saturate(1.3-6*_Tarsi[l].z);
      }
      base*=1.-.26*ao-.13*shadow-.47*saturate(feet);
      [unroll]for(int k=0;k<5;k++){
          float2 v=p-_Posts[k].xy;
          float rad=_Posts[k].z;
          float d=length(v)-rad;
          base*=1.-.31*exp(-abs(d)*7.)-.21*contact(v,float2(0,0),float2(-1.1,1.3),rad*.79);
          base+=float3(.03,.075,.085)*(1.-smoothstep(.005,.018,abs(d-.101)));
      }
      float q=length(p-_Fruit.xy)-_Fruit.z;
      if(_Scent>.5 && _Fruit.w>.5) {
        // Same normalized concentration as Environment.odor, before transduction.
        float2 v=p-_Fruit.xy;
        float c=rcp(1.+dot(v,v)/42.);
        float level=10.*c;
        float isoline=abs(frac(level+.5)-.5)/max(fwidth(level),.002);
        base=lerp(base,float3(.98,.56,.13),.52*c);
        base+=float3(.32,.21,.08)*(1.-smoothstep(.18,1.15,isoline))*(.45+.55*c);
      }
      base+=_Fruit.w*float3(.118,.043,-.007)*exp(-max(q,0.)*2.2);
      base*=(.72+.28*SHADOW_ATTENUATION(i))*illumination;
      base*=.58+.42*smoothstep(-.22,.8,margin);
      float3 studio=float3(.042,.08,.105)+.056*saturate(1.+margin/5.);
      return float4(lerp(studio,base,smoothstep(-.88,-.29,margin)),AxialDepth(i.p));
    }
    float r=length(p);
    float light=exp(-.095*dot(p+float2(.7,.1),p+float2(.7,.1)));
    float3 color=lerp(float3(.102,.16,.202),float3(.54,.625,.64),light);
    float2 axis=float2(p.x,abs(p.y));
    float shadow=contact(axis,float2(1.17,.52),float2(1.63,.68),.051)
                +contact(axis,float2(-.13,1.1),float2(-.20,1.59),.058)
                +contact(axis,float2(-1.34,.84),float2(-1.77,1.18),.051);
    float occlusion=contact(p,float2(-1.1,0),float2(.78,0),.67);
    float2 d=p+float2(.42,-.46);
    float cast=contact(d,float2(-1.27,0),float2(.7,0),.61);
    float2 grids=abs(frac(p*2.+.5)-.5)/max(float2(.001,.001),fwidth(p*2));
    float grid=1.-saturate(min(grids.x,grids.y));
    float ring=abs(r-3.85);
    float tick=frac(atan2(p.y,p.x)*127.32395);
    float marking=(1.-smoothstep(.004,.012,ring))+.4*(1.-smoothstep(.035,.08,ring))*step(tick,.25);
    color+=grid*.032*(1.-smoothstep(2.,5.,r))+.1*marking;
    color+=(grain(floor(p*275))-.5)*.027;
    color*=1.-.24*occlusion-.21*cast;
    color*=1.-min(shadow*.56,.8);
    color*=.80+.20*SHADOW_ATTENUATION(i);
    if(_Arena>.5) {
      [unroll] for(int j=0;j<8;j++){
        float2 local=p-_Posts[j].xy;
        float d=length(local);
        color*=1.-.34*(1.-smoothstep(.28,.41,d))-.19*contact(local,float2(0,0),float2(-.23,.3),.30);
        color+=float3(.07,.08,.09)*(1.-smoothstep(.003,.013,abs(d-.393)));
      }
    }
    float3 v=normalize(i.p-_WorldSpaceCameraPos.xyz);
    float streak=exp(-pow((v.y+.025)*19.,2.));
    float3 backdrop=lerp(float3(.056,.09,.128),float3(.176,.26,.32),saturate(v.z*.36+.55));
    backdrop+=.062*streak+.07*pow(saturate(dot(v,normalize(float3(-.77,-.14,.63)))),7.);
    return float4(lerp(color,backdrop,smoothstep(4.5,12.,r)),AxialDepth(i.p));
   }
   ENDCG
  }
  UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
 }
}
