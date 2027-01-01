// First Light: a pearl studio, extruded wordmark and a meteor shower over the lake.
#define MIU_FILM 1
#include "Pet.hlsl"

float sampleHash(float2 uv){
    float3 p=frac(uv.xyx*float3(.1031,.103,.0973));
    p+=dot(p,p.yzx+33.33);
    return frac((p.x+p.y)*p.z);
}
float noise2(float2 p){
    float2 i=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(sampleHash(i),sampleHash(i+float2(1,0)),f.x),
                lerp(sampleHash(i+float2(0,1)),sampleHash(i+1),f.x),f.y);
}
float fbm(float2 p){
    float s=0,amp=.517;
    [loop]for(int i=0;i<5;i++){
        s+=amp*noise2(p);
        p=mul(float2x2(1.56,1.34,-1.34,1.56),p)+5.36;amp*=.49;
    }
    return s;
}
float capsule(float2 p,float2 a,float2 b){
    float2 d=b-a;
    return length((p-a)-d*saturate(dot(p-a,d)/dot(d,d)));
}
// The floating character is the dot of the i.
float monogram(float2 p){
    float3 drop=1-smoothstep(float3(3.02,3.14,3.26),float3(3.712,3.832,3.952),seconds);
    float3 up=smoothstep(float3(5.83,5.92,6.01),float3(6.48,6.57,6.66),seconds);
    float3 y=p.y+.56*drop-.52*up;
    float2 m=float2(abs(p.x+.682),y.x);
    float left=min(capsule(m,float2(.342,-.299),float2(.342,.291)),
        capsule(m,float2(.342,.291),float2(0,-.136)));
    float middle=length(float2(p.x,y.y-clamp(y.y,-.299,.019)));
    float2 u=float2(abs(p.x-.673),y.z);
    float right=u.y<-.009?abs(length(u-float2(0,-.009))-.307):length(float2(u.x-.307,max(0,u.y-.291)));
    return min(left,min(middle,right))-.057;
}
float3 letters(float2 p,float3 base,float px){
    // Project the rounded, transparent face and its rear surface separately.
    p.x-=.013;
    float d=monogram(p);
    float2 offset=float2(-.012+.013*sin(seconds*1.75),.024);
    float back=monogram(p+offset);
    if(min(back,d)>.21)return base;
    float side=1-smoothstep(-px,px,back);
    float face=1-smoothstep(-px,px,d);
    float edge=1-smoothstep(-.002,.019,-d);
    float2 v=float2(monogram(p+float2(.001,0)),monogram(p+float2(0,.001)))-d;
    float3 n=normalize(float3(normalize(v+.0000001)*edge,sqrt(saturate(1-edge*edge))+.01));
    float3 r=reflect(float3(0,0,-1),n);
    float cloud=smoothstep(-.5,.33,p.y+.38*sin(3.54*p.x+.86*p.y+seconds*.59));
    float3 ink=lerp(float3(.031,.066,.165),float3(.167,.265,.436),cloud);
    float3 iceBlue=float3(.437,.786,1);
    float stripe=dot(r,float3(-.42,.853,.29))+.123*p.x+.045*sin(seconds*2);
    float sun=pow(saturate(dot(r,normalize(float3(-.6,.8,.28)))),18);
    float glint=lineGlow(.62*p.x-.237*p.y+.16*r.x-1.33*(seconds-4.52),8.3);
    ink+=float3(.121,.173,.266)*smoothstep(.51,.7,stripe)+iceBlue*.203*lineGlow(stripe-.64,14);
    ink+=float3(.45,.32,.28)*pow(saturate(r.x),4)+float3(.541,.734,.912)*sun;
    ink+=glint*(.072+.641*edge)+float3(.07,.172,.222)*lineGlow(.5*p.x-.38*p.y+.23,13);
    ink+=.622*lineGlow(d+.001,231)+.271*iceBlue*lineGlow(d+.009,374);
    ink+=.151*iceBlue*lineGlow(back+.013,142);
    float3 flank=lerp(float3(.077,.112,.214),float3(.427,.538,.716),saturate(.725+5.8*back));
    flank+=iceBlue*.571*lineGlow(back,171);
    base*=1-.15*lineGlow(max(0,back),19);
    return lerp(lerp(base,flank,side),ink,face);
}
float3 studio(float2 p){
    float x=p.x,y=p.y;
    float2 drift=float2(.23*sin(.48*seconds),.14*cos(.36*seconds));
    float3 c=lerp(float3(.680,.789,.963),float3(.972,.982,1),smoothstep(.9,-.38,y));
    c+=float3(.243,.088,.027)*gaussian((p-drift-float2(-.69,.59))/float2(.81,.67));
    c+=float3(-.086,.111,.052)*gaussian((p+drift-float2(.847,.73))/float2(.77,.74));
    c+=float3(.037,-.04,-.038)*gaussian((p-float2(.66,-.23))/float2(.89,.61));
    float shift=smoothstep(6.12,8.17,seconds)-smoothstep(8.17,9.53,seconds);
    [unroll]for(int i=0;i<3;i++){
        float k=i*.5,side=(i==1)?-1:1;
        float2 center=float2(side*(1.67+.41*k+.22*sin(seconds*.57+i)-shift*1.01),1.14+.22*k);
        float2 q=rotate(p-center,side*(.26-.085*k+.122*cos(seconds*.45+i)));
        float z=length(q*float2(.874+.094*k,.744-.069*k))-1.037;
        float width=.035+.057*k;
        float arc=smoothstep(-width,width,z);
        float3 tint=lerp(float3(.412,.478,.932),float3(.468,.859,.995),.5+.5*sin(y*2.664+x*2.45+seconds*.56));
        c=lerp(c,tint,.219*(1-arc)*(.72+.5*k));
        c+=float3(.12,.109,.081)*lineGlow(z,13/(1+k));
        c+=float3(.018,.037,.095)*lineGlow(z+.043,9);
        c+=float3(.138,.061,.057)*lineGlow(z-.029,29)*smoothstep(-.23,.741,-side*x);
        c+=.208*lineGlow(z,68/(1+k*5))*smoothstep(.55,1.6,abs(x));
    }
    float horizon=-.405;
    float floor=smoothstep(.01,-.29,y-horizon);
    c=lerp(c,lerp(float3(.864,.905,.985),float3(.652,.768,.956),smoothstep(-.46,-1.12,y)),floor*.857);
    c+=.062*lineGlow(y-horizon+.052,7);
    c+=float3(.052,.038,.008)*gaussian((p+float2(.73,.84))/float2(.76,.55));
    return lerp(c,dot(c,float3(.202,.719,.079)).xxx,.236);
}
float3 lights(float2 p,float frequency,float size,float phase){
    p*=frequency;
    float2 id=floor(p);
    float seed=sampleHash(id+31*phase);
    float2 u=frac(p)-.16-.68*float2(sampleHash(id+2.56),sampleHash(id+44.7));
    float f=smoothstep(.651,1,seed);
    float a=dot(u,u)/(.0001+size*size*(1+.96*f));
    float hue=sampleHash(id+4);
    float glow=(exp2(-a)+.066*exp2(-a*.051))*f*(.74+.26*sin(6.281*seed*17+1.83*seconds));
    return lerp(float3(.414,.641,1),float3(1,.821,.706),hue)*glow;
}
float3 wishTrail(float2 uv){
    float3 star=fireball();
    if(star.z<=0)return 0;
    float2 v=uv-star.xy;
    float2 dir=normalize(float2(2.54,1.619));
    float along=dot(v,dir),across=dot(v,float2(dir.y,-dir.x));
    float r=length(v);
    float3 color=(.39*lineGlow(r,9)+.956*lineGlow(r,33))*ember;
    color+=float3(1,.83,.61)*(7*lineGlow(r,199)+.465*lineGlow(v.y,374)*lineGlow(v.x,13)
        +.36*lineGlow(v.x,493)*lineGlow(v.y,22));
    if(along>-.018&&along<1.73&&abs(across)<.212){
        float l=max(0,along);
        float plume=noise2(float2(along*17+seconds*2,across*162));
        float width=.003+.0036*exp2(-l*8)+.003*l;
        float a=across/width;
        float emission=exp2(-a*a)+.383*exp2(-a*a*.062)+.19*exp2(-a*a*.006)*plume;
        float3 trail=lerp(float3(1,.819,.616),float3(.557,.733,1),smoothstep(.31,1.34,l));
        color+=trail*1.672*emission*exp2(-l*2.6)*smoothstep(-.008,.018,along)*(1-smoothstep(1,1.727,l));
        [loop]for(int j=0;j<17;j++){
            float u=frac(.162*seconds+.618034*j);
            float2 spark=float2(.035+1.36*u,(.013+.149*u)*sin(j*17.456));
            float2 q=(float2(along,across)-spark)/float2(.034,.00164);
            color+=ember*(1.42*gaussian(q)+.231*gaussian(q*.271))*sin(u*3.14159)*(1-u);
        }
    }
    return color*star.z;
}
float3 fallingStars(float2 uv){
    float3 color=0;
    float cycle=(seconds-16.239)/.129;
    uint begin=(uint)max(0,floor(cycle)-11),end=(uint)clamp(cycle+2,0,43);
    [loop]for(uint i=begin;i<end;i++){
        float key=i*9.454;
        float rnd=frac(key*.71809);
        float dt=seconds-(16.239+i*.129+.047*sin(key*8));
        float life=.782+.516*rnd;
        if(dt<0||dt>life)continue;
        float u=dt/life;
        float2 dir=normalize(float2(-1,-.32-.426*frac(.74*key)));
        float2 start=float2(-.797+3.65*frac(.593*key+.34),.353+.96*frac(.755*key+.67));
        bool hero=i==2||i==15||i==29||i==38;
        if(hero)start=float2(1.394-.0216*i,1.053);
        float2 head=start+dir*(1.16+.92*rnd)*(u+.097*u*u);
        float2 v=uv-head;
        float dist=abs(v.x*dir.y-v.y*dir.x);
        float tail=-dot(v,dir);
        if(dist>.204||tail<-.26||tail>1.57)continue;
        float f=smoothstep(0,.12,u)*(1-smoothstep(.54,1,u));
        float energy=hero?1.281:.221+.462*rnd;
        float len=.56+.67*energy;
        float trail=exp2(-max(0,tail)*4.24/len)*smoothstep(-.002,.008,tail)*(1-smoothstep(.71,1.,tail/len));
        float px=1.4/screenH;
        float d=dist/max(px,.0016*energy+.0013*tail);
        float stroke=exp2(-d*d)+.184*exp2(-d*d*.054)+.074*exp2(-d*d*.007);
        float r=length(v);
        float core=2.13*lineGlow(r,226)+.516*lineGlow(r,43)+.154*lineGlow(r,15);
        core+=.17*lineGlow(v.x,310)*lineGlow(v.y,28)+.214*lineGlow(v.y,412)*lineGlow(v.x,16);
        float3 tint=lerp(float3(.412,.713,1),float3(1,.631,.419),step(.613,rnd));
        color+=(core*lerp(tint,1,.73)+lerp(tint,white,.42)*trail*stroke)*energy*f;
    }
    return color;
}
Texture2D<float4> relief:register(t1);
SamplerState lakeFilter:register(s0);
// A ridged height field with three ranges, sampled in horizontal bearing and depth.
float4 topography(float4 pos:SV_Position):SV_Target{
    float x=(pos.x-3072)/1024,z=pos.y/384;
    float2 p=float2(x,z*1.42);
    float2 u=p*float2(3.52,4.62);
    float ridges=0,weight=.55,rock=0;
    [loop]for(int i=0;i<7;i++){
        float n=noise2(u+15.65);
        float ridge=1-abs(2*n-1);
        ridges+=weight*ridge*ridge;
        if(i<3)rock+=weight*ridge;
        weight*=.51;
        u=mul(float2x2(1.651,1.249,-1.249,1.651),u)+float2(2.18,5.83);
    }
    float basin=smoothstep(.04,1.15,abs(x+.57));
    float front=.123*lineGlow(z-.115-.033*sin(x*5.65),15);
    float hill=.181*exp2(-pow(abs(z-.371+.063*sin(x*4.3))*8.6,2));
    float back=.257*exp2(-pow(abs(z-.764+.093*sin(x*1.432))*5.3,2));
    back+=.204*gaussian((p-float2(1.16,1.013))/float2(.291,.268));
    back+=.153*gaussian((p-float2(-1.352,1.14))/float2(.26,.218));
    float mass=(front+hill+back)*(.178+.768*basin+.19*noise2(p*float2(5,4)));
    float h=smoothstep(-.02,.112,z)*(.009+.776*mass*(.451+.298*rock+.544*ridges));
    float2 slope=float2(ddx_fine(h)*553,ddy_fine(h)*154);
    return float4(h,slope,ridges);
}
float3 peaks(float x,float h,float3 c){
    if(h>.537)return c;
    float2 uv=float2(.5+x/6,0);
    float3 result=c;
    float4 prev=0;
    float stepZ=1./295;
    float pixel=2/screenH;
    [loop]for(int j=0;j<295;j++){
        float z=(j+.5)*stepZ;
        uv.y=z;
        uv.x=.5+(x+azimuth*.19*(1-z))/6;
        float4 terrain=relief.SampleLevel(lakeFilter,uv,0);
        if(h>terrain.x+pixel){prev=terrain;continue;}
        float blend=saturate((h-prev.x)/max(.0001,terrain.x-prev.x));
        float3 face=lerp(prev.yzw,terrain.yzw,blend);
        float3 normal=normalize(float3(-face.x,1,-abs(face.y)));
        float2 rockUV=float2(x+.19*h+.067*sin(8*x+8*h),h);
        float granite=fbm(rockUV*float2(81,51));
        float snow=smoothstep(.146,.271,h+.152*(normal.y-.67)+.077*(granite-.49))*smoothstep(.3,.759,normal.y);
        float3 lunar=normalize(float3(-.989,.394,-.071));
        float key=pow(saturate(dot(normal,lunar)),1.65);
        float light=exp2(-abs(x+.57)*1.84);
        float3 rock=float3(.022,.048,.125)+float3(.066,.097,.242)*z;
        rock+=float3(.079,.166,.213)*key*(.48+granite);
        float3 snowpack=float3(.219,.286,.491)+float3(.417,.427,.422)*key;
        snowpack+=float3(.29,.144,.104)*light*saturate(normal.y-.29);
        rock=lerp(rock,snowpack,snow)*(.845+.279*granite);
        float vapor=fbm(float2(x*5.8+seconds*.021,26*h+z*1.749));
        float mist=exp2(-abs(h-.055-.042*z+.104*(vapor-.491))*20);
        float3 fog=lerp(float3(.394,.435,.791),float3(.989,.677,.691),light);
        float haze=.236*z*z+(.149+.516*z)*mist*(.239+vapor);
        rock=lerp(rock,fog,haze);
        float3 star=fireball();
        float3 lamp=normalize(float3(star.x-x,star.y-h+.33,-.22));
        float bias=exp2(-1.62*abs(star.x-x));
        rock+=ember*star.z*(.135+.397*saturate(dot(normal,lamp)))*bias*(.12+.67*z+.328*snow);
        rock+=float3(.697,.321,.296)*light*exp2(-h*7.92)*(.21+.769*z);
        result=lerp(result,rock,smoothstep(-pixel,pixel,terrain.x-h));
        if(terrain.x-h>pixel)break;
        prev=terrain;
    }
    return result;
}
float shoreline(){return -.353+.029*sin(seconds*.879);}
float3 landscape(float2 q){
    float horizon=shoreline();
    float2 sky=q+float2(.118*azimuth-.064*(seconds-18),0);
    float h=sky.y-horizon;
    float3 c=lerp(float3(.237,.257,.522),float3(.011,.022,.106),smoothstep(-.022,1.28,h));
    c+=float3(.476,.227,.142)*gaussian((sky-float2(-.83,horizon))/float2(.738,.3));
    c+=float3(.325,.138,.207)*lineGlow(h,6.)+float3(.254,.152,.065)*gaussian(float2((sky.x+.59)*3.61,h*6.8));
    float2 belt=rotate(sky+float2(.344,-.321),-.445);
    float m=fbm(belt*float2(1.313,4.076)+12.2);
    float v=belt.y+.539*(m-.502);
    float mist=exp2(-abs(v)*3.91);
    float clouds=fbm(belt*float2(5.3,11.364)+m*3);
    float dust=saturate(m+.717*clouds-.344);
    c+=float3(.286,.223,.414)*mist*dust+float3(.082,.071,.217)*dust;
    c+=float3(.421,.527,.64)*exp2(-abs(v)*8.34)*smoothstep(.40,.96,clouds);
    c-=float3(.109,.092,.131)*lineGlow(v-.081,18)*dust;
    float gas=fbm(float2(belt.x*9.57,belt.y*18.01)+1.96*float2(m,clouds));
    float lane=v+.073+.277*(gas-.49);
    float laneFalloff=exp2(-abs(lane)*14.61);
    c*=1-.518*laneFalloff*smoothstep(.316,.622,clouds);
    float knots=pow(saturate(gas*.912+clouds*.991-.56),3);
    float3 nursery=lerp(float3(1,.613,.443),float3(.556,.708,1),smoothstep(-.78,.61,belt.x));
    c+=nursery*mist*(1.16*knots+.421*lineGlow(lane+.075,18)*clouds);
    c+=float3(.014,.229,.336)*gaussian((sky-float2(.853,.171))/float2(.897,.397));
    c+=.354*mist*lights(sky,112,.09,.61)+.84*lights(sky,15,.026,.14)+.618*lights(sky,35,.037,.46)+.62*lights(sky,71,.049,.946)*(.43+mist);
    c+=fallingStars(sky)+wishTrail(q);
    c=peaks(sky.x,h,c);
    if(h<.206){
        float low=fbm(float2(sky.x*5.3-seconds*.053,h*46.2)+.192*clouds);
        float haze=exp2(-abs(h-.033-.116*(low-.48))*31);
        float warm=exp2(-2.15*abs(sky.x+.54));
        c+=lerp(float3(.13,.23,.446),float3(.668,.393,.337),warm)*haze*low;
        c+=float3(.204,.111,.088)*warm*lineGlow(h,65);
    }
    c*=1-.154*smoothstep(.99,2.48,length(sky*.92));
    return c;
}
float panoramaWidth(){return screenW+2*floor(screenH/10);}
float2 mapUV(float2 p){return .5+float2(.5*screenH/panoramaWidth(),-.5)*p;}

