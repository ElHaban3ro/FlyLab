#pragma once
#include "Walker.h"
namespace walking {
// FlyGym eye frame and ommatidial centroids. A geometric visibility sensor:
// this is neither a photoreceptor spike simulation nor a route planner.
struct Retina {
    static constexpr int facets=721, sectors=8;
    struct Eye {
        V offset,ray[facets];
        int sector[facets];
        float uv[facets][2];
        unsigned char light[facets]{};
    } eye[2];
    int headBody;
    Retina(const std::string& path,const Walker& w):headBody(w.m->geom_bodyid[w.geo[w.head].index]) {
        static_assert(sizeof(V)==3*sizeof(double));
        std::ifstream f(path+"/retina.bin",std::ios::binary);
        f.exceptions(std::ios::failbit|std::ios::badbit);
        auto read=[&](auto& item){f.read(reinterpret_cast<char*>(&item),sizeof(item));};
        int h[2];read(h);
        if(h[0]!=0x31455945 || h[1]!=facets)throw std::runtime_error("Incompatible retina");
        for(int i=0;i<2;i++){
            auto& e=eye[i];read(e.offset);read(e.ray);read(e.uv);
            for(int k=0;k<facets;k++){
                auto a=e.ray[k];
                if(std::abs(a.dot(a)-1.)>1e-5)throw std::runtime_error("Invalid eye ray");
                double angle=std::atan2(i?-a.y:a.y,a.x);
                e.sector[k]=angle>=0&&angle<.14*sectors?int(angle/.14):-1;
            }
        }
    }
    // Ray against the bounded plate, its rim and five finite cylinders.
    // Controller gets a silhouette, never the distances or the food colour.
    static unsigned char sample(const Walker& w,V origin,V v,V food,double radius) {
        constexpr double height=2.5;
        double edge=1000;
        if(std::abs(v.x)>1e-8)edge=(std::copysign(w.extent[0],v.x)-origin.x)/v.x;
        if(std::abs(v.y)>1e-8)edge=std::min(edge,(std::copysign(w.extent[1],v.y)-origin.y)/v.y);
        double z=origin.z+edge*v.z;
        if(z>=0 && z<=height)return 2;
        double end=(v.z<0?-origin.z:height-origin.z)/v.z;
        double n=v.x*v.x+v.y*v.y;
        for(int k=0;k<w.nposts;k++){
            V post=w.posts[k];
            double x=post.x-origin.x,y=post.y-origin.y;
            double u=clamp((x*v.x+y*v.y)/std::max(n,1e-12),0.,std::max(0.,end));
            x-=u*v.x;y-=u*v.y;
            if(x*x+y*y<post.z*post.z)return 2;
        }
        if(v.z>=0)return 0;
        V foot=origin+v*end;
        if(radius>0 && foot.planar(food)<radius)return 3;
        return 1;
    }
    void see(const Walker& w,V food,double radius,double out[2]) {
        const double *m=w.d->xmat+headBody*9;
        auto rotate=[&](V v){return V{v.dot(V::from(m)),v.dot(V::from(m+3)),v.dot(V::from(m+6))};};
        for(int i=0;i<2;i++){
            auto& e=eye[i];
            V center=V::from(w.d->xpos+headBody*3)+rotate(e.offset);
            double lower[sectors],upper[sectors];
            std::fill_n(lower,sectors,1.);std::fill_n(upper,sectors,-1.);
            for(int k=0;k<facets;k++){
                auto v=e.ray[k];
                auto shade=e.light[k]=sample(w,center,rotate(v),food,radius);
                int j=e.sector[k];
                if(j<0 || shade!=2)continue;
                lower[j]=std::min(lower[j],v.z);
                upper[j]=std::max(upper[j],v.z);
            }
            out[i]=0;
            for(int j=0;j<sectors;j++){
                // Apparent vertical extent in each forward sector. Give
                // central looming objects greater weight than lateral ones.
                double h=.5*(upper[j]-lower[j]);
                if(h>.27)out[i]=std::max(out[i],clamp((1.-.27/h)*1.58,0.,1.)*(1.-.085*j));
            }
        }
    }
};
}
