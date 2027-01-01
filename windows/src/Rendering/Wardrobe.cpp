// MIU studio wardrobe. Local unit is 100 mm, +Y up, +Z faces the viewer.
#define NOMINMAX
#include "Wardrobe.h"
#include <algorithm>
#include <cmath>
#include <wrl/client.h>
#include "tailor.h"
#include "weave.h"

using Microsoft::WRL::ComPtr;
namespace Miu {
namespace {
using P=Point;
constexpr float pi=3.14159265f, tau=2*pi;
constexpr unsigned pearl=0,metal=1,lens=2,hide=3,knit=4,gingham=5,stars=6,satin=7,lace=8,gauze=9,
    plaid=10,jewel=11,canvas=12,velvet=13,enamel=14,rib=15,brushed=16,led=17,crystalCut=18,
    hornGold=19,fleece=20,brocade=21,earPlate=22,bellGold=23,earCup=24,shearling=25,pom=26,lacquer=27,woolYarn=28,bronze=29,lock=30,floss=31,couching=32;
constexpr unsigned ivory=0xFFF3E3,gold=0xF2B85D,silver=0xE5E1F7,berry=0xD32949,leaf=0x689552;
P operator+(P a,P b){return {a.x+b.x,a.y+b.y,a.z+b.z};}
P operator-(P a,P b){return {a.x-b.x,a.y-b.y,a.z-b.z};}
P operator*(P a,float f){return {a.x*f,a.y*f,a.z*f};}
P product(P a,P b){return {a.x*b.x,a.y*b.y,a.z*b.z};}
P mix(P a,P b,float t){return a+(b-a)*t;}
P cross(P a,P b){return {a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x};}
float dot(P a,P b){return a.x*b.x+a.y*b.y+a.z*b.z;}
float len(P a){return sqrtf(dot(a,a));}
P unit(P a){return a*(1/std::max(1e-6f,len(a)));}
P limit(P a,float r){float d=len(a);return d<r?a:a*(r/d);}
float clamp(float a,float s=0,float t=1){return std::max(s,std::min(a,t));}
P tilt(P a,float angle){float s=sinf(angle),c=cosf(angle);return {a.x*c-a.y*s,a.x*s+a.y*c,a.z};}
unsigned rgba(unsigned c,unsigned a=255){return (a<<24)|((c&255)<<16)|(c&65280)|(c>>16);}
unsigned rgb(const float* a){return (unsigned(a[0]*255+.5f)<<16)|(unsigned(a[1]*255+.5f)<<8)|unsigned(a[2]*255+.5f);}

struct Vertex { P p,n; float u,v; unsigned color,tag; };
struct Triangle { unsigned a,b,c; };
struct Fabric {
    unsigned dye,type;
    unsigned alpha=255;
};
struct Collision {
    P center,radius;
    void push(P& p,float pad) const {
        P r=radius+P{pad,pad,pad};
        P d=p-center;
        if(fabsf(d.y)>r.y||fabsf(d.x)>r.x||fabsf(d.z)>r.z)return;
        P q={d.x/r.x,d.y/r.y,d.z/r.z};
        float v=dot(q,q);
        if(v<1)p=center+d*(1/sqrtf(std::max(.0001f,v)));
    }
};
struct Mesh {
    std::vector<Vertex> vertices,roots;
    // Keep the rigid festival headpiece at the start of each buffer. Its trim,
    // wool roots and carved horns only change with the cut, dye or detail level.
    struct Hood {
        int style=0,segments=0;
        unsigned color=0;
        float density=0;
        size_t vertices=0,triangles=0,roots=0;
    } hoodCache;
    float density=0;
    std::vector<Triangle> solid,clear;
    Cloth* cloth=nullptr;
    const float* data=nullptr;
    unsigned offset=0,part=0;
    int steps=0,segments=0;
    bool fresh=false;
    int glasses=0,cape=0,shirt=0,hat=0,neck=0,capestyle=0,shirtstyle=0;
    unsigned frame=0,mantle=0,clothColor=0,hatColor=0,trim=0;
    static constexpr int maxSteps=32;
    P force[maxSteps]{},gust[maxSteps]{},twist{};
    float clock=0,physics=0;
    int ring(int n) const {return std::max(6,n*segments/24);}
    void triangles(unsigned i,unsigned stride,bool translucent){
        auto& ids=translucent?clear:solid;
        ids.push_back({i,i+1,i+stride});
        ids.push_back({i+1,i+stride+1,i+stride});
    }
    // Fix the roots in the parameter space of the cloth, so they follow the same
    // folds between frames. The vertex shader grows a curved ribbon at each root.
    void groom(unsigned first,int cols,int rows,int count,float length){
        int n=int(count*density);
        unsigned x=25799,y=118505;
        for(int i=0;i<n;i++){
            x+=3242174889u;y+=2447445414u;
            float u=((x>>8)*.000000059604645f)*cols,v=((y>>8)*.000000059604645f)*rows;
            int a=std::min(int(u),cols-1),b=std::min(int(v),rows-1);
            u-=a;v-=b;
            unsigned k=first+b*(cols+1)+a;
            const auto& p=vertices[k];
            const auto& r=vertices[k+cols+1];
            auto bilinear=[&](P Vertex::*field){
                return mix(mix(p.*field,vertices[k+1].*field,u),mix(r.*field,vertices[k+cols+2].*field,u),v);
            };
            roots.push_back({bilinear(&Vertex::p),unit(bilinear(&Vertex::n)),float(i),length,p.color,p.tag|128u});
        }
    }
    // Sample a continuous surface and estimate smooth tangents across seams.
    template<typename Eval>
    void grid(int cols,int rows,Fabric f,Eval point,float uWidth,float vHeight,bool wrap=true){
        unsigned first=(unsigned)vertices.size(),stride=cols+1;
        unsigned color=rgba(f.dye,f.alpha);
        for(int j=0;j<=rows;++j){
            for(int i=0;i<=cols;++i){
                float u=float(i)/cols,v=float(j)/rows;
                vertices.push_back({point(u,v),{},u*uWidth,v*vHeight,color,(part<<8)|f.type});
            }
        }
        for(int j=0;j<=rows;++j){
            for(int i=0;i<=cols;++i){
                unsigned k=first+j*stride+i;
                auto& v=vertices[k];
                P dx=vertices[i<cols?k+1:(wrap?k-cols+1:k)].p-vertices[i?k-1:(wrap?k+cols-1:k)].p;
                P dy=vertices[j<rows?k+stride:k].p-vertices[j?k-stride:k].p;
                v.n=unit(cross(dx,dy));
                if(dot(v.n,v.n)<.25f)v.n=unit(v.p-vertices[j?first:first+rows*stride].p);
                if(i<cols&&j<rows)triangles(k,stride,f.alpha<255);
            }
        }
    }
    void egg(P center,P radius,Fabric f,float slant=0){
        int n=ring(radius.x+radius.y>.39f?28:radius.x+radius.y>.16f?18:12);
        if((part==9&&hat>=8)||(part==10&&neck>=8))n=radius.x>=.14f?64:radius.x>=.036f?28:n;
        grid(n,n/2,f,[&](float u,float v){
            float a=u*tau,b=(v-.5f)*3.1405f;
            return center+tilt(product(radius,P{sinf(a)*cosf(b),sinf(b),cosf(a)*cosf(b)}),slant);
        },radius.x*tau,radius.y*pi);
    }
    // Parallel frames for piping, straps, cables and stitches.
    template<typename Path>
    void pipe(int count,Path path,float radius,Fabric f,bool loop=false,int sides=6){
        P last{};float arc=0;
        unsigned first=(unsigned)vertices.size();
        P axis{};
        for(int i=0;i<=count;i++){
            float t=float(i)/count;
            P p=path(t),d=unit(path(std::min(1.f,t+.001f))-path(std::max(0.f,t-.001f)));
            if(!i)axis=fabsf(d.z)<.92f?P{0,0,1}:P{0,1,0};
            if(i)arc+=len(p-last);
            P x=unit(cross(d,axis)),y=cross(x,d);
            axis=y;
            for(int j=0;j<=sides;++j){
                float a=tau*j/sides;
                P n=y*cosf(a)+x*sinf(a);
                vertices.push_back({p+n*radius,n,arc,radius*tau*j/sides,rgba(f.dye,f.alpha),(part<<8)|f.type});
                if(i<count&&j<sides)triangles((unsigned)vertices.size()-1,sides+1,f.alpha<255);
            }
            last=p;
        }
        if(loop)for(int j=0;j<=sides;j++){
            Vertex& end=vertices[first+count*(sides+1)+j];
            end.p=vertices[first+j].p;end.n=vertices[first+j].n;
        }
    }
    void seam(P a,P b,P c,float r,Fabric f,int n=10){
        pipe(n,[&](float u){return mix(mix(a,b,u),mix(b,c,u),u);},r,f);
    }
    void collar(P center,P radii,float thickness,Fabric f,float slope=0){
        pipe(ring(42),[&](float t){
            float a=tau*t;
            return center+tilt(P{radii.x*sinf(a),radii.y*cosf(a),radii.z*cosf(a)},slope);
        },thickness,f,true,ring(14));
    }
    // Exact front of the tapered head (same implicit surface as bodyHit in Cat.hlsl).
    static void fitFace(P& p,float margin){
        float y=p.y/.822f;
        float r=1-y*y-p.x*p.x*(1+.13f*y);
        if(r>0)p.z=std::max(p.z,.824f*sqrtf(r)+margin);
    }
    // Track the opening edges of the outermost layer for hanging ribbons and cords.
    P opening[15]{},patch{},tab{};
    int frontRows=0;
    void recordFront(unsigned base,int cols,int rows){
        frontRows=rows;
        for(int j=0;j<=rows;++j){
            auto* row=cloth->points.data()+base+j*(cols+1);
            opening[j]=mix(row->p,row[cols].p,.5f);
            for(int i=0;i<=cols/18;++i)
                opening[j].z=std::max(opening[j].z,std::max(row[i].p.z,row[cols-i].p.z));
        }
    }
    void drape(P& p,float gap) const {
        if(!frontRows)return;
        int j=0;
        while(j+1<frontRows&&p.y<opening[j+1].y)++j;
        P a=opening[j],b=opening[j+1];
        P q=mix(a,b,clamp((a.y-p.y)/std::max(.001f,a.y-b.y)));
        float x=p.x-q.x;
        float ruffle=cape&&neck==4?.065f*clamp((-p.y-1.046f)*6):0;
        p.z=std::max(p.z,q.z+gap+ruffle-.42f*x*x);
    }
    void simulate(const float* a,Cloth& state);
    enum class Edge {free,linked,streamer};
    template<typename Pattern>
    void panel(int cols,int rows,Pattern pattern,float softness,float reach,bool close,Edge end=Edge::free){
        const bool lockedEnd=end==Edge::linked,streamer=end==Edge::streamer;
        // The first row is stitched to the collar or accessory.
        unsigned stride=cols+1,base=offset;
        offset+=stride*(rows+1);
        auto& nodes=cloth->points;
        if(nodes.size()<offset)nodes.resize(offset);
        Particle* p=nodes.data()+base;
        for(int j=0;j<=rows;j++)for(int i=0;i<=cols;i++){
            auto& n=p[j*stride+i];
            n.rest=pattern(cols?float(i)/cols:0,float(j)/rows);
            if(!j||fresh||physics==0||lockedEnd&&j==rows)n.p=n.previous=n.rest;
        }
        if(!steps||physics==0)return;
        const float mobility=std::min(1.f,reach*4.1f);
        const bool capePanel=part==7;
        bool ribbon=(part==9&&cols)||(part==10&&neck==4)||streamer;
        bool overlay=part==8&&!cols||part==10&&(neck==4||neck==5&&!cols||neck==6||neck==8&&!streamer&&!close||neck==7&&!streamer);
        const float lift=capePanel?.53f:streamer?.88f:close?.83f:.46f;
        const float breeze=capePanel?.91f:streamer?.65f:close?.96f:.73f;
        const float gravity=.00045f*softness;
        const float stiffness=.0105f/softness;
        const float damping=streamer?.939f:ribbon?.919f:.924f+.031f*softness;
        auto link=[&](int x,int y,float k){
            Particle& a=p[x];Particle& b=p[y];
            P d=b.p-a.p;
            P correction=d*((1-len(b.rest-a.rest)/std::max(.00001f,len(d)))*k);
            if(y<=cols)a.p=a.p+correction;
            else {a.p=a.p+correction*.5f;b.p=b.p-correction*.5f;}
        };
        for(int step=0;step<steps;step++){
            P wind=gust[step];
            float pressure=std::min(1.f,len(wind));
            float compression=std::max(0.f,neck==7?wind.x:-wind.x);
            P flow=product(force[step],{breeze,lift,.75f})*mobility;
            for(int j=1;j<=rows;j++){
                float down=float(j)/rows;
                // Wind raises the free edge and travels down from the seam. Adjacent folds
                // have different phases; once the air is still, the springs dissipate the wave.
                float flap=pressure*sinf(clock*17.f-6.1f*down+.31f*part);
                float curl=pressure*sinf(clock*24.f-8.f*down+float(base%17));
                float freedom=down*(.32f+.68f*down);
                for(int i=0;i<=cols;i++){
                    auto& n=p[j*stride+i];
                    P v=(n.p-n.previous)*damping;
                    n.previous=n.p;
                    P acceleration=(n.rest-n.p)*stiffness+P{0,-gravity,0};
                    P air=flow+cross(twist,n.rest)*mobility;
                    if(streamer){
                        // Compress the scarf into depth, away from the knit, when it reverses.
                        air.y+=.0023f*flap+.0015f*pressure;
                        air.z+=.0021f*curl+.0026f*compression;
                    }else if(capePanel||close){
                        float lee=clamp(.52f-.67f*(wind.x*n.rest.x+wind.z*n.rest.z));
                        float flutter=pressure*(.4f+.6f*lee);
                        air.y+=flutter*((capePanel?.00175f:.00084f)*lee+.00087f*flap*n.rest.x);
                        air.z+=.00105f*curl*n.rest.z;
                    }
                    n.p=n.p+limit(v+acceleration+air*freedom,.042f);
                }
            }
            int iterations=segments<20?2:4;
            for(int it=0;it<iterations;it++){
                for(int j=1;j<=rows;j++)for(int i=0;i<=cols;i++){
                    int k=j*stride+i;
                    link(k,k-stride,.91f);
                    if(i)link(k,k-1,.81f);
                    if(i>1)link(k,k-2,ribbon?.65f:.22f);
                    if(j>1)link(k,k-stride*2,ribbon?.59f:.34f);
                    if((ribbon||capePanel)&&j>1){
                        // Ease sharp folds along the warp. Satin holds a stronger curve.
                        P bend=p[k].rest-p[k-stride].rest*2+p[k-2*stride].rest;
                        P kink=p[k].p-p[k-stride].p*2+p[k-2*stride].p-bend;
                        P correction=kink*(ribbon?.147f:.061f);
                        p[k-stride].p=p[k-stride].p+correction;
                        p[k].p=p[k].p-correction*.5f;
                    }
                    if(i)link(k,k-stride-1,.16f);
                    if(i<cols)link(k,k-stride+1,.16f);
                    auto& node=p[k];
                    node.p=node.rest+limit(node.p-node.rest,(.022f+.978f*j/rows)*reach);
                    if(part==9){
                        fitFace(node.p,.022f);
                    }else{
                        Collision{{},{1.008f,.829f,.834f}}.push(node.p,.003f);
                        if(overlay&&(part!=8||fabsf(node.rest.x)<.31f))drape(node.p,part==8?.038f:.046f);
                        if(streamer){
                            float w=float(j)/rows;
                            node.p.z=std::max(node.p.z,node.rest.z-.035f+w*w*compression*.105f);
                        }
                    }
                }
                if(lockedEnd)p[rows].p=p[rows].rest;
                if(close)for(int j=1;j<=rows;j++){
                    auto& l=p[j*stride];auto& r=p[j*stride+cols];
                    l.p=r.p=mix(l.p,r.p,.5f);
                }
            }
        }
    }
    P surface(unsigned base,int cols,int rows,float u,float v) const {
        int i=std::min(int(u*cols),cols-1),j=std::min(int(v*rows),rows-1);
        const auto* a=cloth->points.data()+base+j*(cols+1)+i;
        // Interpolate positions on the deformed cloth, including the edging and appliqués.
        auto cubic=[](P a,P b,P c,P d,float t){
            P delta=c-b;
            return b+delta*t+((c-a)*.5f-delta)*(t*(1-t)*(1-t))+
                (delta-(d-b)*.5f)*(t*t*(1-t));
        };
        auto row=[&](const Particle* r){
            return cubic(i?r[-1].p:r->p*2-r[1].p,r[0].p,r[1].p,i+1<cols?r[2].p:r[1].p*2-r->p,u*cols-i);
        };
        int stride=cols+1;
        P x=row(a),y=row(a+stride);
        return cubic(j?row(a-stride):x*2-y,x,y,j+1<rows?row(a+2*stride):y*2-x,v*rows-j);
    }
    P clothPoint(int cols,int rows,float u,float v) const {
        int index=int(v*rows+.5f)*(cols+1)+int(u*cols+.5f);
        return cloth->points[offset-(cols+1)*(rows+1)+index].p;
    }
    template<typename Path>
    void cord(Path path,float r,Fabric f,float softness=1,bool lockedEnd=false){
        constexpr int n=12;
        float reach=clamp(len(path(1)-path(0))*.55f,.067f,.164f);
        panel(0,n,[&](float,float v){return path(v);},softness,reach,false,lockedEnd?Edge::linked:Edge::free);
        pipe(n,[&](float t){
            int j=std::min(n-1,int(t*n));
            auto* pts=cloth->points.data()+offset-(n+1);
            return mix(pts[j].p,pts[j+1].p,t*n-j);
        },r,f);
    }
    // The two clasps are fixed. Alternating rings follow the simulated cord between them.
    void chain(int count,unsigned color,float width){
        auto* links=cloth->points.data()+offset-13;
        auto point=[&](float u){
            int j=std::min(11,int(12*u));
            return mix(links[j].p,links[j+1].p,u*12-j);
        };
        for(int i=0;i<count;i++){
            P a=point(float(i)/count),b=point(float(i+1)/count);
            P dir=unit(b-a),axis=unit(cross(dir,{0,0,1}));
            if(i%2)axis=unit(cross(axis,dir)+axis*.26f);
            pipe(16,[&](float u){
                return mix(a,b,.5f+.614f*cosf(tau*u))+axis*(width*sinf(tau*u));
            },width*.31f,{color,metal},true);
        }
    }
    // Lined panels and paired strips share material coordinates.
    // Separate only along the outward axis so the layers can still slide and swing.
    void separate(int cols,int rows,unsigned under){
        unsigned count=(cols+1)*(rows+1);
        Particle* upper=cloth->points.data()+offset-count;
        Particle* lining=cloth->points.data()+under;
        for(unsigned i=cols+1;i<count;i++){
            auto& p=upper[i];
            P axis=unit(p.rest-lining[i].rest);
            float gap=dot(p.p-lining[i].p,axis);
            if(gap<.016f){
                P adjustment=axis*(.016f-gap);
                p.p=p.p+adjustment;p.previous=p.previous+adjustment;
            }
        }
    }
    void dress();
    void cloak();
    void frames();
    void hatMesh();
    void pompom(P at,float radius,unsigned dye);
    void festivalHood();
    void lionBrow();
    void ruyi(P at,P across,P up,float size,unsigned dye);
    P tasselAnchor[2]{},frog{},lionHem[96]{};
    // Project the bells and their cords in front of the moving fur seam. Work
    // against the current hem, including its lateral sweep on a direction change.
    void guardHem(P& p,float radius) const {
        for(const P& q:lionHem){
            float x=p.x-q.x,y=p.y-q.y,h=radius*radius-x*x-y*y;
            if(h>0)p.z=std::max(p.z,q.z+sqrtf(h));
        }
    }
    void lionCord(P root,P drop,float radius,Fabric thread,float clearance,bool bellTip=false){
        bool attached=cape&&capestyle==9;
        auto route=[&](float t,P& p){
            if(bellTip&&t>=1)p.y=std::min(p.y,root.y-.104f);
            if(!attached)return;
            guardHem(p,(.087f+clearance*t*t)*clamp(t*4));
            if(bellTip)drape(p,.021f+.116f*t*t);
        };
        unsigned start=offset;
        panel(0,12,[&](float,float t){
            P p=root+drop*t;
            p.z+=.045f*sinf(t*pi);
            route(t,p);
            return p;
        },.77f,.146f,false);
        auto* cordNodes=cloth->points.data()+start;
        for(int i=1;i<=12;i++){
            auto& node=cordNodes[i];
            P old=node.p;
            route(i/12.f,node.p);
            node.previous=node.previous+(node.p-old);
        }
        if(bellTip){bell(start,.093f,radius,thread);return;}
        pipe(12,[&](float t){
            int i=std::min(11,int(12*t));
            return mix(cordNodes[i].p,cordNodes[i+1].p,12*t-i);
        },radius,thread,false,10);
    }

