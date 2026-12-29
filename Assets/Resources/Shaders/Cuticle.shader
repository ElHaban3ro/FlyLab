Shader "FlyLab/Cuticle" {
 Properties {
  _Base("Pigment",Color)=(.6,.4,.2,1)
  _Kind("0 Thorax 1 Eye 2 Abdomen 3 Legs 4 Hairs 5 Labellum",Float)=0
  _Bounds("Axis range",Vector)=(0,1,0,0)
 }
 SubShader {
  Tags {"RenderType"="Opaque"}
  Pass {
   Tags {"LightMode"="ForwardBase"}
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile_fwdbase nolightmap nodynlightmap nodirlightmap novertexlight
   #include "UnityCG.cginc"
   #include "AutoLight.cginc"
   #include "MacroDepth.cginc"
   float4 _Base, _Bounds;
   float _Kind, _Window, _Peripheral, _FerEditorial;
   sampler2D _Structure, _Activity;
   float4x4 _HeadUV;
   struct v2f {float4 pos:SV_POSITION; float3 n:TEXCOORD0; float3 w:TEXCOORD1; float3 p:TEXCOORD2; SHADOW_COORDS(3) float3 uv:TEXCOORD4;};
   v2f vert(appdata_base v){
    v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.n=UnityObjectToWorldNormal(v.normal);
    o.p=v.vertex.xyz;o.w=mul(unity_ObjectToWorld,v.vertex).xyz;
    o.uv=mul(_HeadUV,float4(o.w,1.)).xyw;
    TRANSFER_SHADOW(o)
    return o;
   }
   float hash(float3 p){
    p=frac(p*float3(.1031,.1030,.0973)); p+=dot(p,p.yxz+33.33);return frac((p.x+p.y)*p.z);
   }
   float noise(float3 p){
    float3 u=frac(p),i=floor(p);
    u=u*u*(3.-2.*u);
    return lerp(lerp(lerp(hash(i),hash(i+float3(1,0,0)),u.x),
                     lerp(hash(i+float3(0,1,0)),hash(i+float3(1,1,0)),u.x),u.y),
                lerp(lerp(hash(i+float3(0,0,1)),hash(i+float3(1,0,1)),u.x),
                     lerp(hash(i+float3(0,1,1)),hash(i+1),u.x),u.y),u.z);
   }
   float2 facet(float2 uv) {
    float2 cell=float2(1,1.73205);
    float2 a=frac(uv/cell+.5)*cell-.5*cell;
    float2 b=frac(uv/cell)*cell-.5*cell;
    return dot(a,a)<dot(b,b)?a:b;
   }
   fixed4 frag(v2f i,fixed face:VFACE):SV_Target {
    float3 p=i.p, n=normalize(i.n)*(face<0?-1:1);
    float3 v=normalize(_WorldSpaceCameraPos-i.w);
    if(dot(n,v)<0)n=-n;
    float3 light=normalize(float3(.42,.81,-.56));
    float3 halfDir=normalize(light+v);
    float3 pigment=_Base.rgb;
    float specular=.115,power=39;
    float grain=noise(p*float3(79,151,138));
    float m=noise(p*17);
    float3 highlight=float3(1,.91,.78);
    float shade=1, iridescence=.28;
    if(_Kind==1){
     // Equidistant facets on a locally ellipsoidal eye.
     float3 d=normalize((p-float3(.75,1.28,sign(p.z)*.175))*float3(1.18,1,1));
     float2 uv=float2(atan2(d.x,abs(d.z)),asin(clamp(d.y,-1.,1.)))*17.;
     float2 xy=facet(uv);
     float r=length(xy);
     float shell=saturate(.5+dot(d,float3(.32,.46,-.6)*float3(1,1,-sign(p.z))));
     pigment=lerp(float3(.155,.009,.006),float3(.734,.104,.036),shell);
     pigment*=.93+.075*grain-.28*smoothstep(.37,.55,r)+.07*(1-r);
     n=normalize(lerp(n,UnityObjectToWorldNormal(d),.38)+mul((float3x3)unity_ObjectToWorld,float3(xy.x,xy.y,0))*.235);
     specular=.54;power=54;highlight=float3(1,.91,.79);iridescence=.36;
    }else if(_Kind==2){
     float u=(p.x-_Bounds.x)/(_Bounds.y-_Bounds.x);
     float dorsal=saturate((n.y+.9)*.75);
     float band=smoothstep(.36,.43,u+.10*abs(p.z)+.025*(m-.5));
     float seam=smoothstep(.92,.98,u);
     pigment=lerp(float3(.14,.079,.047),pigment,band);
     pigment*=lerp(1.,.59,seam);
     pigment*=lerp(1.2,.88,dorsal);
     pigment*=.8+.25*m+.15*grain;specular=.17;
    }else if(_Kind==0){
     float streak=noise(float3(p.x*5,p.y*28,p.z*28));
     pigment*=.70+.20*grain+.18*streak+.21*m;
     pigment*=lerp(float3(.61,.48,.45),float3(1.14,1.1,1),smoothstep(.92,1.73,p.y));
     specular=.18;
    }else if(_Kind==3){
     pigment*=.64+.16*grain+.25*m+.23*saturate(1-p.y);
     specular=.29;power=41;iridescence=.42;
    }else if(_Kind==4){
     specular=.055;iridescence=.12;
    }else if(_Kind==6){
     float ridges=smoothstep(.53,1.,sin(p.y*66.+p.x*p.x*14.));
     pigment*=.84+.13*grain+.13*ridges;
     specular=.32;power=58;
    }else {
     pigment*=.77+.17*m+.09*grain;
     specular=.19;power=58;
    }
    float shadow=SHADOW_ATTENUATION(i);
    float atten=.38+shadow*.62;
    float diff=saturate(.29+.71*dot(n,light));
    float spec=pow(saturate(dot(n,halfDir)),power);
    float fres=pow(1.-saturate(dot(v,n)),3.);
    float rim=saturate(dot(n,normalize(float3(-.56,.86,.58))));
    float3 ambient=lerp(float3(.29,.23,.19),float3(.46,.47,.48),n.y*.5+.5);
    float3 result=pigment*(ambient+atten*diff*float3(.78,.69,.63));
    result+=spec*highlight*specular*atten;
    float3 ref=reflect(-v,n);
    float softbox=pow(saturate(dot(ref,normalize(float3(-.31,.59,-.77)))),30.);
    float blueRim=pow(saturate(dot(ref,normalize(float3(-.35,.81,.42)))),16.);
    result+=specular*(softbox*float3(.76,.85,.90)+blueRim*float3(.49,.65,.8));
    if(_Kind==1){
      float3 eyeDir=normalize((p-float3(.75,1.28,sign(p.z)*.175))*float3(1.18,1,1));
      float3 mirror=reflect(-v,normalize(lerp(UnityObjectToWorldNormal(eyeDir),n,.13)));
      float shine=smoothstep(.934,.99,dot(mirror,normalize(float3(-.29,.76,-.57))));
      result+=float3(.54,.54,.51)*shine;
    }
    result=lerp(result,dot(result,float3(.299,.587,.114)).xxx,.11);
    result+=fres*(iridescence*rim*float3(.72,.87,1)+.07);
    result+=pow(rim,4.)*iridescence*float3(.48,.48,.46);
    if(_FerEditorial>.5) {
      // Silver on carbon. Keep the CT microstructure, cuticular bands and
      // the ommatidial facets. Light glances across the silhouette.
      float density=dot(pigment,float3(.32,.56,.12));
      float ceramic=smoothstep(.055,.64,density);
      float shaped=.21+.68*diff*atten+.08*max(0.,n.y);
      float grey=shaped*(.23+.68*ceramic)+.13*rim;
      if(_Kind==1) grey=.043+.25*density+.053*diff+.07*grain;
      else if(_Kind==3)grey=shaped*(.44+.46*ceramic);
      else if(_Kind==4)grey=.14+.47*diff;
      else if(_Kind==5)grey=shaped*(.34+.65*ceramic);
      float contour=pow(1.-saturate(dot(n,v)),4.2);
      grey+=contour*lerp(.46,.83,rim)+pow(rim,7.)*.21;
      grey+=spec*specular*atten+.74*specular*(softbox+blueRim);
      if(_Kind==1)grey+=.34*smoothstep(.47,.92,result.g);
      grey*=.957+.08*grain;
      // Soft shoulder to preserve high-key facets and the hairs on the thorax.
      grey=min(grey,.74)+.26*(1.-exp(-3.85*max(0.,grey-.74)));
      result=grey*float3(.997,.992,.98);
      if(_Kind==5&&_Base.g>.7)result=float3(1.,.80,.43)*(.73+.39*grey);
    }
    result*=.6+.4*smoothstep(0.,.2,i.w.y);
    float depth=AxialDepth(i.w);
    if(_Window>.001 && (_Peripheral<.5 || (p.x>.51 && p.y>.958 && abs(p.z)<.48))){
     float2 uv=.5+.5*i.uv.xy/i.uv.z;
     #if UNITY_UV_STARTS_AT_TOP
       uv.y=1.-uv.y;
     #endif
     float3 anatomy=tex2D(_Structure,uv).rgb;
     float3 haze=tex2Dlod(_Structure,float4(uv,0.,5.35)).rgb;
     float3 local=tex2Dlod(_Structure,float4(uv,0.,2.85)).rgb;
     float3 signal=tex2D(_Activity,uv).rgb;
     float3 glow=tex2Dlod(_Activity,float4(uv,0.,3.3)).rgb;
     float3 scatter=tex2Dlod(_Activity,float4(uv,0.,5.15)).rgb;
     float3 tissue=1.-exp(-max(0.,anatomy-.61*local)*.95-haze*.049);
     float3 fire=signal+.22*glow+.045*scatter;
     float lumen=max(fire.r,max(fire.g,fire.b));
     float3 emission=fire/max(.001,lumen)*(1.-exp(-.91*lumen));
     // Smooth transmittance from the length of the viewing chord through
     // the cranium. The shape of a spike must never change the aperture.
     float3 axes=float3(.24,.265,.427);
     float3 q=(p-float3(.708,1.321,-.006))/axes;
     float3 ray=normalize(mul((float3x3)unity_WorldToObject,v)/axes);
     float chord=length(q-ray*dot(q,ray));
     float window=1.-smoothstep(.45,1.11,chord);
     float density=smoothstep(.02,.72,haze.b);
     float3 glassTint=_Kind==1?float3(.32,.07,.069):float3(.14,.38,.53);
     float3 glass=float3(.014,.042,.078)+glassTint*(.023+.31*fres);
     glass+=result*lerp(.21,.061,density);
     glass+=.08*blueRim+.112*spec+.052*softbox+.013*diff;
     glass+=float3(.022,.081,.124)*saturate(haze.b*.48);
     if(_FerEditorial>.5) {
       glass=.017+.04*fres+.065*diff+.08*blueRim+.12*spec+.06*softbox+.096*result;
       tissue=dot(tissue,float3(.13,.49,.38))*float3(1.29,1.32,1.37);
     }
     float amount=_Peripheral>.5?smoothstep(.082,.72,window):lerp(.11,1.,window);
     float3 inside=lerp(result,glass,amount);
     inside+=tissue*lerp(float3(.64,.89,1.),1.,_FerEditorial);
     inside=inside*(1.-.8*saturate(lumen))+emission;
     result=lerp(result,inside,_Window);
     depth=lerp(depth,.5,_Window*max(window,step(_Peripheral,.5)));
    }
    return fixed4(result,depth);
   }
   ENDCG
  }
  UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
 }
}
