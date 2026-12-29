// FlyLab, direct time stepping of Shiu et al.'s LIF system.
// Values stored relative to rest in mV; the integration interval is 0.1 ms.
// Inputs are scheduled after threshold testing in the same order as Brian2.
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <memory>
#include <random>
#include <stdexcept>
#include <vector>
#include <fcntl.h>
#include <sys/file.h>
#include <unistd.h>

namespace {
using std::vector;
constexpr int N = 138639, M = 15091983;
constexpr int Delay = 18, Refractory = 22;
constexpr double Weight = .275;
struct Spike { int step, neuron; };
// Extra inputs exist only in the embodied preparation. Each has its own
// random stream so a sensory ablation cannot change the draws on P9.
struct Port {
    int cell, channel;
    std::mt19937 engine;
    double uniform() {
        const uint32_t u=engine()>>5, v=engine()>>6;
        return (u*67108864.+v)/9007199254740992.;
    }
};
struct State { double v, g, scale=1.; int available, updated; bool tracked, receptor; };
struct File {
    std::unique_ptr<FILE, decltype(&fclose)> f;
    explicit File(const char* path) : f(fopen(path,"rb"), fclose) {
        if (!f) throw std::runtime_error("Cannot open network.fw");
    }
    template<typename T> void read(T* p, size_t n) {
        if (fread(p, sizeof(T), n, f.get()) != n) throw std::runtime_error("Truncated network");
    }
};
struct Fly {
    vector<int> row, post;
    vector<int16_t> weight;
    vector<int64_t> roots;
    int target[23];
    int receptors[21], count=21;
    vector<State> state;
    vector<int> active;
    std::array<vector<int>, Delay+1> queue;
    vector<Spike> output;
    vector<Port> ports;
    // In the long-running preparation skip a cell until its next input if
    // even its analytic upper voltage bound is below threshold. The fixed
    // assays always follow the original Brian2 order of operations.
    static constexpr int Table = 8192;
    double decayV[Table],decayG[Table];
    void age(State& s,int time) const {
        int n=time-s.updated;
        if(n<=0)return;
        if(s.g || s.v) {
            double A=n<Table?decayV[n]:std::exp(-.005*n);
            double B=n<Table?decayG[n]:std::exp(-.02*n);
            s.v=s.v*A+s.g*((A-B)/3.); s.g*=B;
        }
        s.updated=time;
    }
    double voltage(int i) const {
        State s=state[i];
        if(!ports.empty())age(s,t);
        return s.v-52.;
    }
    double rate[32]{};
    std::mt19937 rng;
    int t=0, excluded=-1;
    const double a=std::exp(-.1/20.), b=std::exp(-.1/5.), c=(a-b)/3.;
    explicit Fly(const char* path) {
        File f(path);
        int head[4]; f.read(head,4);
        if (head[0]!=0x31305746 || head[1]!=783 || head[2]!=N || head[3]!=M)
            throw std::runtime_error("Unexpected network format");
        f.read(target,23);
        roots.resize(N); row.resize(N+1); post.resize(M); weight.resize(M);
        f.read(roots.data(),N); f.read(row.data(),N+1);
        f.read(post.data(),M); f.read(weight.data(),M);
        for (int k:target) if (k<0 || k>=N) throw std::runtime_error("Invalid receptor");
        if (row[0] || row[N]!=M || !std::is_sorted(row.begin(),row.end()) ||
            std::any_of(post.begin(),post.end(),[](int k){return k<0 || k>=N;}))
            throw std::runtime_error("Invalid CSR");
        active.reserve(N);
        for(int i=0;i<Table;i++){decayV[i]=std::exp(-.005*i);decayG[i]=std::exp(-.02*i);}
        selectInputs(0x1fffff,42);
    }
    // PoissonInput, PoissonInput_1, PoissonInput_10, ... in Brian2.
    // The subset retains its original relative order before object naming.
    bool selectInputs(unsigned mask, uint32_t seed) {
        if (!mask || (mask >> 21)) return false;
        int selected[21]; count=0;
        for (int i=0;i<21;i++) if ((mask>>i)&1u) selected[count++]=target[i];
        static constexpr int order[]={0,1,10,11,12,13,14,15,16,17,18,19,2,20,3,4,5,6,7,8,9};
        int dst=0;
        for(int k:order) if (k<count) receptors[dst++]=selected[k];
        reset(seed);
        return true;
    }
    void reset(uint32_t seed) {
        t=0; excluded=-1; rng.seed(seed);
        ports.clear();
        std::fill_n(rate,32,0.);
        state.assign(N,State{});
        for(int i=0;i<count;i++) state[receptors[i]].receptor=true;
        for(auto& q:queue) q.clear();
        active.clear(); output.clear();
    }
    // Same conversion to 53 random bits as numpy.random.RandomState.
    double uniform() {
        const uint32_t u=rng()>>5, v=rng()>>6;
        return (u*67108864.+v)/9007199254740992.;
    }
    void touch(int i,State& s) {
        if (!s.tracked) { active.push_back(i); s.tracked=true; }
    }
    void step(double cutoff) {
        const bool dynamic=!ports.empty();
        auto& spikes=queue[t%(Delay+1)];
        spikes.clear();
        int kept=0;
        for(int i:active){
            State& s=state[i];
            if(t<s.available){ s.tracked=false; continue; }
            s.v=a*s.v+c*s.g;
            s.g*=b;
            s.updated=t+1;
            if(s.v>7.){
                s.v=s.g=0;
                s.available=t+(s.receptor?1:Refractory);
                s.tracked=false;
                spikes.push_back(i);
            }else if(dynamic && std::max(0.,s.v)+std::max(0.,s.g)/3. < 6.99999999) {
                s.tracked=false;
            }else{
                active[kept++]=i;
            }
        }
        active.resize(kept);
        std::sort(spikes.begin(),spikes.end());
        for(int i:spikes) output.push_back({t,i});
        for(int i:queue[(t+1)%(Delay+1)]) {
            for(int p=row[i],end=row[i+1];p<end;p++){
                if(p==excluded)continue;
                int j=post[p]; State& dest=state[j];
                if(t<dest.available) continue; // g is "unless refractory"
                if(dynamic && !dest.tracked)age(dest,t+1);
                dest.g+=weight[p]*Weight*dest.scale;
                touch(j,dest);
            }
        }
        // Network orders PoissonInput objects by name, and skips draws for
        // cells reset during this very step. No direct input goes to MN9.
        // A withdrawn capillary disables the Poisson sources. No random
        // numbers are consumed until the next contact, as with active=False.
        for(int idx=0;cutoff<1. && idx<count;idx++){
            int j=receptors[idx]; State& s=state[j];
            if(t>=s.available && uniform()>cutoff){
                if(dynamic && !s.tracked)age(s,t+1);
                s.v+=250*Weight; touch(j,s);
            }
        }
        for(auto& port:ports) {
            const double p=rate[port.channel];
            if(p==0)continue;
            auto& s=state[port.cell];
            if(port.uniform()<p && t>=s.available){
                if(!s.tracked)age(s,t+1);
                s.v+=250*Weight; touch(port.cell,s);
            }
        }
        ++t;
    }
};
}
#define API extern "C" __attribute__((visibility("default")))
// The OS drops the advisory lock even if the player crashes. The lock file
// is shared between test and production bundles, never by the Python solver.
API int fw_claim(const char* path) {
    int fd=open(path,O_RDWR|O_CREAT|O_CLOEXEC|O_NOFOLLOW,0600);
    if (fd<0) return -2;
    if(flock(fd,LOCK_EX|LOCK_NB)==0) return fd;
    close(fd);
    return -1;
}
API void fw_release(int fd){if(fd>=0)close(fd);}
API void* fw_open(const char* path) {
    try { return new Fly(path); } catch(...) {return nullptr;}
}
API void fw_close(Fly* f) {delete f;}
API void fw_reset(Fly* f,unsigned seed){ f->reset(seed); }
API int fw_inputs(Fly* f,unsigned mask,unsigned seed){return f && f->selectInputs(mask,seed);}
API void fw_embody(Fly* f,unsigned seed){f->count=0;f->reset(seed);}
API int64_t fw_root(Fly* f,int i){return f && i>=0 && i<N?f->roots[i]:-1;}
API int fw_port(Fly* f,int i,int channel,uint32_t seed) {
    if(!f || f->t || i<0 || i>=N || channel<0 || channel>=32 || f->state[i].receptor)return 0;
    f->ports.push_back({i,channel,std::mt19937(seed ^ (0x9e3779b9u*(i+1)))});
    f->state[i].receptor=true;
    return 1;
}
API int fw_rate(Fly* f,int channel,double hz) {
    if(!f || channel<0 || channel>=32 || !(hz>=0 && hz<=500))return 0;
    f->rate[channel]=hz*.0001;
    return 1;
}
API int fw_gain(Fly* f,int i,double scale) {
    if(!f || f->ports.empty() || f->t || i<0 || i>=N || !(scale>=0 && scale<=1))return 0;
    f->state[i].scale=scale;
    return 1;
}
API int fw_exclude(Fly* f,int edge) {
    if(!f || f->t!=0 || edge<0 || edge>=M)return 0;
    f->excluded=edge;
    return 1;
}
API int fw_run(Fly* f,int steps,double hz,const Spike** spikes) {
    if (!f || !spikes || steps<1 || steps>10000 || !(hz>=0 && hz<=500)) return -1;
    f->output.clear();
    for(int i=0;i<steps;i++)f->step(1.-hz*.0001);
    *spikes=f->output.data();
    return int(f->output.size());
}
API int fw_step(Fly* f){return f->t;}
API double fw_voltage(Fly* f,int i){return i>=0 && i<N?f->voltage(i):0;}
API int fw_connections(Fly* f,int i,int* dst,int* weights,int* edge,int maxCount,int incoming) {
    if(!f || i<0 || i>=N) return -1;
    int count=0;
    for(int j=incoming?0:i;j<(incoming?N:i+1);j++){
        for(int k=f->row[j];k<f->row[j+1];k++){
            if(incoming && f->post[k]!=i)continue;
            if(count<maxCount){dst[count]=incoming?j:f->post[k];weights[count]=f->weight[k];edge[count]=k;}
            ++count;
        }
    }
    return count;
}