    void bellScarf();
    void lionCape();
    void lionKnots();
    void bell(unsigned start,float r,float wire,Fabric metalwork);
    void headphones();
    void pendant();
    void bow(P,float,unsigned,float=0);
    void badge(P,float,unsigned,int);
    void build(const float*,Cloth&);
};


// Inverse of world() in Cat.hlsl. The pointer travels in screen axes even after a turn.
P localVector(P v,P rotation){
    v=tilt(v,rotation.z);
    P xz=tilt({v.x,v.z,0},rotation.x);
    P yz=tilt({v.y,xz.y,0},rotation.y);
    return {xz.x,yz.x,yz.y};
}

void Mesh::simulate(const float* a,Cloth& s){
    data=a;cloth=&s;offset=0;frontRows=0;
    unsigned signature=segments;
    for(int i=145;i<=154;i++)signature=signature*31+unsigned(a[i]);
    clock=a[159];
    physics=clamp(a[143],0,1.5f);
    float dt=clock-s.clock;
    if(a[163]>0&&dt<-a[163]*.5f)dt+=a[163];
    fresh=signature!=s.signature||dt<-.00001f||dt>.25f||physics==0;
    s.signature=physics>0?signature:0;
    const P travel={a[180],a[181],0},shift={a[8],a[9],0},rotation={a[4],a[5],a[6]};
    if(fresh){
        s.elapsed=s.remainder=0;
        s.velocity=s.wind={};
        s.travel=travel;s.shift=shift;s.rotation=rotation;dt=0;
    }
    s.clock=clock;
    s.remainder+=std::max(0.f,dt);
    s.elapsed+=std::max(0.f,dt);
    steps=std::min(maxSteps,int(s.remainder*120+.0001f));
    s.remainder=clamp(s.remainder-steps/120.f,0,1.f/120);
    if(fresh)steps=8;
    if(!steps)return;
    // A display frame may cover zero, one or many 120 Hz cloth ticks.
    float inv=1/std::max(1.f/240,s.elapsed);
    P v=limit((shift-s.shift)*inv,5.f);
    P impulse=limit((s.velocity-v)*(.0048f*physics),.025f)*(1.f/steps);
    P angular=rotation-s.rotation;
    twist=limit(P{angular.y,-angular.x,angular.z}*(.0029f*inv*physics),.025f)*(1.f/steps);
    P target=limit((travel-s.travel)*(.108f*inv),1.35f);
    for(int j=0;j<steps;j++){
        P change=(target-s.wind)*.245f;
        s.wind=s.wind+change;
        // Relative air flow maintains a trail at constant speed. Acceleration reverses
        // at a stop, so a loose hem overshoots even when the pointer is released.
        P pull=change*(-.041f)+s.wind*(-.0068f);
        pull.y*=.65f;
        force[j]=localVector(pull*physics+impulse,rotation);
        gust[j]=localVector(s.wind*physics,rotation);
    }
    s.velocity=v;s.travel=travel;s.shift=shift;s.rotation=rotation;s.elapsed=0;
}

void Mesh::build(const float* a,Cloth& s){
    clear.clear();
    float size=std::min(a[0],a[1])*a[3];
    density=a[19]==-2?0.f:size<220?.19f:size<430?.43f:size<770?.78f:1.f;
    segments=a[111]<=1?16:24;
    glasses=int(a[145]);cape=int(a[146]);shirt=int(a[147]);
    hat=int(a[148]);neck=int(a[149]);
    capestyle=int(a[153]);shirtstyle=int(a[154]);
    frame=rgb(a+156);mantle=rgb(a+160);clothColor=rgb(a+164);
    hatColor=rgb(a+168);trim=rgb(a+172);
    simulate(a,s);
    if(hat<8||hoodCache.style!=hat||hoodCache.color!=hatColor||hoodCache.density!=density||hoodCache.segments!=segments){
        hoodCache={};
        vertices.clear();solid.clear();roots.clear();
        if(hat>=8){
            part=9;
            festivalHood();
            hoodCache={hat,segments,hatColor,density,vertices.size(),solid.size(),roots.size()};
        }
    }else{
        vertices.resize(hoodCache.vertices);
        solid.resize(hoodCache.triangles);
        roots.resize(hoodCache.roots);
    }
    if(shirt)dress();
    if(cape)cloak();
    if(glasses)frames();
    if(hat&&hat<8)hatMesh();
    if(neck)pendant();
    // Draw every translucent layer back-to-front, preserving Z at the foremost surface.
    if(!clear.empty()){
        float y=a[4],p=a[5];
        P axis={-sinf(y),sinf(p)*cosf(y),cosf(p)*cosf(y)};
        auto z=[&](Triangle t){return dot(vertices[t.a].p+vertices[t.b].p+vertices[t.c].p,axis);};
        std::sort(clear.begin(),clear.end(),[&](Triangle l,Triangle r){return z(l)<z(r);});
    }
}
}

#define GPU(call) if(FAILED(call))return false
struct Wardrobe::Pass {
    struct Layer {
        unsigned size=0;
        ComPtr<ID3D11RenderTargetView> color;
        ComPtr<ID3D11DepthStencilView> z;
        ComPtr<ID3D11ShaderResourceView> texture,depth;
        bool prepare(ID3D11Device* dev,unsigned side,bool depthOnly=false){
            if(size==side)return true;
            size=0;
            D3D11_TEXTURE2D_DESC d={side,side,1,1,DXGI_FORMAT_R8G8B8A8_UNORM,{1,0},
                D3D11_USAGE_DEFAULT,D3D11_BIND_RENDER_TARGET|D3D11_BIND_SHADER_RESOURCE};
            ComPtr<ID3D11Texture2D> image,mask;
            if(!depthOnly){
                GPU(dev->CreateTexture2D(&d,nullptr,&image));
                GPU(dev->CreateRenderTargetView(image.Get(),nullptr,color.ReleaseAndGetAddressOf()));
                GPU(dev->CreateShaderResourceView(image.Get(),nullptr,texture.ReleaseAndGetAddressOf()));
            }
            d.Format=DXGI_FORMAT_R32_TYPELESS;d.BindFlags=D3D11_BIND_DEPTH_STENCIL|D3D11_BIND_SHADER_RESOURCE;
            GPU(dev->CreateTexture2D(&d,nullptr,&mask));
            D3D11_DEPTH_STENCIL_VIEW_DESC ds={DXGI_FORMAT_D32_FLOAT,D3D11_DSV_DIMENSION_TEXTURE2D};
            GPU(dev->CreateDepthStencilView(mask.Get(),&ds,z.ReleaseAndGetAddressOf()));
            D3D11_SHADER_RESOURCE_VIEW_DESC rd={DXGI_FORMAT_R32_FLOAT,D3D11_SRV_DIMENSION_TEXTURE2D};
            rd.Texture2D.MipLevels=1;
            GPU(dev->CreateShaderResourceView(mask.Get(),&rd,depth.ReleaseAndGetAddressOf()));
            size=side;
            return true;
        }
    } layer[2],shadow;
    Mesh mesh;
    unsigned undressedFrames=0;
    ComPtr<ID3D11VertexShader> vs;
    ComPtr<ID3D11PixelShader> ps;
    ComPtr<ID3D11Buffer> vertices,indices,camera;
    ComPtr<ID3D11InputLayout> layout,pileLayout;
    ComPtr<ID3D11RasterizerState> raster;
    ComPtr<ID3D11SamplerState> sampler,comparison;
    ComPtr<ID3D11BlendState> blend;

