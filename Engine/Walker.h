// Low-level leg mechanics only. No food position, target heading, neural
// state or calls that translate the animal during an episode.
#pragma once
#include <mujoco/mujoco.h>
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <fstream>
#include <memory>
#include <string>
#include <stdexcept>
#include <vector>
namespace walking {
constexpr double pi=3.141592653589793, period=.015;
constexpr int parts=69, samples=256, substeps=150, physicsSteps=2*substeps;
using std::clamp;
struct V {
    double x=0,y=0,z=0;
    V operator+(V b)const{return {x+b.x,y+b.y,z+b.z};}
    V operator-(V b)const{return {x-b.x,y-b.y,z-b.z};}
    V operator*(double k)const{return {x*k,y*k,z*k};}
    double dot(V b)const{return x*b.x+y*b.y+z*b.z;}
    double distance(V b)const { V d=*this-b;return std::sqrt(d.dot(d)); }
    double planar(V b)const{return std::hypot(x-b.x,y-b.y);}
    static V from(const double* t){return {t[0],t[1],t[2]};}
};
struct Rigid {
    char name[24];
    int index;
    double rest[12];
    // Matrices act on the baked, already posed specimen vertices.
    void matrix(const mjData* d,float* out)const {
        const double* pos=d->geom_xpos+3*index;
        const double* rot=d->geom_xmat+9*index;
        for(int r=0;r<3;r++){
            double t=pos[r];
            for(int c=0;c<3;c++){
                double a=V::from(rot+3*r).dot(V::from(rest+3+3*c));
                out[4*r+c]=float(a); t-=a*rest[c];
            }
            out[4*r+3]=float(t);
        }
    }
    V at(const mjData* d,V p)const {
        float a[12];matrix(d,a);
        return {a[0]*p.x+a[1]*p.y+a[2]*p.z+a[3],a[4]*p.x+a[5]*p.y+a[6]*p.z+a[7],
                a[8]*p.x+a[9]*p.y+a[10]*p.z+a[11]};
    }
};
struct Walker {
    std::unique_ptr<mjModel,decltype(&mj_deleteModel)> model{nullptr,mj_deleteModel};
    std::unique_ptr<mjData,decltype(&mj_deleteData)> data{nullptr,mj_deleteData};
    mjModel* m=nullptr;
    mjData* d=nullptr;
    Rigid geo[parts];
    V posts[16];
    double extent[2], lift[6], curve[samples][42],brush[2][2][7];
    int nposts=0,id[42],feet[6],antenna[2],head=0,trunk=0,ground=0,body=0;
    int legOf[128]{};
    double phase=0,amp[2]{},blend=0,brushClock=0;
    int contacts=0,bump=0;
    double speed=0,distance=0,yaw=0,penetration=0;
    V average;
    // Three subframes per 15 ms. Slow-motion display can interpolate without
    // changing the time at which the controller receives its observations.
    float pose[4][parts*12]{};
    explicit Walker(const std::string& path) {
        model.reset(mj_loadModel((path+"/animal.mjb").c_str(),nullptr));m=model.get();
        if(!m||m->nu!=48||m->nq!=94||m->ngeom>128||std::abs(m->opt.timestep*physicsSteps-period)>1e-10)
            throw std::runtime_error("Unexpected NeuroMechFly model");
        data.reset(mj_makeData(m));d=data.get();
        if(!d)throw std::runtime_error("MuJoCo allocation");
        std::ifstream in(path+"/strides.bin",std::ios::binary);
        in.exceptions(std::ios::badbit|std::ios::failbit);
        auto read=[&](auto& a){in.read(reinterpret_cast<char*>(&a),sizeof(a));};
        int h[4];read(h);nposts=h[3];
        if(h[0]!=0x31464d4e||h[1]!=parts||h[2]!=samples||nposts<0||nposts>16)
            throw std::runtime_error("Bad stride registration");
        read(extent);
        for(int i=0;i<nposts;i++)read(posts[i]);
        read(lift);read(curve);read(brush);
        for(int i=0;i<parts;i++){
            auto& g=geo[i];read(g.name);read(g.index);read(g.rest);
            if(!memchr(g.name,0,sizeof(g.name))||g.index!=geom(g.name))
                throw std::runtime_error("Incompatible CT registration");
            if(!strcmp(g.name,"Head"))head=i;
            if(!strcmp(g.name,"Thorax"))trunk=i;
        }
        for(int i=0;i<42;i++)id[i]=m->jnt_qposadr[m->actuator_trnid[2*i]];
        for(int i=0;i<6;i++){
            std::string leg=std::array<std::string,6>{"LF","LM","LH","RF","RM","RH"}[i];
            feet[i]=geom((leg+"Tarsus5").c_str());
            // LFuniculus and RFuniculus share the two-letter foreleg prefix.
            for(int g=0;g<parts;g++){
                const char* name=geo[g].name;
                if(!strncmp(name,leg.c_str(),2) && strchr("CFT",name[2]))
                    legOf[geo[g].index]=1<<i;
            }
        }
        antenna[0]=geom("LFuniculus");antenna[1]=geom("RFuniculus");
        ground=geom("ground");body=mj_name2id(m,mjOBJ_BODY,"FlyBody");
        if(body<0)throw std::runtime_error("No floating root");
    }
    int geom(const char* name)const{
        int i=mj_name2id(m,mjOBJ_GEOM,name);
        if(i<0)throw std::runtime_error(name);
        return i;
    }
    V pos(int i)const{return V::from(d->geom_xpos+3*i);}
    V center()const{return pos(geo[trunk].index);}
    V face(V local)const{return geo[head].at(d,local);}
    void snap(int frame) {
        for(int i=0;i<parts;i++)geo[i].matrix(d,pose[frame]+i*12);
    }
    void contact() {
        contacts=0;
        for(int i=0;i<d->ncon;i++){
            auto& c=d->contact[i];
            int a=c.geom[0],b=c.geom[1];
            if(a<0||b<0||c.dist>0)continue;
            if(a==ground||b==ground)contacts|=legOf[a]|legOf[b];
            else bump|=legOf[a]|legOf[b]|64;
        }
    }
    void reset(double x,double y,double bearing) {
        m->opt.noslip_iterations=0;
        mj_resetData(m,d);
        for(int i=0;i<42;i++)d->qpos[id[i]]=d->ctrl[i]=curve[samples/2][i];
        for(int i=42;i<48;i++)d->ctrl[i]=1;
        d->qpos[0]=x;d->qpos[1]=y;
        d->qpos[3]=std::cos(.5*bearing);d->qpos[6]=std::sin(.5*bearing);
        mj_forward(m,d);
        double low=1;
        for(int foot:feet)low=std::min(low,pos(foot).z);
        d->qpos[2]+=.045-low;
        // Static hold to let the feet settle. Only here may the free base
        // be initialized. All subsequent displacement is from mj_step.
        for(int k=0;k<2000;k++)mj_step(m,d);
        d->time=0;
        mj_forward(m,d);
        average=center();yaw=bearing;distance=speed=blend=brushClock=amp[0]=amp[1]=0;
        phase=.5;bump=0;penetration=0;contact();
        for(int i=0;i<4;i++)snap(i);
    }
    void step(double left,double right,double hz,bool grooming) {
        // Extra friction iterations suppress low-speed creep during the
        // long stationary, sampling and cleaning periods. The base remains free.
        m->opt.noslip_iterations=hz==0?12:0;
        std::memcpy(pose[0],pose[3],sizeof(pose[0]));
        bump=0;penetration=0;
        const double response=1.-std::sqrt(.996); // same time constant as .004 per 100 µs
        for(int s=0;s<physicsSteps;s++){
            const double dt=m->opt.timestep;
            phase+=dt*hz;phase-=std::floor(phase);
            amp[0]+=(left-amp[0])*response;
            amp[1]+=(right-amp[1])*response;
            blend=clamp(blend+(grooming?dt:-dt)/.135,0.,1.);
            if(blend>0)brushClock+=dt;else brushClock=0;
            const double wave=.5-.5*std::cos(2*pi*6.5*brushClock);
            // Shift the two supporting pairs into stance before lifting
            // the forelegs, or the thorax pitches onto the front femurs.
            // Both targets are samples from the measured 256-point cycle.
            constexpr double release=.45;
            const double pre=clamp(blend*2.,0.,1.),balance=pre*pre*(3.-2.*pre);
            const double u=clamp((blend-release)/(1.-release),0.,1.);
            const double smooth=u*u*(3.-2.*u);
            for(int l=0;l<6;l++){
                const int side=l/3;
                double f=phase+((l&1)?.5:0);
                if(f>=1)f-=1;
                // Reverse the order inside each contact and swing interval
                // on the inner tripod when pivoting around a close obstacle.
                if(amp[side]<0){f=lift[l]-f;if(f<0)f+=1;}
                int a=int(f*samples),b=(a+1)%samples;
                const double r=f*samples-a;
                for(int j=l*7;j<l*7+7;j++){
                    double q=curve[a][j]+r*(curve[b][j]-curve[a][j]);
                    double neutral=curve[samples/2][j];
                    double drive=neutral+std::abs(amp[side])*(q-neutral);
                    if(l%3==0 && smooth>0) {
                        double target=(1-wave)*brush[side][0][j%7]+wave*brush[side][1][j%7];
                        drive+=smooth*(target-drive);
                    }
                    if(l%3!=0 && balance>0)drive+=balance*(curve[l%3==1?96:112][j]-drive);
                    d->ctrl[j]=drive;
                }
                d->ctrl[l+42]=(blend>release&&l%3==0)?0:(std::abs(amp[side])<.06||f>=lift[l])?1:0;
            }
            mj_step(m,d);
            contact();
            for(int k=0;k<d->ncon;k++)
                penetration=std::max(penetration,-d->contact[k].dist);
            constexpr int stride=physicsSteps/3;
            if((s+1)%stride==0)snap((s+1)/stride);
        }
        // mj_step leaves positions at the preceding substep. Update the
        // observations at this boundary without integrating another tick.
        // geom_xpos/xmat are computed by mj_fwdPosition.
        mj_fwdPosition(m,d);contact();snap(3);
        V next=average+(center()-average)*.23;
        double ds=next.planar(average);
        speed+=.22*(ds/period-speed);distance+=ds;average=next;
        const double* R=d->xmat+9*body;
        yaw=std::atan2(R[3],R[0]);
        if(!std::isfinite(yaw)||R[8]<.35 || center().z<.38 || center().z>2.4 ||
           d->warning[mjWARN_BADQPOS].number || d->warning[mjWARN_BADQACC].number)
            throw std::runtime_error("Inestabilidad de la postura. Reinicia la prueba.");
    }
};
}
