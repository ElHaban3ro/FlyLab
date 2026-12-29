// FlyLab. Sensorimotor bridge for the embodied preparation. Input and output
// signals are deliberately separated. The gait code sees only two amplitudes,
// one frequency and a grooming switch. Never give it a waypoint.
#include "Walker.h"
#include "Retina.h"
#include <random>
#include <sstream>
using namespace walking;
struct Spike {int step,cell;};
extern "C" {
void fw_embody(void*,unsigned);
int64_t fw_root(void*,int);
int fw_port(void*,int,int,unsigned);
int fw_rate(void*,int,double);
int fw_gain(void*,int,double);
int fw_run(void*,int,double,const Spike**);
}
namespace {
thread_local std::string fault;
enum Group { P9L, P9R, ORNL, ORNR, FootL, FootR, JOL, JOR, WalkL, WalkR,
             A1L,A1R,A2L,A2R, CleanL,CleanR, HaltL,HaltR, PNL,PNR, Labellar, EatL,EatR,
             TLAL,TLAR,MDNL,MDNR,Groups };
bool external(int g){return g<WalkL || g==Labellar || g==TLAL || g==TLAR;}
enum Disable { Smell=1, Taste=2, Drive=4, RawAL=8, NoMN=16, NoGroom=32, NoSteer=64, NoWalk=128, NoVision=256, NoRetreat=1024 };
enum Behavior { Rest, Roam, Orient, Avoid, Probe, Feed, Groom, Sated, Retreat };
constexpr double foodRadius=1.84;
struct Network {
    void* brain;
    int counts[Groups]{},size[Groups]{};
    std::vector<int> channel=std::vector<int>(138639,-1);
    std::vector<std::pair<int,int>> gain;
    std::vector<std::pair<int,int>> ports;
    double rate[Groups]{};
    const Spike* events=nullptr;
    int total=0;
    Network(const std::string& path,void* b):brain(b) {
        std::ifstream f(path+"/circuits.tsv");
        std::string line;
        std::getline(f,line);
        while(std::getline(f,line)){
            std::istringstream in(line);
            int g,i;int64_t root;std::string name;
            if(!(in>>g>>name>>i>>root)||g<0||g>=Groups||i<0||i>=138639||
               fw_root(brain,i)!=root||channel[i]!=-1)
                throw std::runtime_error("Circuit and connectome IDs disagree");
            channel[i]=g;size[g]++;
            if(external(g))ports.emplace_back(i,g);
        }
        for(int n:size)if(!n)throw std::runtime_error("Missing sensorimotor channel");
        std::ifstream file(path+"/antennal.tsv");
        std::getline(file,line);
        while(std::getline(file,line)){
            int i,n;int64_t root;std::string type;
            std::istringstream in(line);
            if(!(in>>i>>root>>type>>n)||fw_root(brain,i)!=root||n<=850)
                throw std::runtime_error("Bad AL gain record");
            gain.emplace_back(i,n);
        }
        if(gain.empty())throw std::runtime_error("Missing AL calibration");
    }
    void reset(unsigned seed,int disable) {
        fw_embody(brain,seed);
        for(auto [i,g]:ports)if(!fw_port(brain,i,g,seed))throw std::runtime_error("Input assignment failed");
        if(!(disable&RawAL))for(auto [i,n]:gain)
            if(!fw_gain(brain,i,850./n))throw std::runtime_error("AL gain failed");
        std::fill_n(counts,Groups,0);std::fill_n(rate,Groups,0.);
        total=0;events=nullptr;
    }
    void advance() {
        for(int k=0;k<Groups;k++)if(external(k))
            if(!fw_rate(brain,k,rate[k]))throw std::runtime_error("Rate outside model limits");
        total=fw_run(brain,substeps,0,&events);
        if(total<0)throw std::runtime_error("LIF failed");
        std::fill_n(counts,Groups,0);
        for(int i=0;i<total;i++){
            int g=channel[events[i].cell];
            if(g>=0)counts[g]++;
        }
    }
};
struct Sensation {
    double plume[2]{},obstruction[2]{};
    int tarsi=0,front=0;
    bool tip=false;
};
struct Environment {
    V fruit{8.4,2.5,0};
    double dust=0;
    bool food=true;
    double surface(V p)const{
        if(!food)return -1;
        const double r=p.planar(fruit)/foodRadius;
        return r<1?.024+.155*std::sqrt(1-r*r):-1;
    }
    V labellum(const Walker& w,double e)const {
        V end=w.face({1.03+.130*e,0,.744-.605*e});
        end.z=std::max(end.z,.044+std::max(0.,surface(end)));
        return end;
    }
    double odor(V p)const {
        if(!food)return 0;
        const double r=p.planar(fruit);
        // Quiescent, diffusion-like food volatile. Not airborne sucrose.
        return 1./(1.+r*r/42.);
    }
    Sensation sense(const Walker& w,double extension,Retina& retina,bool blind)const {
        Sensation s;
        s.front=w.bump & 9;
        retina.see(w,fruit,food?foodRadius:0,s.obstruction);
        if(blind)s.obstruction[0]=s.obstruction[1]=0;
        for(int side=0;side<2;side++){
            V p=w.pos(w.antenna[side]);
            s.plume[side]=odor(p);
            if(w.bump&(7<<(side*3)))s.obstruction[side]=1.;
        }
        for(int i=0;i<6;i++){
            V p=w.pos(w.feet[i]);
            if(p.z-.034<=surface(p))s.tarsi|=1<<i;
        }
        V p=labellum(w,extension);
        s.tip=p.z-.046<=surface(p);
        return s;
    }
    // Dust only clears as the distal foreleg approaches its antenna.
    void brush(const Walker& w) {
        if(w.blend<.85 || dust<=0)return;
        for(int i=0;i<2;i++){
            double gap=w.pos(w.feet[i*3]).distance(w.pos(w.antenna[i]));
            if(gap<.26)dust=std::max(0.,dust-period*1.1);
        }
    }
};
struct Controller {
    int mode=Rest,lesion=0;
    double time=0,p9Bias=0,turn=0,walk=0,halt=0,clean=0,cleanHold=0,extend=0,reach=0;
    double smellL=0,smellR=0,scent=0,slowScent=0,steerL=0,steerR=0,against=0;
    double meal=0,full=0,probe=0,probingTime=0,back=0,wander=0,cast=0,cooldown=0;
    double left=0,right=0,hz=0,footL=0,footR=0;
    int searchSide=1,avoidSide=1;
    int pressure[2]{},escapeSide=1;
    double withdrawal=0;
    std::mt19937 noise;
    void reset(int seed,int flags) {
        *this=Controller{};lesion=flags;noise.seed(seed+3109);searchSide=(seed&1)?1:-1;
    }
    double random(){return noise()/4294967296.;}
    // Sensory transduction. No coordinates, food direction, path, future
    // states or scripted motor outputs enter the controller.
    void stimulate(Network& net,const Sensation& s,double dust) {
        double* r=net.rate;
        double p=(s.plume[0]+s.plume[1])*.5;
        double contrast=(s.plume[0]-s.plume[1])/(2*p+.012);
        double base=(lesion&Smell || full>0)?0:42*std::sqrt(p);
        double diff=.82*std::tanh(64.*contrast);
        r[ORNL]=base*(1+diff);r[ORNR]=base*(1-diff);
        bool taste=!(lesion&Taste)&&full<=0;
        r[FootL]=(taste&&(s.tarsi&7))?260:0;
        r[FootR]=(taste&&(s.tarsi&56))?260:0;
        r[Labellar]=(taste&&s.tip)?200:0;
        r[JOL]=r[JOR]=(dust>0)?230:0;
        // Front touch is a physical contact in the preceding MuJoCo
        // interval. Sustained loading drives an ipsilateral ascending input.
        // There is no direct injection into the descending MDNs.
        for(int side=0;side<2;side++){
            bool touch=s.front & (1<<(3*side));
            pressure[side]=std::clamp(pressure[side]+(touch?1:-2),0,5);
            r[TLAL+side]=touch && pressure[side]>=3 ? 240.:0.;
        }
        // Tonic experimental P9 drive and a bilateral contrast interface.
        // This is an explicit bridge, not a learned or reconstructed VNC.
        double bias=clamp(p9Bias,-.96,.96);
        double drive=(lesion&Drive)?0:(cleanHold>0?0:125.);
        r[P9L]=drive*(1+bias);r[P9R]=drive*(1-bias);
        net.advance();
    }
    void decide(const Network& net,const Sensation& s) {
        const int* c=net.counts;
        time+=period;
        auto filter=[](double& value,double input,double tau){
            value+=(input-value)*(1.-std::exp(-period/tau));
        };
        filter(smellL,c[ORNL]/(period*net.size[ORNL]),.068);
        filter(smellR,c[ORNR]/(period*net.size[ORNR]),.068);
        filter(scent,(smellL+smellR)*.5,.055);
        filter(slowScent,scent,.40);
        filter(walk,(lesion&NoWalk)?0:(c[WalkL]+c[WalkR])/(2*period),.11);
        filter(steerL,(c[A2L]+.5*c[A1L])/period,.095);
        filter(steerR,(c[A2R]+.5*c[A1R])/period,.095);
        filter(footL,c[FootL],.055);filter(footR,c[FootR],.055);
        filter(halt,(c[HaltL]+c[HaltR])/(2*period),.042);
        filter(clean,(c[CleanL]+c[CleanR])/period,.055);
        if(clean>9&&!(lesion&NoGroom))cleanHold=.185;
        cleanHold=std::max(0.,cleanHold-period);
        if(halt>17 && meal<1.8)probe=std::max(probe,.17);
        probe=std::max(0.,probe-period);
        if(c[EatL]+c[EatR] && !(lesion&NoMN))reach=.23;
        reach=std::max(0.,reach-period);
        bool grooming=cleanHold>0;
        probingTime=probe>0?probingTime+period:0;
        // Only actual MN9 firing can extend the proboscis.
        filter(extend,(grooming||full>0)?0:(reach>0?1.:0.),.035);
        bool feeding=reach>0 && s.tip && net.rate[Labellar]>0 && c[Labellar]>0 && !grooming;
        if(feeding)meal+=period;
        if(meal>=1.8 && full<=0){full=5.;probe=reach=0;}
        if(full>0){full=std::max(0.,full-period);if(!full)meal=0;}
        double obstruction=std::max(s.obstruction[0],s.obstruction[1]);
        cooldown=std::max(0.,cooldown-period);back=std::max(0.,back-period);
        if(obstruction>.23){
            if(against<=0)avoidSide=s.obstruction[0]>s.obstruction[1]?-1:1;
            against=.11;
        }
        withdrawal=std::max(0.,withdrawal-period);
        if(c[MDNL]+c[MDNR]>0 && !(lesion&NoRetreat) && cooldown<=0 && !grooming && !feeding){
            // Complete an ongoing avoidance turn rather than zigzagging
            // between successive foot contacts on opposite sides.
            escapeSide=std::abs(turn)>.35?(turn>0?1:-1):
                       pressure[0]==pressure[1]?avoidSide:pressure[0]>pressure[1]?-1:1;
            back=.30;withdrawal=.66;cooldown=.72;
        }
        against=std::max(0.,against-period);
        // A fall in mean odor recruits a casting turn. Exploration in air
        // is a correlated random walk, with the same seeded noise in controls.
        wander+=-.07*wander+.16*(2*random()-1);
        if(scent+4.0<slowScent && cast<=0 && against<=0){
            cast=.40;searchSide=(smellL>smellR)?1:-1;
        }
        cast=std::max(0.,cast-period);
        double lr=(smellL-smellR)/(smellL+smellR+2.);
        bool smelling=scent>3.0;
        p9Bias=smelling?clamp(2.25*lr+.14,-1.,1.):clamp(.14+1.3*wander+.12*std::sin(7*time),-.78,.78);
        if(cast>0)p9Bias=.98*searchSide;
        if(against>0)p9Bias+=(avoidSide-p9Bias)*clamp(2.6*obstruction,0.,1.);
        if(probe>0&&!s.tip && !grooming && against<=0){
            p9Bias=clamp((footL-footR)/(footL+footR+1.)+.14,-.93,.95);
        }
        if(withdrawal>0 && !back)p9Bias=.96*escapeSide;
        // Neural readout. Actual oDN1 activity is required to walk. A DNa
        // asymmetry changes the left/right excursions, never the root pose.
        double drive=clamp(walk/14.,0.,1.);
        double da=1.35*steerL-steerR;
        double steering=clamp(da/33.,-1.,1.);
        if(against>0)steering+=(avoidSide-steering)*clamp(3.2*obstruction,0.,1.);
        if(withdrawal>0 && !back)steering=escapeSide;
        if(lesion&NoSteer)steering=0;
        filter(turn,steering,.046);
        double target=.89*std::sqrt(drive);
        if(probe>0 && !s.tip && against<=0){
            target*=probingTime<.13?.96:.59;
            if(footL>1 && footR>1 && probingTime>.12 && probingTime<.72)target=0;
            turn*=probingTime<.13?.75:1.;
        }
        if(grooming||feeding|| (s.tip&&probe>0) || (lesion&NoWalk))target=0;
        double leverage=withdrawal>0?2.:(probe>0?1.32:1.12)+clamp((obstruction-.19)*1.9,0.,.64);
        left=target*(1.-std::max(0.,leverage*turn));
        right=target*(1.-std::max(0.,-leverage*turn));
        hz=target>.01?7.2+3.1*drive:0;
        if(back>0 && target>.01 && !grooming){left=right=target;hz=-8.6;}
        mode=grooming?Groom:feeding?Feed:hz<0?Retreat:probe>0?Probe:drive<.04?Rest:
             against>0?Avoid:full>0?Sated:smelling?Orient:Roam;
    }
};
struct Animal {
    Walker w;Network net;Retina retina;
    Environment env;
    Controller policy;
    Sensation sensed;
    Animal(const std::string& path,void* b):w(path),net(path,b),retina(path,w){}
    void reset(int seed,int flags,double x,double y,double yaw){
        policy.reset(seed,flags);net.reset(seed,flags);w.reset(x,y,yaw);env.dust=0;
        sensed=env.sense(w,0,retina,flags&NoVision);
    }
    int next(){
        sensed=env.sense(w,policy.extend,retina,policy.lesion&NoVision);
        policy.stimulate(net,sensed,env.dust);
        policy.decide(net,sensed);
        w.step(policy.left,policy.right,policy.hz,policy.mode==Groom);
        env.brush(w);
        return net.total;
    }
    void report(float* a)const {
        const auto& p=policy;
        V x=w.center();V tip=env.labellum(w,p.extend);
        double fields[]={p.time,x.x,x.y,x.z,w.yaw,w.speed,w.distance,double(w.contacts),
            double(w.bump),double(sensed.tarsi),double(sensed.tip),p.extend,env.dust,double(p.mode),
            p.walk,p.steerL,p.steerR,p.halt,p.clean,p.smellL,p.smellR,p.left,p.right,p.turn,
            net.rate[ORNL],net.rate[ORNR],net.rate[P9L],net.rate[P9R],net.rate[Labellar],p.meal,
            p.full,p.p9Bias,tip.x,tip.y,tip.z,w.blend,w.pos(w.feet[0]).distance(w.pos(w.antenna[0])),
            w.pos(w.feet[3]).distance(w.pos(w.antenna[1])),sensed.plume[0],sensed.plume[1],
            net.rate[FootL],net.rate[FootR],net.rate[JOL],w.d->xmat[w.body*9+8],
            sensed.obstruction[0],sensed.obstruction[1],p.hz,env.food?foodRadius:0};
        static_assert(sizeof(fields)/sizeof(double)==48);
        for(int i=0;i<48;i++)a[i]=float(fields[i]);
        for(int i=0;i<Groups;i++)a[48+i]=float(net.counts[i]);
        a[75]=float(net.rate[TLAL]);a[76]=float(net.rate[TLAR]);
    }
};
}
#define API extern "C" __attribute__((visibility("default")))
API const char* fb_error(){return fault.c_str();}
API Animal* fb_open(const char* path,void* brain){
    try{return new Animal(path,brain);}catch(const std::exception& e){fault=e.what();return nullptr;}
}
API void fb_close(Animal* a){delete a;}
API int fb_reset(Animal* a,int seed,int flags,double x,double y,double yaw){
    try{a->reset(seed,flags,x,y,yaw);return 1;}catch(const std::exception& e){fault=e.what();return 0;}
}
API void fb_food(Animal* a,double x,double y,int present){
    a->env.fruit={x,y,0};a->env.food=present;
    double view[2];a->retina.see(a->w,a->env.fruit,present?foodRadius:0,view);
}
API void fb_retina(Animal* a,unsigned char* result){
    for(int e=0;e<2;e++)std::memcpy(result+e*Retina::facets,a->retina.eye[e].light,Retina::facets);
}
API void fb_dust(Animal* a,double amount){a->env.dust=clamp(amount,0.,1.);}
API int fb_next(Animal* a,const Spike** ptr){
    try{int n=a->next();*ptr=a->net.events;return n;}catch(const std::exception& e){fault=e.what();return -1;}
}
API void fb_report_v2(Animal* a,float* buffer){a->report(buffer);}
API void fb_pose(Animal* a,float* buffer){std::memcpy(buffer,a->w.pose,sizeof(a->w.pose));}
API const char* fb_name(Animal* a,int i){return i>=0&&i<parts?a->w.geo[i].name:nullptr;}
// The floating root (7), 87 hinge angles, six feet and the two funiculi.
// Export observations only. No user-facing API can write root coordinates.
API void fb_kinematics(Animal* a,float* values) {
    auto& w=a->w;
    for(int i=0;i<94;i++)values[i]=float(w.d->qpos[i]);
    for(int i=0;i<8;i++){
        V p=w.pos(i<6?w.feet[i]:w.antenna[i-6]);
        values[94+3*i]=float(p.x);values[95+3*i]=float(p.y);values[96+3*i]=float(p.z);
    }
    values[118]=float(w.phase);values[119]=float(w.penetration);
}