    bool init(ID3D11Device* dev){
        GPU(dev->CreateVertexShader(tailorVS,sizeof(tailorVS),nullptr,&vs));
        GPU(dev->CreatePixelShader(weavePS,sizeof(weavePS),nullptr,&ps));
        D3D11_INPUT_ELEMENT_DESC fields[]={
            {"POSITION",0,DXGI_FORMAT_R32G32B32_FLOAT,0,0,D3D11_INPUT_PER_VERTEX_DATA,0},
            {"NORMAL",0,DXGI_FORMAT_R32G32B32_FLOAT,0,12,D3D11_INPUT_PER_VERTEX_DATA,0},
            {"TEXCOORD",0,DXGI_FORMAT_R32G32_FLOAT,0,24,D3D11_INPUT_PER_VERTEX_DATA,0},
            {"COLOR",0,DXGI_FORMAT_R8G8B8A8_UNORM,0,32,D3D11_INPUT_PER_VERTEX_DATA,0},
            {"BLENDINDICES",0,DXGI_FORMAT_R32_UINT,0,36,D3D11_INPUT_PER_VERTEX_DATA,0}
        };
        static_assert(sizeof(Vertex)==40,"Wardrobe vertex layout mismatch");
        GPU(dev->CreateInputLayout(fields,5,tailorVS,sizeof(tailorVS),&layout));
        for(auto& field:fields){field.InputSlotClass=D3D11_INPUT_PER_INSTANCE_DATA;field.InstanceDataStepRate=1;}
        GPU(dev->CreateInputLayout(fields,5,tailorVS,sizeof(tailorVS),&pileLayout));
        D3D11_RASTERIZER_DESC rs={D3D11_FILL_SOLID,D3D11_CULL_NONE};
        rs.DepthClipEnable=true;
        GPU(dev->CreateRasterizerState(&rs,&raster));
        D3D11_BLEND_DESC b={};
        b.RenderTarget[0]={TRUE,D3D11_BLEND_ONE,D3D11_BLEND_INV_SRC_ALPHA,D3D11_BLEND_OP_ADD,
            D3D11_BLEND_ONE,D3D11_BLEND_INV_SRC_ALPHA,D3D11_BLEND_OP_ADD,D3D11_COLOR_WRITE_ENABLE_ALL};
        GPU(dev->CreateBlendState(&b,&blend));
        D3D11_SAMPLER_DESC d={};
        d.Filter=D3D11_FILTER_MIN_MAG_MIP_LINEAR;
        d.AddressU=d.AddressV=d.AddressW=D3D11_TEXTURE_ADDRESS_CLAMP;d.ComparisonFunc=D3D11_COMPARISON_NEVER;
        GPU(dev->CreateSamplerState(&d,&sampler));
        d.Filter=D3D11_FILTER_COMPARISON_MIN_MAG_LINEAR_MIP_POINT;
        d.ComparisonFunc=D3D11_COMPARISON_LESS_EQUAL;
        GPU(dev->CreateSamplerState(&d,&comparison));
        D3D11_BUFFER_DESC cb={16,D3D11_USAGE_DEFAULT,D3D11_BIND_CONSTANT_BUFFER};
        GPU(dev->CreateBuffer(&cb,nullptr,&camera));
        return true;
    }
    bool upload(ID3D11Device* dev,ID3D11DeviceContext* ctx,ComPtr<ID3D11Buffer>& dst,
                UINT kind,const void* data,UINT bytes,const void* second=nullptr,UINT extra=0){
        D3D11_BUFFER_DESC b={};
        if(dst)dst->GetDesc(&b);
        if(b.ByteWidth<bytes+extra){
            b={(bytes+extra+65535)&~65535u,D3D11_USAGE_DYNAMIC,kind,D3D11_CPU_ACCESS_WRITE};
            GPU(dev->CreateBuffer(&b,nullptr,dst.ReleaseAndGetAddressOf()));
        }
        D3D11_MAPPED_SUBRESOURCE m={};
        GPU(ctx->Map(dst.Get(),0,D3D11_MAP_WRITE_DISCARD,0,&m));
        memcpy(m.pData,data,bytes);
        if(extra)memcpy(static_cast<BYTE*>(m.pData)+bytes,second,extra);
        ctx->Unmap(dst.Get(),0);
        return true;
    }
    bool draw(ID3D11Device* dev,ID3D11DeviceContext* ctx,ID3D11Buffer* constants,const float* a,Cloth& cloth,
              Camera view,const float* scene){
        mesh.build(a,cloth);
        if(mesh.vertices.empty())return false;
        if(!upload(dev,ctx,vertices,D3D11_BIND_VERTEX_BUFFER,mesh.vertices.data(),UINT(mesh.vertices.size()*sizeof(Vertex)),
                   mesh.roots.data(),UINT(mesh.roots.size()*sizeof(Vertex)))||
           !upload(dev,ctx,indices,D3D11_BIND_INDEX_BUFFER,mesh.solid.data(),UINT(mesh.solid.size()*sizeof(Triangle)),
                   mesh.clear.data(),UINT(mesh.clear.size()*sizeof(Triangle))))return false;
        unsigned views=view==Camera::Flat||(view==Camera::Film&&scene[31]<=0)?1:2;
        unsigned side=unsigned(clamp(std::min(a[0],a[1])*a[3]*(a[111]<=1?1.1f:1.72f),192,4096)+31)&~31u;
        if(!layer[0].prepare(dev,side)||(views==2&&!layer[1].prepare(dev,std::min(side,768u))))return false;
        bool cast=a[124]>0&&a[55]>0&&a[19]!=-2;
        if(cast&&!shadow.prepare(dev,a[124]>1?1536:768,true))return false;
        ComPtr<ID3D11VertexShader> oldVS;
        ComPtr<ID3D11PixelShader> oldPS;
        ComPtr<ID3D11RenderTargetView> oldTarget;
        D3D11_VIEWPORT oldVP={};UINT count=1;
        ctx->VSGetShader(&oldVS,nullptr,nullptr);
        ctx->PSGetShader(&oldPS,nullptr,nullptr);
        ctx->OMGetRenderTargets(1,&oldTarget,nullptr);
        ctx->RSGetViewports(&count,&oldVP);
        ID3D11ShaderResourceView* slots[5]={};
        ctx->PSSetShaderResources(6,5,slots);ctx->CSSetShaderResources(6,5,slots);
        UINT stride=sizeof(Vertex),offset=0;
        ctx->IASetVertexBuffers(0,1,vertices.GetAddressOf(),&stride,&offset);
        ctx->IASetIndexBuffer(indices.Get(),DXGI_FORMAT_R32_UINT,0);
        ctx->IASetInputLayout(layout.Get());
        ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        ctx->VSSetShader(vs.Get(),nullptr,0);
        ctx->VSSetConstantBuffers(1,1,&constants);
        ctx->VSSetConstantBuffers(2,1,camera.GetAddressOf());
        ctx->PSSetConstantBuffers(2,1,camera.GetAddressOf());
        ctx->RSSetState(raster.Get());
        if(cast){
            // Both views share the light-space depth of the current opaque garment.
            float eye[4]={0,0,0,-1};
            ctx->UpdateSubresource(camera.Get(),0,nullptr,eye,0,0);
            D3D11_VIEWPORT vp={0,0,(float)shadow.size,(float)shadow.size,0,1};
            ctx->RSSetViewports(1,&vp);
            ctx->OMSetRenderTargets(0,nullptr,shadow.z.Get());
            ctx->ClearDepthStencilView(shadow.z.Get(),D3D11_CLEAR_DEPTH,1,0);
            ctx->PSSetShader(nullptr,nullptr,0);
            ctx->DrawIndexed(UINT(3*mesh.solid.size()),0,0);
            ctx->OMSetRenderTargets(0,nullptr,nullptr);
            slots[4]=shadow.depth.Get();
            ctx->PSSetShaderResources(10,1,&slots[4]);
            ctx->PSSetSamplers(3,1,comparison.GetAddressOf());
            ctx->CSSetSamplers(3,1,comparison.GetAddressOf());
        }
        ctx->PSSetShader(ps.Get(),nullptr,0);
        ctx->OMSetBlendState(blend.Get(),nullptr,~0u);
        for(unsigned i=0;i<views;i++){
            auto& l=layer[i];
            float eye[4]={0,0,0,1.f/l.size};
            if(view==Camera::Cabin){
                float theta=.092f*scene[32]+.016f*sinf(.32f*scene[30]);
                eye[0]=4.5f*sinf(theta);
                eye[1]=.21f+scene[33]*.122f+.032f*sinf(.41f*scene[30]);
                if(i)eye[1]=-1.864f-eye[1];
                eye[2]=1/(4.5f*cosf(theta));
            }else if(view==Camera::Film){
                float angle=i?-.302f:scene[33],d=scene[34];
                eye[0]=d*sinf(scene[32])*cosf(angle);eye[1]=d*sinf(angle);
                eye[2]=1/(d*cosf(scene[32])*cosf(angle));
            }
            ctx->UpdateSubresource(camera.Get(),0,nullptr,eye,0,0);
            D3D11_VIEWPORT vp={0,0,(float)l.size,(float)l.size,0,1};
            ctx->RSSetViewports(1,&vp);
            ctx->OMSetRenderTargets(1,l.color.GetAddressOf(),l.z.Get());
            float blank[4]={};
            ctx->ClearRenderTargetView(l.color.Get(),blank);
            ctx->ClearDepthStencilView(l.z.Get(),D3D11_CLEAR_DEPTH,1,0);
            ctx->DrawIndexed(UINT(3*(mesh.solid.size()+mesh.clear.size())),0,0);
            if(!mesh.roots.empty()){
                UINT base=UINT(mesh.vertices.size()*sizeof(Vertex));
                ctx->IASetInputLayout(pileLayout.Get());
                ctx->IASetVertexBuffers(0,1,vertices.GetAddressOf(),&stride,&base);
                ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
                ctx->DrawInstanced(20,UINT(mesh.roots.size()),0,0);
                ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
                ctx->IASetInputLayout(layout.Get());
                ctx->IASetVertexBuffers(0,1,vertices.GetAddressOf(),&stride,&offset);
            }
            slots[2*i]=l.texture.Get();slots[2*i+1]=l.depth.Get();
        }
        ctx->OMSetRenderTargets(1,oldTarget.GetAddressOf(),nullptr);
        ctx->OMSetBlendState(nullptr,nullptr,~0u);
        ctx->RSSetState(nullptr);ctx->RSSetViewports(count,&oldVP);
        ctx->VSSetShader(oldVS.Get(),nullptr,0);ctx->PSSetShader(oldPS.Get(),nullptr,0);
        ctx->IASetInputLayout(nullptr);
        ID3D11Buffer* empty=nullptr;
        ctx->IASetVertexBuffers(0,1,&empty,&stride,&offset);
        ctx->IASetIndexBuffer(nullptr,DXGI_FORMAT_R32_UINT,0);
        ctx->PSSetShaderResources(6,5,slots);ctx->CSSetShaderResources(6,5,slots);
        ctx->PSSetSamplers(2,1,sampler.GetAddressOf());ctx->CSSetSamplers(2,1,sampler.GetAddressOf());
        return true;
    }
};
#undef GPU

Wardrobe::Wardrobe()=default;
Wardrobe::~Wardrobe()=default;
bool Wardrobe::render(ID3D11Device* dev,ID3D11DeviceContext* ctx,ID3D11Buffer* constants,const float* a,Cloth& actor,
                      Camera camera,const float* scene) noexcept {
    if(!a||a[155]!=91)return false;
    for(int i=132;i<184;i++)if(!std::isfinite(a[i]))return false;
    if(a[132]<0||a[132]>5||a[133]<0||a[133]>5||a[134]<.8f||a[134]>1.4f||
       a[135]<.6f||a[135]>1.3f||a[136]<.7f||a[136]>1.3f||
       a[167]<.75f||a[167]>1.25f||a[171]<.8f||a[171]>1.2f)return false;
    const int maximum[]={0,4,3,4,9,9,0,0,1,9,7};
    for(int i=0;i<11;i++)if(a[144+i]<0||a[144+i]>maximum[i]||floorf(a[144+i])!=a[144+i])return false;
    if(a[153]==8)return false;
    ctx->UpdateSubresource(constants,0,nullptr,a,0,0);
    if(a[145]+a[146]+a[147]+a[148]+a[149]==0){
        if(pass){
            ID3D11ShaderResourceView* none[5]={};
            ctx->PSSetShaderResources(6,5,none);ctx->CSSetShaderResources(6,5,none);
            // Preset cards and chat snapshots alternate dressed and bare draws.
            // Keep the device resources across a short gap, then reclaim them.
            if(++pass->undressedFrames>=24)pass.reset();
        }
        actor.signature=0;
        return true;
    }
    try{
        if(!pass){
            auto next=std::make_unique<Pass>();
            if(!next->init(dev))return false;
            pass=std::move(next);
        }
        pass->undressedFrames=0;
        return pass->draw(dev,ctx,constants,a,actor,camera,scene);
    }catch(const std::bad_alloc&){return false;}
}
}