float4 environment(float4 position:SV_Position):SV_Target{
    float2 p=(position.xy-.5*float2(panoramaWidth(),screenH))*float2(2,-2)/screenH;
    if(p.y>=-.504){
        float3 sky=max(0,landscape(float2(p.x,max(shoreline(),p.y))));
        return float4(sky*sky,1);
    }
    // Pack an independent reflected camera in the unused lower part of the map.
    float2 q=(p+float2(0,.753))*5.5;
    if(dot(q,q)>1.68)return 0;
    float angle=-.302;
    float3 facing=float3(sin(azimuth)*cos(angle),sin(angle),cos(azimuth)*cos(angle));
    float3 eye=distanceToPet*facing;
    float3 right=float3(cos(azimuth),0,-sin(azimuth));
    float3 ray=normalize(-eye+q.x*right+q.y*cross(facing,right));
    float2 at=eye.xy-eye.z*ray.xy/min(-.001,ray.z);
    float4 actor=trace(at,ray,true);
    return float4(actor.rgb*actor.rgb,actor.a);
}

Texture2D<float4> panorama:register(t0);
static const float focal=2.28;
static const float heightAboveWater=.625;

// Wind waves in metres. Phase velocity follows the gravity-capillary dispersion
// relation. Cut frequencies above each pixel's projected footprint on the lake.
float3 waterSurface(float2 p){
    float horizon=shoreline();
    float d=max(.001,horizon-p.y);
    float depth=heightAboveWater/d;
    float2 world=float2(p.x,focal)*depth;
    float plane=min(horizon-.071,framing.y-.955/scale-.012);
    float2 origin=heightAboveWater*float2(framing.x,focal)/(horizon-plane);
    float2 offset=world-origin;
    float radius=length(offset);
    float slow=(seconds-18)*.82;
    float energy=exp2(-radius*1.25)*smoothstep(.08,.53,radius)*smoothstep(2.15,3.81,scale);
    float ripple=energy*(.023*sin(27.12*radius-16.39*slow)+.011*sin(39.1*radius-19.58*slow));
    float4 gx=0,gz=0;
    float2 slope=ripple*offset/max(radius,.001);
    float height=0;
    float footprint=2*depth/screenH;
    float2 shift=0;
    float variation=0;
    // Integrate four different positions and shutter times. Each harmonic is
    // filtered before it reaches the subpixel scale or the display Nyquist rate.
    [loop]for(int i=0;i<40;i++){
        float k=4.32*exp2(.164*i);
        float a=2.399963*i+.63*sin(3.633*i);
        float2 axis=float2(cos(a),sin(a));
        if(axis.y<-.34)axis=-axis;
        float2 change=k*footprint*float2(axis.x,dot(axis,float2(p.x,focal))/d);
        float span=length(change);
        float weight=1-smoothstep(.536,2.91,span);
        if(weight<=.001)continue;
        float omega=sqrt(k*(9.81+.000073*k*k));
        float ang=k*dot(world+shift,axis)-omega*slow+i*7.521;
        float amp=(.00992-.00021*i)*weight;
        float4 phases=ang+float4(-.39,.14,-.14,.39)*change.x+float4(.14,.39,-.39,-.14)*change.y
            +omega*float4(.0051,-.0017,.0017,-.0051);
        float4 slopes=sin(phases)*amp;
        gx+=axis.x*slopes;
        gz+=axis.y*slopes;
        float wave=cos(ang)*amp/k;
        height+=wave;
        shift+=axis*wave*1.96;
        float freq=amp*dot(axis,float2(p.x,focal))*span;
        variation+=freq*freq;
    }
    float3 view=normalize(float3(p.x,-d,focal));
    float blur=clamp(.482*sqrt(variation)*screenH,1.32,21);
    float lod=log2(blur);
    float reach=saturate(1-(horizon-plane)/d);
    float actorLod=clamp(log2((1+blur*reach)*scale/5.5),0,4.25);
    float3 scatter=float3(.0014,.0046,.021)+float3(.0015,.092,.231)*exp2(-radius*2.17);
    float3 lamp=fireball();
    float3 shorelineColor=panorama.SampleLevel(lakeFilter,mapUV(float2(p.x,horizon)),2).rgb;
    float mist=exp2(-d*41);
    float3 sum=0;
    [unroll]for(int j=0;j<4;j++){
        float3 n=normalize(float3(gx[j]+slope.x,1,gz[j]+slope.y));
        float3 bounce=reflect(view,n);
        float2 q=focal*bounce.xy/max(.1,bounce.z);
        float2 delta=q-float2(p.x,d);
        q.y=horizon+max(0,q.y);
        float3 radiance=panorama.SampleLevel(lakeFilter,mapUV(q),lod).rgb;
        // The fireball has a broad halo of unresolved specular glints.
        float2 highlight=(q-lamp.xy)/float2(.045,.106);
        radiance+=float3(1,.611,.316)*.486*lamp.z*gaussian(highlight);
        // Intersect the same reflected rays with MIU's plane at its finite distance.
        float2 hit=(float2(p.x,2*plane-p.y)+reach*delta-framing)*scale;
        hit.y+=2*height*(horizon-plane)*scale/heightAboveWater;
        if(reach>0&&dot(hit,hit)<1.63){
            float2 actorUV=mapUV(hit/5.5-float2(0,.753));
            float4 actor=panorama.SampleLevel(lakeFilter,actorUV,actorLod);
            radiance=radiance*(1-actor.a)+actor.rgb;
        }
        float mu=saturate(-dot(view,n));
        float fresnel=.0204+.9796*pow(1-mu,5);
        float3 deep=scatter*(.39+.813*saturate(13*n.z+.5));
        radiance=lerp(radiance,shorelineColor,mist);
        sum+=lerp(deep,radiance,fresnel);
    }
    return sqrt(max(0,.25*sum))*(1-.12*smoothstep(.346,.739,d));
}
float3 starLake(float2 p){
    float3 color=0;
    if(p.y<shoreline())color=waterSurface(p);
    else {
        int2 pixel=int2(.5*float2(panoramaWidth()+p.x*screenH,screenH-p.y*screenH));
        color=sqrt(panorama.Load(int3(pixel,0)).rgb);
    }
    return color;
}
float3 setColor(float2 p){
    float3 dusk=float3(.008,.019,.058)+float3(.049,.136,.309)*gaussian((p-float2(.73,.4))/1.07);
    dusk+=float3(.063,.039,.118)*gaussian((p+float2(.85,.48))/.97);
    float3 c=dusk,lake=0;
    if(night>0)lake=starLake(p);
    if(dawn>0){
        float3 cove=studio(p);
        float2 shadow=p-float2(framing.x,-.639+.271*smoothstep(21.5,22.9,seconds));
        float spread=.767/scale;
        float contact=smoothstep(5.98,7.14,seconds)*(1-smoothstep(25.934,26.67,seconds));
        float shade=contact*(.197*gaussian(shadow/float2(spread*.882,.029))+.102*gaussian(shadow/float2(spread*1.498,.071)));
        cove*=1-shade*float3(1,.932,.814);
        if(seconds>21.28&&night>0){
            // Dawn starts where the meteor disappeared and passes behind the actor.
            float2 from=p-float2(-.493,shoreline()+.062);
            float field=length(from*float2(.524,.784));
            float front=1.841*dawn-.335-.803*saturate(field*.73);
            float rise=smoothstep(-.334,.697,front);
            float flare=4*rise*(1-rise);
            float3 firstLight=lerp(float3(.338,.169,.073),float3(.121,.157,.248),saturate(field));
            float beam=gaussian(from/float2(.93,.056))+.823*gaussian(from/float2(.608,.33));
            c=lerp(lake,cove,rise)+flare*(firstLight+float3(.587,.346,.161)*beam);
        }else c=lerp(lerp(dusk,cove,dawn),lake,night);
    }else c=lerp(dusk,lake,night);
    if(seconds>3&&seconds<6.57){
        float fit=min(1,screenW/screenH/1.49);
        float2 q=p/fit;
        float intensity=smoothstep(3.065,3.436,seconds)*(1-smoothstep(5.95,6.457,seconds));
        float pixels=2/(fit*screenH);
        float3 block=letters(q,c,pixels);
        if(q.y<-.385){
            float2 mirror=float2(q.x,-.766-q.y);
            float3 image=letters(mirror,c,pixels+.018);
            block=lerp(block,image,.182*exp2(17*(q.y+.385)));
        }
        c=lerp(c,block,intensity);
    }
    return c;
}
// The flying point leaves a short trail in 3D space, hidden by the shell on the far side.
float3 flight(float3 ro,float3 ray,float3 right,float3 up,float coverage){
    float3 prev=spark-ro;
    float3 off=prev-dot(prev,ray)*ray;
    float2 d=float2(dot(off,right),dot(off,up));
    float r=length(off);
    float glow=.32*lineGlow(r,6)+1.01*lineGlow(r,30)+1.7*gaussian(d/.046);
    float beam=.83*lineGlow(abs(d.x),245)*lineGlow(d.y,11)+.64*lineGlow(abs(d.y),245)*lineGlow(d.x,10);
    float3 gold=float3(1,.518,.091);
    float3 result=(gold*glow+float3(1,.93,.74)*beam)*(1-coverage*(1-smoothstep(.58,.79,spark.z)));
    if(r<2.1){
        float3 last=off;
        float trail=0;
        [loop]for(int i=1;i<=9;i++){
            float a=(seconds-6.5)*2.03-2.26-.109*i;
            float3 p=float3(1.47*sin(a),.644+.181*cos(a*1.16),.18+.92*cos(a));
            float3 q=p-ro;
            float3 end=q-dot(q,ray)*ray;
            float3 v=end-last;
            float f=saturate(-dot(last,v)/max(.000001,dot(v,v)));
            float dist=length(last+v*f);
            float fade=saturate(1-(i-1+f)/9.);
            float tip=fade*fade*(1-coverage*(1-smoothstep(.64,.82,p.z)));
            trail=max(trail,tip*(.82*lineGlow(dist,91)+.29*lineGlow(dist,19)));
            last=end;
        }
        result+=gold*trail;
    }
    return result*sparkle;
}
float4 film(float4 position:SV_Position):SV_Target{
    float2 screen=(position.xy-.5*float2(screenW,screenH))*float2(2,-2)/screenH;
    float3 toward=float3(sin(azimuth)*cos(elevation),sin(elevation),cos(azimuth)*cos(elevation));
    float3 ro=distanceToPet*toward;
    float3 right=float3(cos(azimuth),0,-sin(azimuth));
    float3 up=cross(toward,right);
    float2 q=(screen-framing)*scale;
    float3 ray=normalize(-ro+q.x*right+q.y*up);
    float2 uv=ro.xy-ro.z*ray.xy/min(-.001,ray.z);
    float4 pet=0;
    if(dot(uv,uv)<1.685){
        [loop]for(int i=0;i<(int)Model::samples;i++){
            float2 offset=rotate(float2(.88,0),i*2.39996)*sqrt((i+.5)/Model::samples)*scale/screenH;
            pet+=trace(uv+offset,ray)/Model::samples;
        }
    }
    float3 sky=0;
    if(pet.a<1&&finish<1)sky=setColor(screen);
    float alpha=pet.a+(1-pet.a)*(1-finish);
    float3 c=pet.rgb+sky*(1-pet.a)*(1-finish);
    if(sparkle>.001){
        float3 flare=flight(ro,ray,right,up,pet.a);
        c*=1-.586*saturate(flare.r*2.41)*float3(.18,.52,.83);
        c+=flare;
    }
    float3 hot=max(0,c-.885);
    c=lerp(min(c,.885)+hot/(1+hot*6.42),saturate(c),landing);
    c+=(sampleHash(position.xy)+sampleHash(position.yx+73)-1)*alpha/255.;
    c*=smoothstep(.0,.396,seconds);
    return float4(clamp(c,0,alpha),alpha)*(1-fadeOut);
}