namespace Miu {
namespace {
void Mesh::dress(){
    part=8;
    int n=ring(56),m=12;
    bool winter=shirtstyle==1,sport=shirtstyle==3,berryDress=shirtstyle==4,scout=shirtstyle==7;
    Fabric textile={clothColor,shirt==2?knit:berryDress?gingham:shirtstyle==5?satin:shirtstyle==6?velvet:shirtstyle==8?brocade:canvas};
    float end=cape?-1.114f:-1.178f;
    auto draft=[&](float u,float v){
        float a=u*tau;
        float ease=sinf(v*pi),wave=sinf(12*a+.36f*v)*v*v;
        float r=.414f+.326f*v+.025f*wave;
        if(shirt==3)r+=.035f*ease;
        if(sport)r+=.134f*v+.084f*ease;
        float depth=.35f+(cape?.101f:.215f)*v+.019f*wave;
        float tuck=sport?.051f*v*v*sinf(a)*sinf(a):0;
        if(winter){
            float notch=std::max(0.f,cosf(a));
            tuck+=.135f*v*v*v*powf(notch,88.f);
        }
        return P{r*sinf(a),-.701f+(end+.701f)*v+.019f*wave+tuck,depth*cosf(a)};
    };
    const unsigned base=offset;
    panel(n,m,draft,shirt==2?.37f:scout?.41f:.46f,shirt==2?.18f:.211f,true);
    recordFront(base,n,m);
    // The weave, patterned panels, binding and all fasteners share the moving shell.
    auto point=[&](float u,float v,float lift=0.f){
        float a=u*tau;
        float wrinkle=.0055f*sinf(19*a+1.2f*sinf(9*v))+.003f*sinf(31*a-3*v);
        float pucker=.007f*cosf(34*v+2.8f*cosf(5*a))*sinf(pi*v);
        float r=lift+wrinkle*(.38f+.62f*v)+pucker;
        return surface(base,n,m,u,v)+P{r*sinf(a),0,r*cosf(a)};
    };
    float height=-.701f-end;
    grid(n*3,m*3,textile,[&](float u,float v){return point(u,v);},2.5f,height);
    auto front=[&](float u,float v,float lift){
        return point(u<0?u+1:u,v,lift);
    };
    bool cuff=shirt==2||sport;
    unsigned binding=winter?trim:scout?ivory:clothColor;
    auto waistband=[&](float u,float v){
        float ribbing=cuff?.003f*cosf(76*tau*u):0;
        return point(u,1-(1-v)*(cuff?.118f:.06f),.008f+.009f*sinf(pi*v)+ribbing);
    };
    grid(3*n,6,{binding,cuff?rib:textile.type},waistband,2.7f,height*(cuff?.118f:.06f));
    for(float edge:{0.f,1.f})
        pipe(n*3,[&](float u){return waistband(u,edge);},edge?.012f:.006f,{binding,cuff?knit:satin},true,8);
    for(int j=0;j<84;j++){
        pipe(3,[&](float t){return point((j+.73f*t)/84,cuff?.851f:.912f,.006f+.002f*sinf(pi*t));},
            .0025f,{winter||scout||berryDress?ivory:clothColor,canvas});
    }
    // A turned over neckline with a rounded welt instead of a single paper-thin edge.
    collar({0,-.78f,0},{.364f,0,.331f},.086f,textile);
    if(!cape){
        auto facing=[&](float u,float v){
            float a=tau*u,r=.37f+.098f*v+.009f*sinf(3*pi*v+.38f*cosf(6*a));
            return P{r*sinf(a),-.494f-.284f*v-.029f*v*cosf(a),(r-.038f)*cosf(a)};
        };
        grid(n*2,16,{neck==1||neck==7?trim:clothColor,shirt==2?knit:canvas},facing,2.59f,.284f);
    }
    if(shirt==2||scout){
        auto neckband=[&](float u,float v){
            float a=tau*u,r=.444f+.016f*sinf(pi*v)+.0038f*cosf(48*a);
            return P{r*sinf(a),-.711f-.124f*v-.035f*cosf(a),(r-.035f)*cosf(a)};
        };
        grid(n*4,9,{clothColor,rib},neckband,2.5f,.123f);
        for(float side:{0.f,1.f})pipe(n*2,[&](float u){return neckband(u,side);},.009f,{clothColor,knit},true);
    }
    if(shirt==1&&!berryDress){
        egg({0,-.796f,-.371f},{.575f,.242f,.301f},textile);
        collar({0,-.755f,-.033f},{.527f,-.089f,.425f},.077f,textile);
        if(sport){
            // Pull the opening behind both ear sockets. Fade the gathers out before
            // the crown, where the textile lies smooth under the printed mark.
            auto hood=[&](float u,float v){
                if(v==1)return P{0,.014f,-.984f};
                float a=tau*u,w=cosf(a),d=sinf(a);
                float upper=clamp((w+.28f)*1.91f);
                upper=upper*upper*(3-2*upper);
                float retreat=.192f+(.316f+.16f*clamp(data[138]))*upper;
                float t=retreat+(1.57069f-retreat)*v,b=cosf(t);
                float gather=.015f*sinf(11*a+.71f*v)+.009f*cosf(16*a-4*v);
                float r=b*(1.f+.032f*b*b+gather*b*b);
                return P{1.063f*r*d,.014f+.915f*r*w,-.984f*sinf(t)-.006f*cosf(12*a)*b*b*b};
            };
            grid(168,36,{clothColor,canvas},hood,6.4f,1.16f);
            for(size_t i=vertices.size()-169;i<vertices.size();i++)vertices[i].n={0,0,-1};
            pipe(168,[&](float u){return hood(u,0);},.034f,{clothColor,rib},true,12);
            pipe(168,[&](float u){return hood(u,0)+P{0,0,.031f};},.005f,{ivory,satin},true);
            for(float edge:{.133f,.867f}){
                pipe(58,[&](float v){return hood(edge,.57f*v);},.004f,{clothColor,satin});
                for(int j=0;j<22;j++)pipe(3,[&](float t){
                    return hood(edge+.0037f,(j+.65f*t)*.025f);
                },.0021f,{0x79A4DD,canvas});
            }
            auto neckEdge=[&](float u,float v){
                float a=tau*u,w=cosf(a);
                float r=.584f+.048f*sinf(pi*v)+.019f*v*cosf(7*a);
                return P{r*sinf(a),-.677f-.144f*v-.063f*w-.048f*v*w*w,(r-.046f)*w};
            };
            grid(120,14,{clothColor,canvas},neckEdge,3.65f,.22f);
            for(float edge:{0.f,1.f})pipe(144,[&](float u){return neckEdge(u,edge);},.011f,{clothColor,rib},true);
            for(int i=0;i<108;i++)pipe(3,[&](float v){
                float u=(i+.68f*v)/108;return neckEdge(u,.067f)+P{.008f*sinf(tau*u),0,.008f*cosf(tau*u)};
            },.002f,{ivory,satin});
            patch=front(.053f,.613f,.079f);
        }
        for(float side:{-1.f,1.f}){
            P anchor=sport?front(.211f*side,.98f,.009f):P{side*.17f,-.833f,.483f};
            egg(anchor,{.027f,.027f,.016f},{silver,metal});
            pipe(24,[&](float t){return anchor+P{.024f*cosf(tau*t),.024f*sinf(tau*t),.014f};},
                 .004f,{0x233459,metal},true);
            cord([&](float t){
                if(sport)return anchor+P{side*.011f*t,-.077f*t,.018f+.043f*t};
                return anchor+P{-side*.056f*t,-.241f*t,.014f+.111f*t};
            },sport?.007f:.012f,{sport?0x202942u:ivory,sport?hide:canvas},sport?.78f:1.f);
            P tip=cloth->points[offset-1].p;
            if(!sport)egg(tip,{.017f,.026f,.017f},{trim,metal});
            else{
                P down=unit(tip-cloth->points[offset-3].p),right=unit(cross({0,0,1},down));
                egg(tip,{.012f,.017f,.013f},{silver,metal});
                pipe(32,[&](float t){
                    float a=tau*t;
                    return tip+down*(.037f*(1-cosf(a)))+right*(.018f*sinf(a)*(1-.44f*cosf(a)));
                },.009f,{trim,hide},true,8);
            }
        }
    }
    if(winter||scout||(shirtstyle==0&&shirt>=3)){
        if(!scout){
            grid(10,32,{clothColor,rib},[&](float u,float v){
                return front(.042f*(u-.5f),v*(winter?.876f:1.f),.009f+.012f*sinf(pi*u));
            },.106f,height,false);
            for(float s:{-1.f,1.f})pipe(30,[&](float v){return front(s*.021f,v*(winter?.876f:1.f),.012f);},.006f,{clothColor,knit});
        }
        if(winter){
            // Reinforce the cable columns and bind the curved front opening in the trim yarn.
            for(float edge:{-1.f,1.f}){
                pipe(28,[&](float v){return front(edge*(.013f+.01f*v),.278f+.594f*v,.024f);},.008f,{trim,knit});
                for(float lane:{.048f,.139f,.207f})for(int h=0;h<2;h++)pipe(56,[&](float t){
                    float a=3.24f*tau*t+pi*h;
                    return front(edge*(lane+.0049f*sinf(a)),.184f+.691f*t,.008f+.006f*cosf(a));
                },.007f,{clothColor,knit},false,7);
            }
            for(int j=0;j<100;j++)pipe(6,[&](float t){
                return point((j+.91f*t)/100,.869f+.026f*sinf(pi*t),.012f);
            },.0061f,{clothColor,knit});
        }
        int nr=scout?2:1;
        for(int i=0;i<nr;i++){
            float x=scout?(i?.044f:-.044f):0;
            P c=front(x,scout?.781f:.63f,.037f);
            if(winter){
                c.y+=.015f;c.z+=.012f;
                egg(c,{.071f,.072f,.021f},{0xAA572B,hide});
                pipe(42,[&](float t){return c+P{.062f*cosf(t*tau),.062f*sinf(t*tau),.015f};},.009f,{0xECA358,hide},true);
            }else egg(c,{.045f,.046f,.021f},{gold,metal});
            pipe(28,[&](float t){return c+P{.04f*cosf(t*tau),.04f*sinf(t*tau),.014f};},.005f,{winter?0xCF8040u:gold,winter?hide:metal},true);
            if(winter)for(float s:{-1.f,1.f}){
                P q={.021f,.021f*s,0};
                for(float h:{-1.f,1.f})egg(c+q*h+P{0,0,.019f},{.007f,.007f,.004f},{0x643329,hide});
                seam(c-q+P{0,0,.02f},c+P{0,0,.036f},c+q+P{0,0,.02f},.0047f,{trim,canvas});
            }
        }
    }
    if((shirt==1&&!berryDress)||(shirt==3&&!scout)){
        grid(4,36,{silver,canvas},[&](float u,float v){return front(.017f*(u-.5f),v*(sport?.879f:1.f),.013f);},.043f,height,false);
        int teeth=17;
        for(float s:{-1.f,1.f}){
            pipe(36,[&](float v){return front(.011f*s,v*(sport?.879f:1.f),.014f);},.005f,{clothColor,rib});
            for(int i=0;i<teeth;i++){
                float v=(i+.5f+.19f*s)/teeth*(sport?.879f:1.f);
                seam(front(s*.007f,v,.018f),front(s*.003f,v,.023f),front(0,v,.021f),.0046f,{silver,metal},3);
            }
            if(sport){
                auto inset=[&](float u,float v){return front(s*(.076f+.029f*v+.048f*u),v*.875f,.011f);};
                grid(9,36,{ivory,canvas},inset,.132f,height,false);
                for(float edge:{0.f,1.f}){
                    pipe(36,[&](float v){return inset(edge,v);},.006f,{clothColor,satin});
                    for(int j=0;j<21;j++)pipe(3,[&](float t){
                        return inset(.056f+.889f*edge,(j+.68f*t)/21)+P{0,0,.004f};
                    },.0024f,{ivory,satin});
                }
            }
        }
        P c=sport?P{0,-.755f,.578f}:point(0,.375f,.046f);
        if(sport){
            auto track=[&](float u,float v){
                P edge=c+P{(u-.5f)*.067f,0,-.01f};
                P lower=front((u-.5f)*.015f,.57f,.039f);
                P q=mix(edge,lower,v);
                q.z=std::max(q.z+.085f*sinf(v*pi)*v,.565f+.051f*sinf(v*pi)-.033f*v);
                return q;
            };
            grid(8,32,{silver,canvas},track,.067f,.225f,false);
            for(float side:{-1.f,1.f})grid(4,32,{clothColor,canvas},[&](float u,float v){
                P p=track(.5f+.5f*side,v);
                return p+P{.017f*u*side,0,-.092f*u};
            },.096f,.225f,false);
            for(float edge:{0.f,1.f})pipe(32,[&](float v){return track(edge,v);},.008f,{clothColor,rib});
            for(int j=1;j<=10;j++){
                float t=j/10.f;
                seam(track(.135f,t),track(.5f,t)+P{0,.002f,.013f},track(.865f,t),.005f,{silver,metal},4);
            }
        }
        if(sport){
            pipe(10,[&](float t){return c+P{0,0,-.015f+.066f*t};},.0165f,{silver,metal},false,16);
            egg(c+P{0,0,.051f},{.022f,.021f,.008f},{silver,metal});
        }
        egg(c,{.027f,.036f,.017f},{silver,metal});
        pipe(32,[&](float t){
            float a=t*tau;return c+P{.027f*sinf(a)*(1-.32f*cosf(a)),.051f*cosf(a)-.051f,sport?.04f+.017f*(1-cosf(a)):.024f};
        },.009f,{trim,hide},true,8);
    }
    for(float s:{-1.f,1.f}){
        if(winter)badge(front(s*.093f,.654f,.023f),.092f,berry,1);
        if(scout){
            auto facing=[&](float u,float v){
                return front(s*(.024f+.004f*u+.005f*sinf(v*pi)),v,.016f);
            };
            pipe(28,[&](float v){return facing(0,v);},.009f,{ivory,canvas});
            for(int j=0;j<21;++j)pipe(3,[&](float t){return facing(1,(j+.67f*t)/21);},.0026f,{0xE4D298,canvas});
            auto pocket=[&](float u,float v){
                float w=(u-.5f)*.089f;
                float round=(2*u-1)*(2*u-1);
                return front(s*(.138f+w),.398f+v*(.365f-.045f*round),.023f+.037f*sinf(pi*u)*sinf(pi*v));
            };
            grid(16,14,{clothColor,canvas},pocket,.212f,.195f,false);
            for(float edge:{0.f,1.f})pipe(16,[&](float v){return pocket(edge,v);},.007f,{clothColor,canvas});
            pipe(24,[&](float u){return pocket(u,1);},.008f,{ivory,canvas});
            auto flap=[&](float u,float v){
                return pocket(u,v*(.28f+.109f*sinf(pi*u)))+P{0,0,.016f+.012f*sinf(pi*v)};
            };
            grid(16,8,{clothColor,canvas},flap,.205f,.074f,false);
            pipe(24,[&](float u){return flap(u,1);},.004f,{ivory,canvas});
            egg(flap(.5f,.75f)+P{0,0,.018f},{.033f,.033f,.022f},{gold,metal});
        }
    }
    if(shirtstyle==8){
        for(float side:{-1.f,1.f}){
            pipe(44,[&](float t){return front(side*(.108f*(1-t)*(1-t)+.012f),t,.019f);},.011f,{trim,satin});
            for(int i=0;i<3;i++){
                float v=.38f+i*.226f;
                pipe(30,[&](float t){return front(side*(.059f+.028f*cosf(tau*t)),v+.048f*sinf(tau*t),.026f);},.008f,{trim,satin},true);
            }
        }
        for(int i=0;i<3;i++)egg(front(0,.38f+i*.226f,.023f),{.026f,.024f,.024f},{trim,metal});
    }
    if(shirt==4&&shirtstyle==0){
        for(float s:{-1.f,1.f})seam({s*.276f,-.785f,.265f},{s*.131f,-.89f,.443f},{0,-.997f,.511f},.035f,{ivory,canvas});
        cord([&](float t){return P{0,-.935f-.24f*t,.541f+.06f*t};},.038f,{trim,satin},.6f);
    }
}

void Mesh::cloak(){
    part=7;
    if(capestyle==9){lionCape();return;}
    int n=ring(72),m=14;
    bool strawberry=capestyle==4,ballet=cape==3,midnight=capestyle==6,scholar=capestyle==2;
    bool frill=strawberry||capestyle==5||midnight;
    int layers=cape==2||ballet||scholar||midnight?2:1;
    for(int layer=layers-1;layer>=0;--layer){
        float open=scholar?(layer?0.f:.303f):frill?.121f:-.022f;
        float sweep=strawberry?.379f:midnight?.43f:ballet?.449f:.589f;
        float drop=ballet?.385f:midnight?.346f:.475f;
        if(layer)drop+=midnight?.168f:ballet?.133f:.056f;
        auto angle=[&](float u,float v){
            float gap=ballet?0.f:-.012f+open*v;
            return gap+(tau-2*gap)*u;
        };
        auto pattern=[&](float u,float v){
            float a=angle(u,v);
            float edge=.031f*sinf(11*a+.51f*v)+.032f*cosf(8*a-2*v);
            if(midnight||ballet)edge+=.032f*sinf(13*a-.67f*v+.48f*layer);
            float r=.514f+(sweep+edge)*v-layer*.043f;
            float y=-.752f-drop*v+v*.044f*sinf(7*a+v);
            y+=v*v*.035f*sinf(2*a);
            if(ballet){
                y+=v*v*(.066f*sinf(10*a+.73f*layer)+.053f*sinf(5*a-.35f));
                r+=v*v*(.062f*cosf(10*a+.73f*layer)-.043f*cosf(5*a));
            }
            if(scholar){
                y+=v*v*(.069f*cosf(4*a+.53f)+.024f*sinf(9*a));
                r+=v*.053f*cosf(5*a-1);
            }
            if(midnight){
                y+=v*v*(.056f*sinf(8*a+.53f*layer)-.025f*cosf(13*a));
                r+=v*v*(.043f*cosf(8*a+.53f*layer)+.069f*layer);
            }
            float depth=.456f+(.238f+edge)*v-layer*.036f;
            if(scholar&&layer)depth-=.009f*v;
            if(midnight)depth+=.049f*v*v*cosf(8*a+.53f*layer);
            return P{r*sinf(a),y,depth*cosf(a)};
        };
        unsigned base=offset;
        panel(n,m,pattern,(ballet?.695f:strawberry?.565f:.525f)-layer*.041f,ballet?.304f:.265f,ballet);
        if(scholar&&!layer){
            // The facing is sewn to a continuous lining. Match polar angles, not column
            // numbers: the open front has fewer degrees of fabric than the lining.
            unsigned under=base-(n+1)*(m+1);
            for(int j=1;j<=m;j++)for(int i=0;i<=n;i++){
                float v=float(j)/m,a=angle(float(i)/n,v);
                P inner=surface(under,n,m,(a+.012f)/(tau+.024f),v);
                P seam=inner+P{.043f*sinf(a),.056f*v,(.036f+.009f*v)*cosf(a)};
                auto& node=cloth->points[base+j*(n+1)+i];
                P drift=node.p-seam;
                P correction=limit(drift,.008f+.011f*v)-drift;
                node.p=node.p+correction;
                node.previous=node.previous+correction;
            }
        }else if(layer<layers-1)separate(n,m,base-(n+1)*(m+1));
        if(!layer){
            recordFront(base,n,m);
            if(midnight)tab=surface(base,n,m,.054f,.453f)+P{.011f,-.004f,.086f};
        }
        // Fine gathering fades into the pinned neck. The lining has its own phase.
        auto point=[&](float u,float v,float lift=0.f){
            float a=angle(u,v);
            float fine=sinf(23*a+.92f*v+.67f*layer)+.44f*cosf(32*a-1.4f*v);
            float ripple=(ballet?.019f:.007f)*fine*sinf(v*pi*.72f);
            P p=surface(base,n,m,u,v)+P{(ripple+lift)*sinf(a),.51f*ripple,(ripple+lift)*cosf(a)};
            return p;
        };
        Fabric outerFabric={mantle,strawberry?gingham:midnight?velvet:ballet?gauze:cape==1?stars:canvas};
        if(ballet)outerFabric.alpha=layer?113:159;
        else if(layer)outerFabric={scholar?0xADACE8u:trim,satin};
        grid(3*n,2*m,outerFabric,[&](float u,float v){return point(u,v);},4.f,drop,false);
        unsigned binding=frill?(midnight?0x67395Cu:ivory):cape==1?gold:trim;
        if(layer&&!ballet)binding=outerFabric.dye;
        if(midnight)binding=layer?mantle:0x724A69;
        // Bias binding rolls over the exposed front edge and bottom of each panel.
        if(!ballet)for(float edge:{0.f,1.f}){
            pipe(2*m,[&](float v){return point(edge,v);},ballet?.004f:.011f,{outerFabric.dye,satin});
            if(!layer)pipe(2*m,[&](float v){return point(.009f+.982f*edge,v,.005f);},.003f,{binding,satin});
        }
        auto hem=[&](float u){return point(u,1);};
        pipe(3*n,hem,ballet?.004f:.011f,{ballet?ivory:outerFabric.dye,satin},false,8);
        if(!layer){
            float seamV=.932f;
            int stitches=132;
            for(int j=0;j<stitches;j++)pipe(3,[&](float t){
                return point((j+t*.765f)/stitches,seamV,.005f+.002f*sinf(pi*t));
            },ballet?.0019f:.0033f,{binding,scholar?metal:satin});
        }
        if(strawberry||midnight){
            int lobes=strawberry?24:midnight?26:32;
            auto flounce=[&](float u,float v){
                float a=angle(u,1);
                float curl=.013f*v*sinf(tau*lobes*u);
                float radius=.031f*v+curl;
                float depth=strawberry?.085f+.026f*cosf(tau*lobes*u):.069f+.026f*cosf(tau*lobes*u);
                return hem(u)+P{radius*sinf(a),-v*depth,radius*cosf(a)};
            };
            grid(lobes*14,12,{binding,lace},flounce,(lobes+1)/13.f,1.f/12,false);
            pipe(lobes*14,[&](float u){return flounce(u,1);},strawberry?.006f:.004f,{binding,satin});
        }
        if(midnight&&!layer){
            // Embroidered scallops and knots follow the moving velvet, above the fine openwork.
            for(float shift:{0.f,.031f})pipe(360,[&](float u){
                float t=24*tau*u;
                return point(u,.823f+shift+.062f*cosf(t),.014f);
            },.0034f,{0xAD869F,satin});
            for(int i=0;i<24;i++){
                float u=(i+.5f)/24;
                P knot=point(u,.759f,.017f);
                egg(knot,{.009f,.012f,.007f},{silver,metal});
                for(float side:{-1.f,1.f})pipe(18,[&](float t){
                    return point(u+side*.006f*(1-cosf(t*tau)),.725f+.047f*sinf(t*tau),.014f);
                },.0031f,{0xAD869F,satin},true);
            }
        }
        if(strawberry)for(float u:{.074f,.926f}){
            P c=point(u,.608f,.047f);
            badge(c,.091f,berry,4);
            for(float side:{-1.f,1.f}){
                P blossom=point(u+side*.023f,.605f-side*.108f,.049f);
                seam(c,point(u+side*.015f,.58f,.052f),blossom,.004f,{leaf,canvas});
                egg(mix(c,blossom,.747f)+P{0,-.019f,.007f},{.011f,.023f,.005f},{leaf,satin},side*.583f);
                for(int j=0;j<5;j++){
                    float a=tau*j/5;
                    egg(blossom+tilt({0,.023f,.009f},a),{.012f,.019f,.008f},{ivory,satin},a);
                }
                egg(blossom+P{0,0,.016f},{.012f,.012f,.009f},{gold,enamel});
            }
        }
        if(scholar&&!layer){
            for(float start:{.052f,.8f}){
                for(int j=0;j<5;j++){
                    float u=start+.037f*j,v=.63f+(j%2)*.131f;
                    P c=point(u,v,.012f);
                    if(j)pipe(15,[&](float t){
                        return point(u-.037f*(1-t),v+(j%2?-.131f:.131f)*(1-t),.009f);
                    },.0026f,{gold,metal});
                    if(j==1)for(int k=0;k<8;k++){
                        float a=tau*k/8,r=k%2?.04f:.068f;
                        seam(c,c+tilt({0,r*.52f,.004f},a),c+tilt({0,r,0},a),.0034f,{ivory,satin},4);
                    }
                    egg(c,{.012f,.012f,.012f},{ivory,jewel});
                }
            }
        }
        if(ballet&&!layer){
            // Two arcs of embroidery pinned to the moving gauze, not the rigid clasp.
            for(float side:{-1.f,1.f})for(int j=0;j<24;j++){
                float t=j/23.f,u=side<0?.184f*t:1-.184f*t;
                P c=point(u,.209f+.242f*sinf(t*pi),.017f);
                egg(c,{.007f,.007f,.007f},{ivory,jewel});
                if(j%4==2)egg(c+P{0,-.015f,.004f},{.009f,.016f,.009f},{silver,metal});
            }
        }
    }
    auto facing=[&](float u,float v){
        float a=tau*u,r=.396f+.119f*v+.011f*sinf(3*pi*v+.49f*cosf(5*a));
        return P{r*sinf(a),-.501f-.276f*v-.021f*v*cosf(a),(r-.039f)*cosf(a)};
    };
    grid(n*2,16,{mantle,ballet?satin:velvet},facing,2.9f,.276f);
    collar({0,ballet?-.723f:-.694f,0},{.515f,-.014f,.469f},ballet?.047f:.059f,{mantle,ballet?satin:velvet});
    collar({0,-.759f,0},{.473f,-.022f,.427f},.089f,{mantle,ballet?satin:velvet});
    collar({0,-.805f,0},{.515f,-.022f,.48f},.012f,{mantle,satin});
    if(scholar||midnight){
        auto fold=[&](float u,float v){
            float a=tau*u,r=1-cosf(a);
            float pinch=.32f+.68f*clamp(r*3.21f);
            float lift=.022f*cosf(2*tau*v+sinf(3*a))+.028f*sinf(pi*v);
            float radius=.542f+.105f*pinch+lift;
            return P{radius*sinf(a),-.807f+.102f*r+.191f*v*pinch+.011f*cosf(8*a)*pinch*v,(radius-.069f)*cosf(a)};
        };
        grid(124,23,{mantle,velvet},fold,3.84f,.23f);
        pipe(150,[&](float t){return fold(t,.043f);},.008f,{mantle,satin},true);
        if(midnight)for(int j=-9;j<=9;++j){
            float u=j/54.f;
            egg(fold(u,.42f)+P{0,0,.007f},{.008f,.009f,.008f},{silver,metal});
        }
    }
    if(!neck)egg({0,-.83f,.508f},{.07f,.07f,.031f},{trim,metal});
}

void Mesh::frames(){
    part=6;
    float width=glasses==4?.316f:.286f,height=glasses==1?.263f:glasses==4?.227f:.208f;
    float radius=glasses==1?(neck==1?.021f:.016f):glasses==4?.039f:.023f;
    for(float s:{-1.f,1.f}){
        auto shape=[&](float t,float scale){
            float x=cosf(t*tau),y=sinf(t*tau);
            if(glasses!=1){x=copysignf(sqrtf(fabsf(x)),x);y=copysignf(sqrtf(fabsf(y)),y);}
            float z=.864f-.127f*x*scale-.028f*scale*scale;
            return P{s*(.373f+width*x*scale),.002f+height*y*scale,z};
        };
        pipe(ring(56),[&](float t){return shape(glasses==3?t*.546f:t,1);},radius,
            {frame,glasses==2?jewel:metal},glasses!=3,ring(10));
        grid(ring(52),8,{glasses==4?0x4079BEu:0xABCCFEu,lens,glasses==4?63u:21u},
            [&](float u,float v){return shape(u,.001f+.999f*v);},1.62f,.37f);
        P corner=shape(0,1);
        seam(corner,{s*1.084f,.013f,.526f},{s*.996f,-.028f,-.031f},radius,{frame,metal},16);
        egg(corner,{.041f,.036f,.033f},{frame,jewel});
        if(data[152]&&s>0){
            bool scholar=neck==2&&glasses==1;
            P clasp=scholar?P{.389f,-.735f,.416f}:P{-.027f,-.816f,.567f};
            cord([&](float t){return mix(mix(corner,{1.031f,-.592f,.738f},t),
                mix({.641f,-.798f,.65f},clasp,t),t);},
                glasses==4?.024f:scholar?.0026f:.011f,{frame,glasses==4?canvas:metal},.48f,true);
            if(scholar)chain(39,frame,.0093f);
            else if(glasses!=4)for(int j=1;j<12;j+=2)egg(cloth->points[offset-13+j].p,{.017f,.017f,.017f},{frame,metal});
        }
    }
    seam({-.374f+width,0,.946f},{0,.087f,.963f},{.374f-width,0,.946f},radius*1.1f,{frame,metal});
}
void Mesh::badge(P center,float size,unsigned color,int type){
    if(type==1){
        for(float side:{-1.f,1.f}){
            P p=center+P{.585f*side,-.28f,.46f}*size;
            egg(p,P{.506f,.548f,.409f}*size,{color,knit});
            seam(p+P{-.29f,.24f,.296f}*size,p+P{-.215f,.43f,.47f}*size,
                p+P{.036f,.338f,.31f}*size,.049f*size,{0xFFB09F,satin});
            P q=center+P{.343f*side,.812f,.423f}*size;
            egg(q,P{.193f,.431f,.108f}*size,{leaf,knit},-side*1.109f);
            P d=tilt({0,.316f*size,0},-side*1.109f);
            seam(q-d,q+P{0,0,.21f*size},q+d,.026f*size,{0xCAD663,canvas},6);
            seam(p,center+P{.16f*side,.31f,.48f}*size,center+P{0,.96f,.39f}*size,.09f*size,{leaf,canvas});
        }
    }else if(type==2){
        auto moon=[&](float u,float v){
            float a=pi*(u-.5f),h=sinf(a);
            float outer=.187f-.938f*cosf(a),inner=.187f-.527f*powf(std::max(0.f,cosf(a)),1.51f);
            return center+P{outer+(inner-outer)*v+.201f*h*h,.897f*h,.182f*sinf(pi*v)*cosf(a)}*size;
        };
        grid(42,10,{color,metal},moon,size*2.37f,size*.48f,false);
        for(float edge:{0.f,1.f})pipe(44,[&](float t){return moon(t,edge);},size*.061f,{color,metal});
        for(int j=0;j<6;j++)egg(moon((j+1)/7.f,.49f)+P{0,0,size*.135f},P{.074f,.074f,.056f}*size,{ivory,jewel});
    }else if(type==5||type==6){
        auto shape=[&](float u,float v){
            float a=tau*u;
            float x=sinf(a),y=cosf(a);
            if(type==6){x=x*x*x;y=.8125f*y-.31f*cosf(2*a)-.125f*cosf(3*a)-.0625f*cosf(4*a);}
            else{
                int j=std::min(9,int(10*u));float t=10*u-j;
                float r0=j%2?.445f:1.f,r1=j%2?1.f:.445f;
                x=r0*sinf(pi*j/5)*(1-t)+r1*sinf(pi*(j+1)/5)*t;
                y=r0*cosf(pi*j/5)*(1-t)+r1*cosf(pi*(j+1)/5)*t;
            }
            return center+P{x*v,y*v,.471f*(1-v*v)}*size;
        };
        grid(type==6?60:10,type==6?12:3,{color,type==6?enamel:crystalCut},shape,size*4,size);
        if(type==6&&part==10)pipe(60,[&](float u){return shape(u,1);},.068f*size,{silver,metal},true,8);
    }else{
        auto fruit=[&](float a,float b){
            float r=(.78f+.286f*sinf(b))*cosf(b);
            return center+P{r*sinf(a),.897f*sinf(b),.84f*r*cosf(a)}*size;
        };
        grid(32,24,{color,enamel},[&](float u,float v){
            return fruit(tau*u,(v-.5f)*3.141f);
        },4*size,2*size);
        if(part==9)pipe(64,[&](float t){
            float a=tau*t;return center+P{(.78f+.286f*cosf(a))*sinf(a),.897f*cosf(a),.18f}*size;
        },size*.063f,{gold,metal},true,10);
        for(int row=0;row<4;++row){
            float b=-.839f+.425f*row;
            for(int j=0;j<3+(row%2);++j){
                float a=(j-1-.5f*(row%2))*.644f;
                P p=fruit(a,b);
                egg(p,P{.041f,.079f,.036f}*size,{0xFFCF76,enamel},-.22f*a);
            }
        }
        for(int i=-2;i<=2;i++){
            float angle=-.632f*i;
            P p=center+P{.295f*i,.718f-.087f*i*i,.525f-.059f*i*i}*size;
            egg(p,P{.154f,.316f,.099f}*size,{leaf,canvas},angle);
            P d=tilt({0,.226f*size,0},angle);
            seam(p-d,p+P{0,0,.18f*size},p+d,.019f*size,{0xB8D580,satin},6);
        }
        seam(center+P{0,.691f,.439f}*size,center+P{-.025f,1.04f,.346f}*size,
            center+P{-.236f,1.15f,.311f}*size,.064f*size,{leaf,canvas});
    }
}

void Mesh::bow(P center,float size,unsigned color,float angle){
    auto at=[&](P q){return center+tilt(q,angle)*size;};
    Fabric ribbon={color,satin};
    for(float side:{-1.f,1.f}){
        // A continuous folded ribbon, gathered where it enters the centre knot.
        auto loop=[&](float u,float v){
            float a=u*tau,t=.5f-.5f*cosf(a),w=2*v-1;
            float r=.102f+.379f*sinf(1.71f*t);
            float pleat=.061f*sinf(w*6.7f-.303f)*(1-t)+.036f*cosf(w*4.62f);
            return at({side*(.056f+t*(.898f-.056f*w*w+.044f*w)),
                .132f*t+w*r+.026f*sinf(a),(.143f+.063f*t)*sinf(a)-.059f*t+pleat});
        };
        grid(72,30,ribbon,loop,size*2.14f,size*.924f);
        for(float v:{0.f,1.f}){
            pipe(72,[&](float u){return loop(u,v);},.014f*size,{color,satin},true,10);
            pipe(72,[&](float u){return loop(u,.033f+.934f*v);},.005f*size,{ivory,satin},true,8);
        }
        const bool sugar=part==9&&hat==4,tie=part==10&&neck==4;
        auto draft=[&](float u,float v){
            float w=2*u-1;
            P p;
            if(sugar){
                // The short wing sits above the visor. The longer end curves around the eye.
                bool shortEnd=side<0;
                float x=shortEnd?-.86f:.89f,y=shortEnd?-.29f:-1.07f;
                float width=.083f+.157f*sinf(1.66f*v);
                float cut=shortEnd?0:.17f*(1-fabsf(w))*v*v;
                p=center+P{.071f*side+x*v+(shortEnd?.28f:.93f)*w*width,
                    y*v+cut+(shortEnd?-.97f:.39f)*w*width-.103f*sinf(pi*v),
                    .09f+.154f*sinf(pi*v)+.078f*v-.046f*w*w+.028f*w*sinf(pi*v)}*size;
                fitFace(p,.041f);
            }else if(tie){
                p=center+P{side*(.019f+.115f*v)+w*(.022f+.017f*v),
                    -.51f*v+.036f*w*side*v,.024f+.147f*v+.035f*sinf(1.51f*pi*v)-.009f*w*w};
                drape(p,.054f);
            }else{
                p=at({side*(.12f+.379f*v)+w*(.127f+.062f*v),
                    -(side>0?1.025f:.761f)*v+.155f*v*v*(1-fabsf(w)),
                    .17f*v+.21f*sinf(pi*v)-.029f*w*w});
                if(part==9)fitFace(p,.031f);
                else drape(p,.046f);
            }
            return p;
        };
        unsigned start=offset;
        float reach=tie?.182f:sugar?(side<0?.073f:.125f):.071f;
        panel(10,18,draft,tie?.83f:.55f,reach,false);
        auto satinTail=[&](float u,float v){return surface(start,10,18,u,v);};
        grid(24,36,ribbon,satinTail,tie?.072f:.43f*size,tie?.51f:size,false);
        for(float u:{0.f,1.f}){
            pipe(36,[&](float t){return satinTail(u,t);},.009f*size,{color,satin},false,8);
            pipe(32,[&](float t){return satinTail(.049f+.902f*u,t)+P{0,0,.0012f};},.0039f*size,{ivory,satin});
        }
        pipe(24,[&](float u){return satinTail(u,1);},.009f*size,ribbon);
    }
    grid(40,16,ribbon,[&](float u,float v){
        float a=u*tau,edge=1-.069f*cosf(2*tau*v);
        return at({.172f*sinf(a)*edge,.409f*(v-.5f),.058f+.183f*cosf(a)*edge});
    },1.11f*size,.409f*size);
    egg(at({0,0,.061f}),P{.161f,.231f,.176f}*size,{color,satin},angle);
}
// Short shearling on the hood, combed pile on the lion trim and long radial tufts
// on the three pompoms share the same strand renderer but use different grooms.
void Mesh::pompom(P at,float radius,unsigned dye){
    unsigned first=(unsigned)vertices.size();
    grid(52,28,{dye,pom},[&](float u,float v){
        float a=u*tau,b=(v-.5f)*3.14f;
        P dir={sinf(a)*cosf(b),sinf(b),cosf(a)*cosf(b)};
        float tuft=1+.025f*cosf(13*dir.y+3*sinf(17*dir.x))+.027f*sinf(18*dir.z);
        return at+dir*(radius*.842f*tuft);
    },tau*radius,pi*radius);
    groom(first,52,28,11400,radius*.249f);
}

// A padded ruyi appliqué with two turned ends. The gold couching, celadon
// thread and red field follow a tangent frame on either the hat or the cape.
void Mesh::ruyi(P at,P across,P up,float size,unsigned dye){
    const Fabric gilt={0xF5B84D,couching};
    P n=unit(cross(across,up));
    auto relief=[&](float x,float y,float z){return at+(across*x+up*y+n*z)*size;};
    auto petal=[&](float u,float v,float z){
        float a=(2*u-1)*1.78f;
        float r=.75f+.122f*cosf(6.47f*a);
        return relief(r*sinf(a)*v*1.25f,(r*cosf(a)-.224f+.115f*sinf(2.1f*a)*sinf(2.1f*a))*v,z+.127f*(1-v*v));
    };
    grid(102,9,{dye,brocade},[&](float u,float v){return petal(u,v,.006f);},size*3.31f,size*.71f,false);
    if(size>.2f)grid(72,16,{dye,brocade},[&](float u,float v){
        float a=tau*u,b=(v-.5f)*3.141f;
        return relief(.96f*cosf(b)*sinf(a),.363f*sinf(b)-.145f,.231f*cosf(b)*cosf(a)-.12f);
    },size*5.31f,size*1.53f);
    pipe(98,[&](float u){return petal(u,1,.022f);},size*.073f,gilt,false,14);
    pipe(98,[&](float u){return petal(u,.88f,.04f);},size*.057f,{0xA5D2BB,couching},false,12);
    pipe(98,[&](float u){return petal(u,.794f,.078f);},size*.039f,gilt,false,10);
    for(float sign:{-1.f,1.f}){
        auto spiral=[&](float u,float offset){
            float a=2.97f-u*6.7f,r=.364f-.279f*u;
            return relief(sign*(.731f+r*cosf(a)),r*sinf(a)-.333f,.103f+offset);
        };
        pipe(48,[&](float u){return spiral(u,0);},size*.092f,gilt,false,14);
        pipe(48,[&](float u){return spiral(u,.071f);},size*.043f,{0x8AC7B1,couching},false,10);
        for(float t:{0.f,1.f})egg(spiral(t,.01f),P{.092f,.092f,.092f}*size,gilt);
    }
    for(float sign:{-1.f,1.f}){
        pipe(32,[&](float t){return relief(.097f*sinf(t*pi)*sign,.37f-.493f*t,.142f);},size*.023f,gilt);
        if(size>.2f){
            pipe(44,[&](float t){
                float x=.525f*t;
                return relief(x*sign,-.248f+.801f*x+.074f*sinf(t*tau),.124f);
            },size*.031f,{0xFF9D3D,couching});
            pipe(32,[&](float t){
                return relief(sign*(.086f+.226f*t),.097f-.107f*t+.043f*sinf(pi*t),.141f);
            },size*.015f,gilt);
        }
    }
    egg(relief(0,.13f,.124f),P{.068f,.175f,.046f}*size,{0xFEA32B,bronze});
}

void Mesh::lionBrow(){
    const unsigned fur=0xFFF5EE;
    for(float sign:{-1.f,1.f}){
        P seat={sign*.399f,.832f,.444f};
        egg(seat+P{0,-.011f,-.071f},{.25f,.237f,.271f},{hatColor,brocade});
        // A padded red facing closes the space behind the brows in profile.
        egg(seat+P{.005f*sign,.003f,.065f},{.258f,.222f,.156f},{hatColor,velvet});
        P globe=seat+P{sign*-.007f,.005f,.19f};
        egg(globe,{.154f,.139f,.074f},{0xF9A338,bronze});
        pipe(74,[&](float u){return globe+P{.153f*sinf(tau*u),.139f*cosf(tau*u),.025f};},
            .0085f,{0xFFD487,bronze},true,10);
        P pupil=globe+P{-.009f*sign,.015f,.064f};
        egg(pupil,{.099f,.094f,.067f},{0x151223,lacquer});
        pipe(68,[&](float u){return pupil+P{.098f*sinf(tau*u),.093f*cosf(tau*u),0};},
            .0075f,{0x673222,bronze},true,8);
        // Crescent brows are thick at the forehead and narrow into the cheek.
        auto brow=[&](float u,float v){
            float a=3.343f-v*5.4f,b=tau*u;
            float r=(.046f+.009f*cosf(a))*(.021f+.979f*clamp(v*8)*clamp((1-v)*8));
            return seat+P{sign*((.228f+r*cosf(b))*sinf(a)+.009f),
                (.202f+r*cosf(b))*cosf(a)+.013f*sinf(a),.216f+r*sinf(b)};
        };
        unsigned first=(unsigned)vertices.size();
        grid(28,84,{fur,shearling},brow,.378f,1.13f);
        for(size_t i=first;i<vertices.size();i++){
            auto& vert=vertices[i];
            if(sign>0)vert.n=vert.n*(-1);
        }
        groom(first,28,84,14800,.038f);
    }
    egg({0,.948f,.206f},{.27f,.098f,.172f},{hatColor,velvet});
    pompom({0,1.119f,.343f},.184f,hatColor);
    ruyi({0,.851f,.694f},{1,0,0},{0,1.086f,-.327f},.271f,hatColor);
}

void Mesh::festivalHood(){
    bool lion=hat==9;
    const unsigned cream=0xFFF4E6;
    auto hood=[&](float u,float v){
        float a=u*tau,w=cosf(a),d=sinf(a);
        float retreat=lion?-.709f*clamp(.855f+.65f*w)+1.033f*clamp(.109f-1.32f*w):-.539f-.181f*w*w;
        float t=retreat+(1.57f-retreat)*v,c=cosf(t);
        float soft=.011f*sinf(17*a+3*t)+.009f*cosf(31*a-8*t)+.016f*cosf(31*t+2.9f*sinf(14*a));
        float r=c*(1+soft*c*(lion?.293f:1.f));
        P p={1.097f*r*d*(1-.086f*r*w),.927f*r*w-.026f,-.929f*sinf(t)};
        if(!lion){
            // Rounded clusters under the individual loops of fleece.
            float clump=sinf(54*p.x+1.63f*sinf(39*p.z))+sinf(57*p.y+.84f*sinf(44*p.x))+cosf(62*p.z+1.53f*sinf(43*p.y));
            p=p*(1+.0067f*clump-.0019f*clump*clump);
        }
        return p;
    };
    unsigned first=(unsigned)vertices.size();
    int cols=lion?178:314,rows=lion?76:124;
    grid(cols,rows,{hatColor,lion?brocade:fleece},hood,6.32f,2.25f);
    for(size_t i=vertices.size()-cols-1;i<vertices.size();i++)vertices[i].n={0,0,-1};
    if(!lion)groom(first,cols,rows,123800,.02f);
    auto rim=[&](float u){
        float a=tau*u;
        P p=hood(u,0);
        if(lion)p.y+=.046f*expf(-37*sinf(a)*sinf(a))-.012f;
        else p.y-=.017f*std::max(0.f,cosf(a));
        return p+P{.018f*sinf(a),.019f*cosf(a),.019f};
    };
    // Turn the wool under the face opening so oblique views see the
    // underside of the hood instead of the neck piece behind it.
    if(!lion){
        first=(unsigned)vertices.size();
        grid(216,6,{hatColor,fleece},[&](float u,float v){
            P p=rim(u);
            return p+P{-.06f*p.x,-.076f*p.y,-.203f}*v;
        },5.78f,.16f);
        groom(first,216,6,12300,.014f);
    }
    first=(unsigned)vertices.size();
    pipe(216,rim,lion?.065f:.066f,{lion?cream:hatColor,lion?shearling:fleece},true,20);
    groom(first,20,216,lion?49300:48600,lion?.042f:.024f);
    if(lion)for(float sign:{-1.f,1.f}){
        for(int j=0;j<2;j++){
            float u=sign*(j?.253f:.176f),v=j?.089f:.061f;
            P p=hood(u,v);
            P x=unit(hood(u+.002f,v)-hood(u-.002f,v));
            P normal=unit(cross(x,hood(u,v+.002f)-hood(u,v-.002f)));
            P up=unit(cross(normal,x));
            ruyi(p+normal*.029f,x,up,j?.122f:.117f,hatColor);
        }
    }
    if(lion)lionBrow();
    else{
        // Rolled fleece locks across the forehead, broad at the base and curled
        // back into themselves at the tip.
        for(int i=-1;i<=1;i++){
            float scale=i?.745f:1.084f;
            auto curl=[&](float t){
                float a=3.32f-t*8.32f,r=scale*(.203f-.178f*t+.0045f*cosf(61*t));
                return P{i*.405f+(i<0?-1:1)*r*cosf(a),.75f-.076f*abs(i)+r*sinf(a),
                         .605f+.145f*t-.034f*abs(i)};
            };
            first=(unsigned)vertices.size();
            pipe(108,curl,.078f*scale,{hatColor,lock},false,20);
            groom(first,20,108,12400,.021f);
            first=(unsigned)vertices.size();
            egg(curl(1),P{.078f,.078f,.078f}*scale,{hatColor,lock});
            groom(first,28,14,1040,.02f);
        }
    }
    for(float sign:{-1.f,1.f}){
        // A chased scroll is cut into the horn before the normals are measured.
        // The paired raised lip catches the light on the edge of the incision.
        auto center=[&](float t){
            float a=(lion?2.89f:3.03f)-(lion?7.86f:8.96f)*t;
            float r=lion?.314f-.292f*t:.221f-.223f*t;
            float front=lion?.109f+.286f*t+.054f*sinf(a):.107f+.411f*t+.005f*sinf(a)-.061f*t*t*t*t;
            // The horns sit on the fabric ahead of the ear openings, with a
            // rounded root seated inside the hem rather than a cut cylinder.
            float base=clamp(1-t/.136f);
            front+=lion?.289f-.151f*t:.234f-.086f*t;
            front+=.087f*(1-expf(-180*t*t))*(1-t);
            float x=(lion?1.039f:1.005f)+r*cosf(a)-base*base*(lion?.027f:.079f);
            float y=(lion?.468f:.354f)+r*sinf(a)-base*base*.035f;
            return P{sign*x,y,front};
        };
        auto chase=[](float u,float t){
            float x=4*u+.29f*sinf(16*t);
            float y=5.17f*t+.092f*cosf(8*pi*u);
            x=x-floorf(x)-.5f;y=y-floorf(y)-.5f;
            float r=sqrtf(x*x+y*y);
            float weight=clamp(11*(.493f-r))*clamp(31*r);
            float distance=fabsf(sinf(atan2f(y,x)*.5f-r*9.1f))*r/(r+.067f);
            float line=clamp(1-distance*4.54f);
            float ridge=clamp(1-fabsf(distance-.236f)*6.1f);
            float band=clamp(1-78*fabsf(t-.39f-.012f*sinf(3*tau*u)));
            return (ridge*.47f-line*line)*weight-.76f*band;
        };
        auto horn=[&](float u,float v){
            float a=tau*u;
            P along=unit(center(v+.0003f)-center(v-.0003f));
            P right=unit({-along.y,along.x,0}),up=cross(along,right);
            // Roll the last few rings back into a single rounded tip. The
            // horn keeps a continuous grain all the way round the turn.
            float width=lion?.022f+.165f*powf(1-v,.882f):.04f+.113f*powf(1-v,.717f)+.021f*v*v*v;
            float cap=std::max(clamp((v-.933f)/.067f),clamp(1-v/(lion?.131f:.096f)));
            width*=sqrtf(1-cap*cap);
            float bump=lion?.041f*chase(u,v):.015f*cosf(15*tau*v+.37f*sinf(a))+.0011f*cosf(27*a+2*v);
            return center(v)+(right*cosf(a)+up*sinf(a))*(width*(1+bump));
        };
        Fabric shade=lion?Fabric{0xE89A40,bronze}:Fabric{0xF8AA61,hornGold};
        grid(lion?244:166,lion?482:318,shade,horn,.74f,1);
    }
}

void Mesh::bell(unsigned start,float r,float wire,Fabric metalwork){
    // The chain solver tracks the centre of mass. Render the link only as
    // far as the eye at the top of the moving bell. Its shell, flowers and
    // slot all turn together, with a shallower tilt towards the padded scarf.
    const auto* nodes=cloth->points.data()+start;
    P center=nodes[12].p,mount=nodes[0].p,axis=mount-center;
    P up=unit({axis.x,axis.y,.249f*axis.z});
    P right=unit({up.y,-up.x,0}),front=cross(right,up);
    auto point=[&](float x,float y,float z){return center+(right*x+up*y+front*z)*r;};
    P socket=point(0,1.16f,0);
    P bend=nodes[3].p-mix(mount,center,.25f);
    P control=mix(mount,socket,.5f)+limit(bend,.21f*len(mount-socket));
    // Swaged ends rotate about the ring and the moving socket.
    for(float t:{.088f,.91f}){
        P cap=mix(mix(mount,control,t),mix(control,socket,t),t);
        egg(cap,P{1.48f,1.48f,1.48f}*wire,metalwork);
    }
    pipe(12,[&](float t){return mix(mix(mount,control,t),mix(control,socket,t),t);},wire,metalwork,false,10);
    grid(96,48,{0xFFC567,bellGold},[&](float u,float v){
        float a=tau*u,b=(v-.5f)*3.1414f;
        return point(cosf(b)*sinf(a),.949f*sinf(b),cosf(b)*cosf(a));
    },1,1);
    pipe(84,[&](float u){return point(1.004f*sinf(tau*u),.035f,1.004f*cosf(tau*u));},
        r*.062f,{0xF7AE44,bronze},true,12);
    pipe(36,[&](float u){return point(.085f*sinf(tau*u),1.017f+.143f*cosf(tau*u),-.085f*sinf(tau*u));},
        r*.046f,{0xF3AF49,bronze},true,10);
    if(r>.12f)for(float side:{-1.f,1.f}){
        auto petal=[&](float u){
            float a=tau*u,w=.172f+.027f*cosf(5*a)-.008f*cosf(10*a);
            float x=side*(.395f+w*sinf(a)),y=.46f+w*cosf(a);
            return point(x,y,sqrtf(clamp(1-x*x-y*y/.9f))+.004f);
        };
        pipe(92,petal,r*.015f,{0xB96423,bronze},true,8);
        for(int i=0;i<5;i++){
            float x=side*(.395f+.069f*sinf(tau*i/5)),y=.46f+.069f*cosf(tau*i/5);
            egg(point(x,y,sqrtf(1-x*x-y*y/.9f)),P{.014f,.014f,.014f}*r,{0xDF8433,bronze});
        }
        egg(point(.395f*side,.46f,.764f),P{.028f,.028f,.028f}*r,{0xE6832A,bronze});
    }
}

void Mesh::bellScarf(){
    Fabric yarn={trim,woolYarn};
    // The upper plait holds the collar. The lower one hangs from the same knit.
    unsigned collarBase=offset;
    panel(32,3,[&](float u,float v){
        float a=tau*u,x=sinf(a),z=cosf(a);
        float r=.778f-.03f*v*x*x,front=std::max(0.f,z);
        float dip=.061f*front*front*(.21f+v)+.062f*x*front*v;
        return P{r*x,-.691f-.133f*v-(.174f+.081f*v)*z+.046f*sinf(2*a+v*2)-dip,(r-.079f)*z};
    },.49f,.079f,true);
    // The inset rib knit stretches between the two braids during a hard stop.
    grid(192,8,yarn,[&](float u,float v){
        float a=tau*u,r=.051f+.011f*cosf(64*a+2.1f*v);
        return surface(collarBase,32,3,u,v)+P{r*sinf(a),0,r*cosf(a)};
    },4.86f,.236f);
    for(int j=0;j<2;j++){
        auto loop=[&](float u,float lift,float across){
            return surface(collarBase,32,3,u,float(j))+P{lift*sinf(tau*u),across,lift*cosf(tau*u)};
        };
        pipe(132,[&](float u){return loop(u,0,0);},.112f,yarn,true,18);
        for(int lane=0;lane<3;lane++){
            unsigned first=(unsigned)vertices.size();
            pipe(356,[&](float u){
                float t=18*tau*u+tau*lane/3;
                return loop(u,.091f+.028f*sinf(2*t),.079f*cosf(t));
            },.057f,yarn,true,12);
            groom(first,12,356,7210,.011f);
        }
    }
    P knot={-.55f,-.866f,.75f};
    P firstPom{};
    for(int i=0;i<2;i++){
        auto tail=[&](float u,float t){
            float x=i?-.264f:-.595f,y=i?-.672f:-.469f;
            P across=unit({-y,x,.12f});
            float wave=sinf(pi*t);
            return knot+P{x*t-.054f*wave,y*t-.028f*wave,.032f*t+.048f*wave+.046f*i}
                   +across*((u-.5f)*.216f);
        };
        unsigned base=offset;
        panel(6,16,tail,i?.81f:.74f,.274f,false,Edge::streamer);
        auto* nodes=cloth->points.data()+base;
        if(!i)firstPom=nodes[16*7+3].p;
        else{
            P span=nodes[16*7+3].p-firstPom;
            P push=unit(span)*std::max(0.f,.368f-len(span));
            for(int j=1;j<=16;j++)for(int k=0;k<=6;k++){
                auto& node=nodes[j*7+k];
                P adjust=push*(j*j/256.f);
                node.p=node.p+adjust;node.previous=node.previous+adjust;
            }
        }
        auto band=[&](float u,float v,float d=0.f){
            return surface(base,6,16,u,v)+P{0,0,d};
        };
        pipe(56,[&](float t){return band(.5f,.865f*t);},.103f,yarn,false,14);
        for(float u:{.221f,.751f})for(int k=0;k<3;k++){
            unsigned first=(unsigned)vertices.size();
            pipe(92,[&](float t){
                float phase=tau*(4.85f*t+k/3.f);
                return band(u+.132f*cosf(phase),.863f*t,.067f+.015f*sinf(2*phase)-.039f*t*t*t);
            },.034f,yarn,false,10);
            groom(first,10,92,551,.011f);
        }
        pompom(band(.5f,1),.192f,0xFFF6EF);
    }
    egg(knot,{.167f,.164f,.158f},yarn);
    unsigned knotBase=(unsigned)vertices.size();
    for(int k=0;k<3;k++)pipe(96,[&](float t){
        float phase=tau*t,a=2*phase+tau*k/3;
        P wrap=tilt({.072f*cosf(a),.134f*cosf(phase),.16f*sinf(phase)+.023f*sinf(2*a)},-.6f);
        return knot+wrap+P{0,0,.036f};
    },.053f,yarn,true,12);
    for(int i=0;i<3;i++)groom(knotBase+i*97*13,12,96,853,.012f);
    P anchor={.179f,-.813f,.893f};
    pipe(52,[&](float u){return anchor+P{.073f*sinf(tau*u),.079f*cosf(tau*u),0};},
         .012f,{0xF6B453,bronze},true,10);
    // A flat knitted keeper wraps through the top of the bail and tucks
    // behind the braid. There is no exposed cut end when the head turns.
    grid(32,68,yarn,[&](float u,float v){
        float a=tau*v,b=tau*u;
        float r=.017f*sinf(b);
        return anchor+P{.049f*cosf(b),.081f+(.034f+r)*cosf(a),-.092f+(.149f+r)*sinf(a)};
    },.214f,.571f);
    // Keep the bell in front of both moving braids. Constrain the last particle
    // before drawing the hanging link so it stays attached through reversals.
    unsigned link=offset;
    panel(0,12,[&](float,float t){return anchor+P{0,-.079f-.229f*t,.158f*t};},.81f,.138f,false);
    auto* nodes=cloth->points.data()+link;
    P& p=nodes[12].p;
    P old=p;
    p.y=std::min(p.y,nodes[0].p.y-.224f);
    drape(p,.198f);
    for(int row:{0,3})for(int i=-12;i<=12;i++){
        P delta=p-surface(collarBase,32,3,(i<0?1:0)+i/96.f,float(row)/3);
        float h=.367f*.367f-delta.x*delta.x-delta.y*delta.y;
        if(h>0)p.z+=std::max(0.f,sqrtf(h)-delta.z);
    }
    nodes[12].previous=nodes[12].previous+(p-old);
    bell(link,.211f,.009f,{0xF2A34C,bronze});
}

void Mesh::lionCape(){
    constexpr int cols=96,rows=13;
    auto pattern=[&](float u,float v){
        float a=tau*u,x=sinf(a),z=cosf(a);
        float wave=.5f-.5f*cosf(a*8);
        float drop=.217f+.195f*wave+.035f*z;
        float round=.133f*sinf(v*2.31f);
        float r=.57f+v*(.138f+.065f*wave)+round;
        float pad=expf(-19*x*x)*clamp(z)*(.022f+.142f*sinf(pi*v)-.108f*v);
        return P{r*x,-.653f-.033f*z-drop*v,(r-.068f)*z+pad};
    };
    unsigned base=offset;
    panel(cols,rows,pattern,.46f,.188f,true);
    recordFront(base,cols,rows);
    auto rim=[&](float u,float v,float lift=0.f){
        float a=tau*u;
        return surface(base,cols,rows,u,v)+P{sinf(a),.46f,cosf(a)}*lift;
    };
    grid(256,28,{mantle,brocade},[&](float u,float v){return rim(u,v);},5.12f,.416f);
    // Turn the lining into the neck opening to close the seam in a top view.
    grid(128,5,{mantle,brocade},[&](float u,float v){
        P edge=rim(u,0);
        return edge+P{-.23f*edge.x,.064f,-.23f*edge.z}*v;
    },3.6f,.126f);
    for(float v:{.111f,.72f})pipe(264,[&](float u){return rim(u,v,.016f);},.022f,{0xFABE55,couching},true,14);
    pipe(268,[&](float u){return rim(u,.68f,.03f);},.008f,{0xFFF0C9,couching},true,10);
    unsigned first=(unsigned)vertices.size();
    pipe(288,[&](float u){return rim(u,.984f,.008f);},.068f,{0xFFF1E8,shearling},true,20);
    groom(first,20,288,40700,.043f);
    for(int j=0;j<8;j++){
        float u=(j+.5f)/8;
        P x=unit(rim(u+.005f,.496f)-rim(u-.005f,.496f));
        P y=rim(u,.417f)-rim(u,.576f);
        ruyi(rim(u,.483f,.016f),x,unit(y-x*dot(y,x)),.134f,mantle);
    }
    for(int i=0;i<cols;i++)lionHem[i]=rim(float(i)/cols,.984f,.008f);
    frog=rim(0,.268f,.04f);
    if(neck==9){
        // A padded tab follows the moving neckline and tapers into the frog.
        auto fastening=[&](float u,float v){
            float a=tau*u;
            float h=.041f-.019f*v;
            P p=rim(0,.164f+.104f*v,-.044f*(1-v));
            return mix(p,frog,v*v)+P{(.112f-.074f*v)*cosf(a),h*sinf(a),-.011f+.012f*sinf(a)};
        };
        grid(32,13,{mantle,brocade},fastening,.581f,.171f);
        for(float u:{0.f,.5f})pipe(24,[&](float v){return fastening(u,v);},.007f,{0xF0AB43,couching},false,8);
    }
    if(neck==9)for(int j=0;j<2;j++){
        float u=j?.137f:.863f;
        P hook=rim(u,.508f);
        tasselAnchor[j]=hook+P{j?.044f:-.044f,-.006f,.096f};
        guardHem(tasselAnchor[j],.132f);
        P tie=tasselAnchor[j];
        for(float sign:{-1.f,1.f}){
            P from=hook+P{sign*.015f,sign*.021f,-.008f};
            P loop=mix(from,tie,.54f)+P{.012f*sign,.031f*sign,.003f};
            seam(from,loop,tie,.017f,{trim,floss},14);
            egg(from,{.024f,.026f,.02f},{trim,floss});
        }
    }
}

void Mesh::lionKnots(){
    Fabric gilt={0xF5B34F,bronze};
    auto knot=[&](P at,int turns,float radius,Fabric cordColor){
        for(int j=0;j<turns;j++){
            float angle=j*tau/turns;
            pipe(34,[&](float t){
                float a=t*tau;
                return at+tilt(P{.053f*sinf(a),.084f*(1-cosf(a)),.01f*sinf(a*2)}*radius,angle);
            },.023f*radius,cordColor,true,12);
        }
        egg(at,P{.052f,.052f,.064f}*radius,cordColor);
    };
    if(capestyle!=9||!cape)collar({0,-.708f,0},{.6f,-.032f,.566f},.047f,{trim,brocade});
    bool attached=cape&&capestyle==9;
    P clasp=attached?frog:P{0,-.754f,.635f};
    if(!attached)drape(clasp,.07f);
    for(float sign:{-1.f,1.f}){
        if(!attached)seam({sign*.511f,-.661f,.21f},{sign*.384f,-.671f,.592f},clasp,.014f,gilt,32);
        pipe(50,[&](float u){
            float a=tau*u;
            return clasp+P{sign*(.076f-.088f*cosf(a)),.043f*sinf(a),.016f*sinf(2*a)};
        },.017f,gilt,true,10);
    }
    pipe(42,[&](float u){
        float a=tau*u;return clasp+P{.049f*cosf(a),.055f+.055f*sinf(a),0};
    },.015f,gilt,true,10);
    for(int j=-1;j<=1;j++)egg(clasp+P{.027f*j,0,.024f},{.022f,.047f,.037f},gilt);
    lionCord(clasp,{0,-.159f,attached?.1f:.164f},.012f,gilt,.114f,true);
    for(int i=0;i<2;i++){
        float sign=i?1.f:-1.f;
        P at=attached?tasselAnchor[i]:P{sign*.591f,-.759f,.267f};
        knot(at,4,.598f,{trim,floss});
        lionCord(at,{.027f*sign,-.158f,.055f},.013f,{trim,floss},.092f);
        P top=cloth->points[offset-1].p;
        egg(top,{.057f,.061f,.057f},gilt);
        collar(top+P{0,-.025f,0},{.057f,0,.057f},.009f,gilt);
        unsigned base=offset;
        P drop={sign*.061f,-.269f,.042f};
        panel(0,14,[&](float,float t){
            P p=top+P{0,-.037f,.022f}+drop*t;
            if(attached)guardHem(p,.169f+.055f*t);
            return p;
        },1.06f,.223f,false);
        auto* nodes=cloth->points.data()+base;
        if(steps){
            // Fit an inextensible arc through the simulated upper and lower
            // spans. The moving cap must not leave a stretched or folded root.
            P upper=unit(nodes[7].p-nodes[0].p+drop*.19f);
            P lower=unit(nodes[14].p-nodes[7].p+drop*.16f);
            P mid=unit(upper+lower+drop*.63f);
            float step=len(drop)/14;
            for(int k=1;k<=14;k++){
                auto& node=nodes[k];
                P prev=node.p;
                P direction=unit(mix(upper,lower,(k-.5f)/14)+mid*.38f);
                node.p=nodes[k-1].p+direction*step;
                if(attached)guardHem(node.p,.169f+.055f*k/14);
                node.previous=node.previous+(node.p-prev);
            }
        }
        // Transport the cross-section along the moving spine. A world-aligned
        // disk would collapse into a line as the tassel swings sideways.
        P across[15],depth[15],normal={0,0,1};
        for(int j=0;j<=14;j++){
            int lo=std::max(0,j-3),hi=std::min(14,j+3);
            P tangent=unit((nodes[hi].p-nodes[lo].p)*.62f+
                (nodes[14].p-nodes[0].p)*(.38f*(hi-lo)/14));
            across[j]=unit(cross(normal,tangent));
            depth[j]=normal=unit(cross(tangent,across[j]));
        }
        for(int k=0;k<132;k++){
            bool inner=k>=88;
            float phase=tau*k/(inner?44:88),flutter=sinf(24.13f*k);
            float length=1-.021f*(1+cosf(39.93f*k))-.032f*cosf(phase*2);
            pipe(14,[&](float t){
                float a=phase+.135f*t+.029f*t*sinf(phase*7+2.8f*t);
                float r=(.039f+.065f*t)*(.954f+.049f*cosf(a*6)+.025f*flutter)*(inner?.624f:1.f);
                float h=14*t*std::min(length+.017f*flutter,1.f);
                int j=std::min(13,int(h));
                P p=mix(nodes[j].p,nodes[j+1].p,h-j);
                return p+mix(across[j],across[j+1],h-j)*(r*cosf(a))
                        +mix(depth[j],depth[j+1],h-j)*(r*sinf(a));
            },inner?.0056f:.0046f,{trim,floss});
        }
    }
}

void Mesh::headphones(){
    constexpr unsigned navy=0x242D40,alloy=0xB5C1D7;
    // The padded bridge stays forward of the ear roots. Its section follows the
    // tangent, keeping both welts parallel even on the folded-ear preset.
    float reach=.335f+.16f*clamp(-data[138])+(data[133]==2?.178f:0);
    auto arch=[&](float t){
        float a=t*pi,up=sinf(a),x=cosf(a);
        float z=.05f+reach*up*(1.69f-.69f*up);
        float fit=sqrtf(1-z*z*.92f);
        return P{1.095f*fit*x,.925f*fit*up,z};
    };
    auto bridge=[&](float t,float depth,float width){
        P along=unit(arch(t+.0001f)-arch(t-.0001f));
        P out=unit(cross(along,{0,0,1}));
        return arch(t)+out*depth+cross(out,along)*width;
    };
    auto band=[&](float begin,float end,float depth,float thick,float wide,Fabric fabric,int count){
        grid(24,count,fabric,[&](float u,float v){
            float a=tau*u,c=cosf(a),b=sinf(a);
            return bridge(begin+(end-begin)*v,depth+thick*c*(1+.39f*b*b),wide*b*(1+.33f*c*c));
        },.38f,3.06f*fabsf(end-begin));
    };
    band(.152f,.848f,-.042f,.036f,.077f,{navy,hide},106);
    band(.15f,.85f,.001f,.035f,.086f,{hatColor,pearl},106);
    for(float edge:{-1.f,1.f}){
        pipe(112,[&](float v){return bridge(.15f+.7f*v,-.014f,.083f*edge);},.0043f,{alloy,metal});
        pipe(112,[&](float v){return bridge(.15f+.7f*v,-.042f,.076f*edge);},.0036f,{0x697997,hide});
    }
    for(float s:{-1.f,1.f}){
        P center={s*1.032f,.004f,.051f};
        P out={s*.96f,0,.28f},side={-s*.28f,0,.96f};
        auto local=[&](float x,float y,float d){return center+side*x+P{0,y,0}+out*d;};
        auto oval=[&](float u,float scale,float d){
            float a=tau*u,x=sinf(a),y=cosf(a);
            return local(.26f*x*(1+.117f*y*y)*scale,.32f*y*(1+.088f*x*x)*scale,d);
        };
        auto edge=[&](float scale,float d,float r,Fabric mat){
            pipe(100,[&](float u){return oval(u,scale,d);},r,mat,true,10);
        };
        // Soft leather roll with compression folds and a welt at its outer seam.
        grid(156,26,{navy,hide},[&](float u,float v){
            float a=tau*u,b=tau*v,press=.5f+.5f*cosf(b);
            float wrinkle=.006f*(cosf(49*a+1.3f*sinf(7*a)+b)+.5f*sinf(32*a-b))*press;
            return oval(u,.835f+.168f*cosf(b)+wrinkle,-.069f+.084f*sinf(b));
        },1.84f,.43f);
        edge(.996f,-.041f,.0051f,{0x4D5D74,hide});
        edge(.943f,.003f,.017f,{0x192337,hide});
        // Continuous rounded housing ends at the bezel. The inset face has no
        // overlapping solid under it and reads the same way from either side.
        grid(108,28,{hatColor,earCup},[&](float u,float v){
            float a=-.39f+v*1.957f;
            return oval(u,.781f+.196f*cosf(a),.047f+.121f*sinf(a));
        },1.8f,.198f);
        edge(.97f,.027f,.0075f,{alloy,metal});
        edge(.827f,.165f,.009f,{silver,metal});
        edge(.785f,.168f,.015f,{0x243251,metal});
        edge(.79f,.178f,.0092f,{0x58DFFF,led});
        edge(.746f,.178f,.0058f,{0xEEF7FF,metal});
        size_t first=vertices.size();
        grid(108,18,{0xBBC9DF,earPlate},[&](float u,float v){
            return oval(u,.75f*v,.191f-.014f*v*v);
        },1,1);
        for(size_t i=first;i<vertices.size();i++){
            auto& vertex=vertices[i];
            P diff=vertex.p-center;
            vertex.u=-s*dot(diff,side);
            vertex.v=diff.y;
            vertex.n=unit(out+side*(vertex.u*(-s*.725f))+P{0,.485f*vertex.v,0});
        }
        // Sliding twin pins, steel sleeve, rotating axle and the short cup yoke.
        auto station=[&](float t){return s>0?t:1-t;};
        band(station(.147f),station(.187f),-.012f,.059f,.091f,{alloy,metal},9);
        band(station(.176f),station(.181f),-.012f,.06f,.093f,{0x30405A,hide},3);
        band(station(.146f),station(.152f),-.012f,.06f,.093f,{0x7484A7,metal},3);
        P hinge=local(.058f,.352f,.051f);
        for(float sign:{-1.f,1.f}){
            P upper=bridge(station(.159f),-.01f,.046f*sign);
            P lower=hinge+side*(.043f*sign);
            seam(upper,mix(upper,lower,.52f)+P{.021f*s,.021f,0},lower,.017f,{silver,metal});
        }
        auto axle=[&](float t){return hinge+side*(t-.5f)*.167f;};
        pipe(4,axle,.046f,{0x8394B2,metal},false,24);
        for(float end:{0.f,1.f}){
            P pin=axle(end);
            egg(pin,{.045f,.046f,.016f},{silver,metal});
            egg(pin+side*((end-.5f)*.031f),{.022f,.022f,.007f},{navy,metal});
        }
        for(float sign:{-1.f,1.f})
            seam(hinge,hinge+side*(sign*.104f)+out*.016f,local(sign*.133f,.25f,.08f),.024f,{alloy,metal});
        // A knurled dial with the same accent as the zip pull.
        if(s>0){
            P seat=oval(.877f,.977f,.08f);
            P up=unit(seat-center-out*.08f),radial=cross(up,out);
            grid(80,8,{trim,metal},[&](float u,float v){
                float a=tau*u,r=.039f+.0017f*cosf(32*a);
                return seat+up*(.025f*v)+(out*cosf(a)+radial*sinf(a))*r;
            },.24f,.025f);
            grid(64,5,{trim,enamel},[&](float u,float v){
                float a=tau*u;
                return seat+up*(.032f-.007f*v*v)+(out*cosf(a)+radial*sinf(a))*(.04f*v);
            },.24f,.04f);
        }
    }
}

void Mesh::hatMesh(){
    part=9;
    if(hat==1){
        P c={.137f,.806f,.177f};
        auto crown=[&](float u,float v){
            float a=u*tau,b=(v-.5f)*3.1405f;
            float channel=.007f*cosf(34*a+.49f*sinf(9*b))+.005f*sinf(8*a);
            return c+tilt({(.46f+channel)*sinf(a)*cosf(b),.192f*sinf(b),
                (.362f+channel)*cosf(a)*cosf(b)},-.241f);
        };
        grid(180,36,{hatColor,knit},crown,2.57f,.625f);
        for(int j=0;j<8;j++)pipe(28,[&](float v){
            return crown(j/8.f,.364f+.585f*v);
        },.0045f,{hatColor,rib});
        collar(c+P{0,-.069f,0},{.407f,-.009f,.313f},.048f,{hatColor,rib},-.241f);
        for(float edge:{-.102f,-.044f})
            collar(c+P{0,edge,0},{.446f,-.009f,.352f},.009f,{hatColor,knit},-.241f);
        egg(c+P{.032f,.178f,0},{.065f,.066f,.067f},{hatColor,knit});
        P flower=c+P{.176f,-.016f,.332f};
        for(int i=0;i<8;i++){
            float a=tau*i/8;
            egg(flower+tilt({0,.069f,0},a),{.03f,.052f,.028f},{ivory,satin},a);
        }
        egg(flower+P{0,0,.022f},{.039f,.039f,.035f},{gold,jewel});
        for(int i=0;i<7;i++)egg(flower+tilt({0,.023f,.05f},tau*i/7),{.009f,.009f,.009f},{gold,metal});
    }
    if(hat==2){
        egg({0,.792f,.167f},{.313f,.124f,.209f},{hatColor,velvet});
        collar({0,.752f,.167f},{.298f,-.003f,.201f},.012f,{gold,satin});
        badge({0,.844f,.383f},.094f,gold,2);
    }
    if(hat==3)headphones();
    if(hat==4){
        P c={.497f,.565f,.565f};
        bow(c,.488f,hatColor,-.341f);
        badge(c+P{0,0,.157f},.121f,trim,4);
        cord([&](float v){return c+P{-.019f*v,-.221f*v,.161f+.119f*v};},.007f,{gold,metal},.51f);
        P charm=cloth->points[offset-1].p;
        egg(charm,{.086f,.086f,.022f},{gold,metal});
        egg(charm+P{0,0,.012f},{.077f,.077f,.018f},{0xFFE2DF,enamel});
        badge(charm+P{0,0,.032f},.053f,0xF74782,6);
        pipe(24,[&](float u){return charm+P{.018f*cosf(tau*u),.086f+.021f*sinf(tau*u),.012f};},
            .0048f,{gold,metal},true);
    }
    if(hat==5){
        pipe(36,[](float t){float x=t-.5f;return P{x,.768f-.34f*x*x,.33f-.204f*x*x};},.021f,{silver,metal});
        for(int i=-1;i<=1;i++){
            P c={i*.23f,.893f-.066f*abs(i),.341f};
            float a=-.376f*i;
            pipe(25,[&](float t){
                float q=t*tau;return c+tilt({.104f*sinf(q)*(1-.34f*cosf(q)),.149f*cosf(q),0},a);
            },.015f,{silver,metal},true);
            grid(11,5,{hatColor,crystalCut},[&](float u,float v){
                float r=1-.79f*v,b=u*tau+((int(v*5)&1)?.26f:0);
                return c+tilt({.089f*r*sinf(b)*(1-.34f*cosf(b)),.136f*r*cosf(b),.079f*sinf(v*1.71f)},a);
            },.42f,.16f);
            egg(c+P{0,0,.049f},{.039f,.061f,.028f},{hatColor,jewel},a);
            egg(c+tilt({0,.158f,0},a),{.027f,.027f,.027f},{silver,metal});
        }
        for(float side:{-1.f,1.f}){
            pipe(46,[&](float t){
                float a=t*2.65f*pi,r=.057f-.046f*t;
                return P{side*(.38f+r*cosf(a)),.754f+r*sinf(a),.343f};
            },.007f,{silver,metal});
            for(int j=0;j<5;j++)egg({side*(.321f+.039f*j),.723f-.01f*j,.359f},
                {.012f,.012f,.012f},{silver,metal});
        }
        bow({.703f,.47f,.384f},.229f,hatColor,-.397f);
    }
    if(hat==6){
        P c={.342f,.723f,.152f};
        float angle=-.335f;
        egg(c,{.398f,.057f,.324f},{hatColor,velvet},angle);
        grid(42,7,{hatColor,velvet},[&](float u,float v){
            float r=.236f+.039f*v;
            return c+tilt({r*sinf(tau*u),.291f*v,.88f*r*cosf(tau*u)},angle);
        },1.53f,.291f);
        egg(c+tilt({0,.283f,0},angle),{.272f,.041f,.247f},{hatColor,velvet},angle);
        auto grosgrain=[&](float u,float v){
            float z=.063f+.088f*v,r=.249f+.012f*v+.005f*sinf(pi*v);
            return c+tilt({r*sinf(u*tau),z,.88f*r*cosf(u*tau)},angle);
        };
        grid(76,9,{trim,satin},grosgrain,1.49f,.088f);
        for(float edge:{0.f,1.f}){
            pipe(76,[&](float t){return grosgrain(t,edge);},.0045f,{trim,satin},true);
            for(int i=0;i<56;i++)pipe(3,[&](float v){
                float t=(i+.66f*v)/56;
                return grosgrain(t,.109f+.782f*edge)+tilt({.003f*sinf(t*tau),0,.003f*cosf(t*tau)},angle);
            },.0018f,{trim,canvas});
        }
        collar(c,{.396f,0,.322f},.009f,{hatColor,satin},angle);
        collar(c+tilt({0,.286f,0},angle),{.272f,0,.242f},.008f,{hatColor,satin},angle);
        badge(c+tilt({.038f,.111f,.258f},angle),.082f,silver,5);
    }
    if(hat==7){
        egg({0,.643f,-.029f},{.793f,.31f,.649f},{hatColor,canvas});
        auto brim=[&](float u,float v){
            float a=tau*u,x=sinf(a),side=x*x;
            float r=.702f+(.233f+.226f*side)*v;
            float dip=v*(.126f+.616f*side);
            return P{r*x,.688f-dip+.009f*sinf(4*a)*v,(.592f+.273f*v+.132f*side*v)*cosf(a)};
        };
        grid(176,22,{hatColor,canvas},brim,5.4f,.551f);
        pipe(176,[&](float u){return brim(u,1);},.023f,{hatColor,canvas},true,12);
        for(float v:{.59f,.796f})pipe(124,[&](float u){return brim(u,v);},.004f,{0xB17A44,canvas},true);
        for(int i=0;i<112;i++)pipe(3,[&](float t){
            return brim((i+.73f*t)/112,.864f)+P{0,.003f,0};
        },.003f,{ivory,canvas});
        // A front goggle strap with riveted ends leaves the reinforced ear ports clear.
        auto belt=[](float t){
            float a=(t-.5f)*1.98f,d=sinf(a);
            return P{.768f*d,.714f-.047f*d*d,.626f*cosf(a)};
        };
        pipe(84,belt,.049f,{0xA76E3C,hide},false,12);
        for(int j=0;j<34;j++)pipe(3,[&](float t){
            float u=(j+.66f*t)/34,a=(u-.5f)*1.98f;
            return belt(u)+P{.045f*sinf(a),-.02f,.045f*cosf(a)};
        },.0025f,{0xEDC895,canvas});
        for(float end:{0.f,1.f}){
            float sign=end?1.f:-1.f;
            P p=belt(end);
            egg(p,{.057f,.061f,.053f},{0x784428,hide});
            egg(p+P{sign*.031f,.008f,.034f},{.024f,.024f,.022f},{gold,metal});
        }
        P buckle=belt(.14f)+P{-.031f,0,.031f};
        pipe(56,[&](float t){
            float x=clamp(1.26f*cosf(tau*t),-1,1),y=clamp(1.26f*sinf(tau*t),-1,1);
            return buckle+P{.06f*x,.066f*y+.021f*x,.047f*x+.015f};
        },.011f,{gold,metal},true,8);
        for(float s:{-1.f,1.f}){
            P c={s*.265f,.828f,.474f};
            egg(c,{.197f,.139f,.128f},{0x523D37,hide});
            egg(c+P{0,.024f,.091f},{.173f,.123f,.086f},{0x43648D,metal});
            pipe(36,[&](float t){return c+P{.178f*cosf(t*tau),.027f+.124f*sinf(t*tau),.104f-.051f*sinf(t*tau)};},.021f,{gold,metal},true);
        }
        seam({-.1f,.833f,.512f},{0,.868f,.55f},{.1f,.833f,.512f},.032f,{0x6D442E,hide});
        // The scout badge, thread and sprig share the brim's curved coordinates.
        auto badgePoint=[&](float x,float y,float raise){
            float u=.131f+.021f*x,v=.418f-.153f*y-.042f*x;
            P n=unit(cross(brim(u,v+.01f)-brim(u,v-.01f),brim(u+.002f,v)-brim(u-.002f,v)));
            return brim(u,v)+n*raise;
        };
        auto label=[&](float u,float v){
            return badgePoint(clamp(1.21f*cosf(tau*u),-1,1)*v,clamp(1.21f*sinf(tau*u),-1,1)*v,.011f);
        };
        grid(60,10,{ivory,canvas},label,.699f,.12f);
        pipe(64,[&](float t){return label(t,1);},.008f,{0xB88455,canvas},true);
        for(int j=0;j<36;j++)pipe(3,[&](float t){
            return label((j+.69f*t)/36,.873f)+P{.002f,.002f,.002f};
        },.0027f,{0xAF7848,canvas});
        for(float a:{-1.12f,.05f,1.15f})grid(26,10,{leaf,satin},[&](float u,float v){
            P leafUV=tilt({.175f*cosf(tau*u)*sinf(pi*v),.583f*v,0},a);
            return badgePoint(leafUV.x,leafUV.y-.107f,.018f+.012f*sinf(pi*v)*sinf(tau*u));
        },.063f,.056f);
        pipe(16,[&](float t){return badgePoint(-.28f*(1-t)*(1-t),-.622f+.76f*t,.021f);},.004f,{0x46663C,canvas});
    }
}
void Mesh::pendant(){
    part=10;
    if(neck==8)bellScarf();
    if(neck==9)lionKnots();
    if(neck==1||neck==7){
        bool wool=neck==1;
        Fabric clothType={trim,wool?knit:canvas};
        collar({0,-.754f,0},{.593f,-.027f,.505f},wool?.105f:.071f,clothType);
        if(wool){
            collar({0,-.667f,0},{.566f,-.022f,.539f},.067f,clothType);
            collar({0,-.834f,0},{.52f,-.018f,.417f},.067f,clothType);
            // Soft ropes cross twice per stitch, with the back strand tucked below.
            for(int row=-1;row<3;row++)for(int side=0;side<2;side++){
                pipe(240,[&](float t){
                    float a=t*tau,phase=24*a+side*pi+row*.52f;
                    float r=.695f-.014f*row*row+.012f*cosf(phase);
                    return P{r*sinf(a),-.735f-.026f*cosf(a)-.046f*row+.012f*sinf(phase),(r-.073f)*cosf(a)};
                },.016f,{trim,knit},true,8);
            }
        }else{
            auto kerchief=[&](float u,float v){
                float x=u*2-1;
                P p={x*(.353f-.351f*v),-.746f-.263f*v+.012f*cosf(3*pi*v)*x*x,
                     .593f+.026f*v-.135f*x*x*(1-v)+.012f*sinf(4*pi*v+x*x)};
                drape(p,.044f);
                return p;
            };
            unsigned base=offset;
            panel(12,14,kerchief,.52f,.074f,false);
            auto fabric=[&](float u,float v){return surface(base,12,14,u,v);};
            grid(34,28,clothType,fabric,.71f,.263f,false);
            for(float edge:{0.f,1.f}){
                pipe(28,[&](float t){return fabric(edge,t);},.007f,{trim,satin});
                for(int j=0;j<11;j++)pipe(3,[&](float t){
                    return fabric(.041f+.918f*edge,.87f*(j+.7f*t)/11)+P{0,0,.005f};
                },.0026f,{ivory,canvas});
            }
            egg({.516f,-.772f,.312f},{.072f,.063f,.081f},{trim,rib},.43f);
        }
        const unsigned backing=offset;
        for(int end=1;end>=0;--end){
            float length=wool?(end?.393f:.487f):(end?.183f:.324f);
            auto scarf=[&](float u,float v){
                float w=u-.5f;
                if(!wool){
                    float width=.065f*(1-v)+.09f*sinf(pi*v);
                    return P{.528f+length*v+width*w*.41f,
                        -.763f-(end?.208f:.055f)*v+.024f*sinf(tau*v)+width*w,
                        .315f+.065f*sinf(pi*v)+.096f*end-.038f*w*w};
                }
                float fold=tau*v+.41f*end;
                float twist=sinf(fold-.45f)*.61f;
                float height=(wool?.224f:.129f)*(.735f+.265f*v);
                float ripple=.012f*sinf(2*tau*u+fold);
                float drop=wool?(end?.19f:.096f):.101f;
                return P{-.51f-length*v-w*(.019f+.077f*v),
                    -.761f-drop*v+.052f*sinf(.77f*fold-1.14f)+height*w*cosf(twist),
                    (end?.194f:.354f)+.119f*sinf(v*pi)+ripple+height*w*sinf(twist)};
            };
            const unsigned base=offset;
            panel(12,20,scarf,wool?(end?.73f:.88f):.79f,wool?.204f:.158f,false,Edge::streamer);
            if(!end)separate(12,20,backing);
            auto fold=[&](float u,float v){return surface(base,12,20,u,v);};
            grid(24,40,clothType,fold,wool?.213f:.149f,length,false);
            for(float edge:{0.f,1.f})pipe(40,[&](float v){return fold(edge,v);},wool?.014f:.005f,clothType);
            if(wool){
                for(float row:{.2f,.52f,.81f})for(int h=0;h<2;h++)pipe(72,[&](float t){
                    float phase=7*t*tau+pi*h;
                    return fold(row+.058f*sinf(phase),t)+P{0,0,.011f+.005f*cosf(phase)};
                },.0073f,clothType);
                pipe(24,[&](float u){return fold(u,1);},.012f,clothType);
            }else{
                // A folded cotton kerchief has a narrow stitched hem, without wool fringe.
                pipe(24,[&](float u){return fold(u,1);},.006f,clothType);
                for(int j=0;j<8;j++)pipe(3,[&](float t){
                    return fold((j+.66f*t)/8,.955f)+P{0,0,.004f};
                },.0026f,{ivory,canvas});
                continue;
            }
            for(int j=0;j<8;j++){
                float u=(j+.5f)/8;
                P c=fold(u,1),d=unit(c-fold(u,.89f));
                egg(c,{.014f,.014f,.014f},{trim,rib});
                // Each fringe has its own free tip and follows the moving scarf edge.
                const unsigned strand=offset;
                panel(0,6,[&](float,float t){
                    return c+d*(t*(.029f+.009f*sinf(17*u)))+
                        P{-(.067f+.023f*u)*t,-.054f*t*t+.04f*t*(u-.5f),.012f*t};
                },.94f,.062f,false);
                for(int h=0;h<2;h++)pipe(14,[&](float t){
                    float a=t*3.15f*pi+h*pi;
                    int k=std::min(5,int(6*t));
                    auto* p=cloth->points.data()+strand+k;
                    return mix(p->p,p[1].p,t*6-k)+P{.003f*sinf(a),.005f*cosf(a),.005f*sinf(a)};
                },.0068f,clothType);
            }
        }
    }
    if(neck==2){
        P c={0,-.803f,.633f};
        badge(c,.111f,trim,2);
    }
    if(neck==3){
        P c=shirt&&shirtstyle==3?patch:P{.235f,-.974f,.565f};
        drape(c,.067f);
        grid(44,9,{clothColor,canvas},[&](float u,float v){
            float x=cosf(tau*u),y=sinf(tau*u);
            return c+P{.115f*copysignf(powf(fabsf(x),.365f),x)*v,
                .088f*copysignf(powf(fabsf(y),.365f),y)*v,.034f-.061f*powf(v,8)};
        },.62f,.126f);
        pipe(56,[&](float t){
            float x=clamp(1.24f*cosf(t*tau),-1,1),y=clamp(1.24f*sinf(t*tau),-1,1);
            return c+P{.111f*x,.082f*y,.014f};
        },.005f,{ivory,satin},true);
        seam(c+P{-.081f,.038f,.029f},c+P{0,.049f,.046f},c+P{.081f,.038f,.029f},.018f,{0x192D58,canvas});
        for(int j=0;j<15;j++)egg(c+P{(j-7)*.01f,.039f,.054f},{.003f,.007f,.004f},{silver,metal});
        egg(c+P{-.052f,.039f,.058f},{.012f,.01f,.014f},{silver,metal});
        pipe(20,[&](float t){return c+P{-.05f+.014f*cosf(t*tau),.005f+.033f*sinf(t*tau),.066f};},
            .0052f,{trim,hide},true);
    }
    if(neck==4){
        for(float s:{-1.f,1.f}){
            // Scalloped cotton over a satin lining keeps the openwork legible at grazing angles.
            auto bib=[&](float u,float v){
                float a=pi*u,edge=cosf(18*a);
                float width=.273f+.007f*edge;
                P p=tilt({s*width*cosf(a)*v,-(.158f+.011f*edge)*sinf(a)*v,.053f*(1-v*v)},s*.157f);
                p=p+P{s*.246f,-.738f,.579f-.18f*p.x*p.x};
                p.z-=.21f*p.x*p.x;
                return p;
            };
            grid(108,16,{ivory,lace},bib,.697f,.16f,false);
            pipe(128,[&](float u){return bib(u,1);},.006f,{ivory,satin});
            for(int j=0;j<45;j++)pipe(4,[&](float t){
                return bib((j+.68f*t)/45.f,.92f)+P{0,0,.003f};
            },.0025f,{0xF5D3C5,canvas});
        }
        bow({0,-.856f,.636f},.184f,trim);
    }
    if(neck==5){
        P center={0,-.843f,.573f};
        auto star=[&](int j){
            float a=j*pi/8,r=j%2?.054f:j%4?.096f:.133f;
            return center+tilt({0,r,.019f},a);
        };
        pipe(64,[&](float t){
            int j=std::min(15,int(t*16));
            return mix(star(j),star(j+1),16*t-j);
        },.009f,{silver,metal},true,8);
        badge(center,.093f,hatColor,5);
        egg(center+P{0,.002f,.043f},{.044f,.044f,.027f},{hatColor,jewel});
        cord([&](float t){return center+P{0,-.164f*t,.025f+.118f*t};},.0044f,{silver,metal},.48f);
        P charm=cloth->points[offset-1].p;
        egg(charm,{.036f,.057f,.031f},{hatColor,jewel});
        unsigned lining=offset;
        for(int tailIndex=0;tailIndex<2;tailIndex++){
            const unsigned base=offset;
            panel(7,23,[&](float u,float v){
                float w=u-.5f;
                float x=tailIndex?-.42f-.706f*sinf(2.15f*v):-.41f-.708f*v;
                float y=tailIndex?-.835f-.444f*v+.093f*sinf(1.56f*pi*v):-.826f+.239f*sinf(2.49f*v)+.033f*sinf(6.28f*v);
                float edge=tailIndex?-.081f+.194f*v:-.068f*v;
                return P{x+edge*w,y-.162f*w*(1-.53f*v*v),.181f+.079f*sinf(pi*v)+.151f*tailIndex+.034f*w*sinf(tau*v)};
            },.93f+.107f*tailIndex,tailIndex?.177f:.219f,false,Edge::streamer);
            if(tailIndex)separate(7,23,lining);
            auto ribbon=[&](float u,float v){return surface(base,7,23,u,v);};
            grid(14,46,{hatColor,gauze,151},ribbon,.118f,.89f,false);
            for(float edge:{0.f,1.f})pipe(46,[&](float v){return ribbon(edge,v);},.004f,{ivory,satin});
        }
    }
    if(neck==6){
        cord([](float v){return P{0,-.744f-.136f*v,.616f+.057f*v};},.005f,{silver,metal},.59f);
        badge(cloth->points[offset-1].p,.084f,trim,6);
        P pin=cape&&capestyle==6?tab:P{.317f,-.986f,.583f};
        drape(pin,.076f);
        bow(pin,.164f,trim,-.34f);
        P left={-.315f,-.864f,.551f};
        drape(left,.043f);
        egg(left,{.021f,.021f,.019f},{silver,metal});
        cord([&](float t){return mix(left,pin,t)+P{0,-.127f*sinf(t*pi),.148f*sinf(t*pi)};},.003f,{silver,metal},.34f,true);
        chain(23,silver,.013f);
    }
}


}
}
