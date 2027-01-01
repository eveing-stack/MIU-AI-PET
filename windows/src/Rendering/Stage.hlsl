// The observatory is rendered into the character preview, never into the desktop HWND.
#define MIU_STAGE 1
#include "Pet.hlsl"
Texture3D<float> field:register(t0);
SamplerState repeatLinear:register(s0);
RWTexture2D<float4> frame:register(u0);
static const float deck=-.932;
static const float3 sun=float3(-.63,.47,.619);
float3 tint(float3 day,float3 dusk){return lerp(day,dusk,night);}
float noise(float3 p){return field.SampleLevel(repeatLinear,p/128.,0);}
float hash(float2 x){
    float3 h=frac(x.xyx*float3(.1031,.103,.0973));
    h+=dot(h,h.yzx+33.33);
    return frac((h.x+h.y)*h.z);
}
float starField(float2 uv,float density){
    float2 p=uv*density;
    float2 cell=floor(p);
    float r=hash(cell);
    float2 d=frac(p)-.2-.6*float2(hash(cell+72),hash(cell+33));
    float width=density/(sceneHeight*1.85);
    float star=gaussian(d/max(width*.73,.021))+.14*gaussian(d/max(width*2.65,.047));
    return star*smoothstep(.908,.999,r)*(.7+.27*sin(1.61*seconds+47*r));
}
float3 planet(float3 sky,float3 ro,float3 ray){
    float3 center=float3(34.65,5.56,-96);
    float3 v=(ro-center)/7.26;
    float b=dot(v,ray);
    float3 closest=v-b*ray;
    float d=length(closest);
    if(d>2.05)return sky;
    float aa=6.7/sceneHeight;
    float3 axis=normalize(float3(-.27,.944,.18));
    float rayPlane=dot(axis,ray);
    float t=-dot(axis,v)/(rayPlane>=0?max(rayPlane,.0001):min(rayPlane,-.0001));
    float3 ringPos=v+t*ray;
    float r=length(ringPos);
    float rings=(smoothstep(1.18,1.24,r)-smoothstep(1.75,1.81,r))*(.82+.18*sin(82*r));
    rings*=1-.7*lineGlow(r-1.57,72);
    float3 shade=ringPos-sun*max(0,dot(sun,ringPos));
    float3 ringColor=tint(float3(.98,.94,.88),float3(.83,.86,1))*(.4+.6*smoothstep(.95,1.07,length(shade)));
    float3 n=normalize(closest-sqrt(saturate(1-d*d))*ray);
    float freq=dot(n,axis)*13+.34*noise(4*n+float3(.04*seconds,0,1));
    float bands=.5+.5*sin(freq*2+.72*sin(2.35*freq));
    float3 gas=lerp(float3(.40,.48,.88),float3(.98,.72,.73),.46+.27*sin(freq)+.15*bands);
    float phase=.21+.79*smoothstep(-.31,.95,dot(n,sun));
    float3 globe=gas*phase+float3(.19,.52,1)*pow(saturate(d),5)*.40;
    globe+=float3(.92,.76,.93)*lineGlow(d-.999,42)*(.34+.41*phase);
    globe=lerp(globe,sky,lerp(.34,.068,night));
    float mask=1-smoothstep(1-aa,1+aa,d);
    float front=step(t,-b);
    float3 color=lerp(sky,globe,mask);
    color+=float3(.32,.49,1)*(.08*lineGlow(d-1,5)+.2*lineGlow(d-1,18));
    return lerp(color,ringColor,.70*rings*lerp(1-mask,1,front));
}
float3 skyColor(float3 ro,float3 ray){
    float2 uv=ray.xy/max(.1,-ray.z);
    float3 horizon=tint(float3(.874,.861,.998),float3(.348,.358,.69));
    float3 zenith=tint(float3(.085,.491,.995),float3(.018,.038,.148));
    float3 sky=lerp(horizon,zenith,smoothstep(-.058,.249,ray.y));
    float k=gaussian((uv-float2(-.37,.052))/float2(.23,.096));
    sky=lerp(sky,tint(float3(1,.734,.562),float3(.92,.38,.53)),k*.62);
    sky+=tint(float3(.275,.21,.108),float3(.15,.07,.03))*gaussian((uv-float2(-.365,.045))/.044);
    float sunDisc=1-smoothstep(.015,.0164,length(uv-float2(-.365,.044)));
    sky+=float3(.32,.4,.51)*sunDisc*(1-night);
    float arc=gaussian(float2((uv.y-.13-.075*sin(uv.x*5))/.084,0));
    sky+=float3(.10,.18,.34)*arc*noise(ray*5+.008*seconds)*night;
    sky+=float3(.84,.92,1)*(.17+.83*night)*(starField(uv,46)+.45*starField(uv+9,97));
    return planet(sky,ro,ray);
}
// Strata in world space. Increasing step length resolves nearby billows before the distant haze.
float densityCloud(float3 p){
    float3 q=p*float3(.52,.65,.471)+float3(.081*seconds,.014*sin(.38*seconds),-.03*seconds);
    q+=.39*noise(q*1.74+87.);
    float f=.51*noise(q)+.26*noise(q*2.17+12)+.134*noise(q*4.55+26)+.065*noise(q*9.29+55)+.031*noise(q*19.41);
    return saturate((f-.482-.148*(p.y+1.365))*7.25);
}
float3 clouds(float3 sky,float3 ro,float3 ray,float start){
    if(ray.y>.1)return sky;
    float3 light=normalize(float3(-.72,.64,-.57));
    float t=start;
    float trans=1;
    float3 result=0;
    float3 top=tint(float3(.995,.997,1),float3(.59,.72,1));
    float3 base=tint(float3(.306,.418,.836),float3(.052,.078,.238));
    [loop]for(int i=0;i<65;i++){
        float stepSize=.056+.03*t;
        float3 p=ro+ray*t;
        if(p.y>1.36||trans<.012)break;
        float f=densityCloud(p);
        if(f>.004){
            float key=saturate(.37+(f-densityCloud(p+light*.29))*.82-.37*densityCloud(p+light*.83)+.22*p.y+.29);
            float skyshine=saturate(.65+.27*p.y);
            float3 albedo=lerp(base,top,saturate(.775*key+.412*skyshine));
            albedo+=float3(.29,.113,.049)*key*exp2(-abs(p.x+4)*.47);
            float haze=1-exp2(-max(t-6,0)*.036);
            albedo=lerp(albedo,sky,haze);
            float a=1-exp2(-f*stepSize*3.75);
            result+=a*trans*albedo;trans*=1-a;
        }
        t+=stepSize;
    }
    return result+sky*trans;
}
// A panoramic cylindrical hull, a lower rail, illuminated mullions and laminated glass.
float windowHit(float3 ro,float3 ray){
    float2 delta=ro.xz-float2(0,.55);
    float a=dot(ray.xz,ray.xz),b=dot(ray.xz,delta);
    return (-b+sqrt(max(0,b*b-a*(dot(delta,delta)-10.24))))/max(a,.001);
}
float3 cabin(float3 ro,float3 ray,float t,bool reflection){
    float3 p=ro+ray*t;
    float angle=atan2(p.x,.55-p.z);
    float az=abs(angle);
    float y=p.y+.026*cos(2*angle);
    float aa=max(.001,t*1.02/(sceneHeight*1.92));
    float fin=abs(az-1.073)*3.2;
    float ledge=min(y+.657,1.8-y);
    float3 steel=tint(float3(.16,.24,.458),float3(.053,.106,.207));
    float3 opal=tint(float3(.846,.895,.982),float3(.15,.24,.43));
    float3 lamp=tint(float3(.685,.95,.999),float3(.17,.79,1));
    float2 joint=float2(fin-.106,ledge);
    float corner=.12;
    float d=max(joint.x,joint.y)<corner?corner-length(corner-joint):min(joint.x,joint.y);
    if(reflection)aa=max(aa,.019);
    float3 color=0;
    if(d>-aa){
        color=skyColor(ro,ray);
        if(!reflection)color=clouds(color,ro,ray,t+.16);
        color+=float3(.046,.064,.102)*pow(saturate(az*.72),3);
        float band=az+.082*y;
        color+=float3(.044,.06,.102)*(lineGlow(band-.81,32)+.8*lineGlow(band-.86,142));
        color=lerp(color,lamp,.22*lineGlow(d,14));
    }
    if(d<aa){
        float q=d;
        float3 panel=lerp(steel,opal,.43+.436*cos(q*24.5));
        panel+=float3(.19,.215,.26)*lineGlow(q+.018,95);
        panel*=1-.37*lineGlow(q+.057,135);
        panel+=lamp*lerp(.5,.82,night)*(.83*lineGlow(q+.086,95)+.25*lineGlow(q+.086,15));
        panel*=1-.32*smoothstep(.13,.29,-q);
        panel*=1-.42*lineGlow(y+.802,87);
        panel+=opal*.35*lineGlow(y+.816,137);
        float side=abs(az-.648);
        panel+=lamp*(.6+.4*sin(.6*seconds+angle*4))*gaussian(float2(side*17,(y+.852)*13))*.24;
        panel+=lamp*.58*gaussian(float2((frac(side*41)-.5)*5,(y+.851)*95))*(1-smoothstep(.065,.07,side));
        panel+=lamp*(.075+.925*smoothstep(.64,.72,cos(5.5*angle)))*lineGlow(y+.855,68);
        color=lerp(panel,color,smoothstep(-aa,aa,q));
    }
    return color;
}
float3 floorColor(float3 ro,float3 ray,float dist,float4 cat){
    float3 p=ro+ray*dist;
    float3 mirror=reflect(ray,float3(0,1,0));
    float3 reflected=cabin(p,mirror,windowHit(p,mirror),true);
    reflected=lerp(reflected,cat.rgb/max(.01,cat.a),cat.a*.82);
    float f=pow(1-saturate(-ray.y),4);
    float3 surface=tint(float3(.717,.813,.984),float3(.053,.106,.245));
    float r=length(p.xz);
    surface+=float3(.113,.146,.225)*gaussian(p.xz/float2(1.64,1.48));
    float3 c=lerp(surface,reflected,.26+.42*f);
    float az=atan2(p.x,p.z);
    float3 glint=tint(float3(.93,.85,.87),float3(.16,.72,1));
    c+=glint*.215*lineGlow(r-1.342,124);
    c+=glint*(.42+.41*night)*lineGlow(r-1.322,80)*pow(max(0,cos(4*az+seconds*.27)),31);
    c+=float3(.32,.48,.73)*(.036*lineGlow(r-1.9,2)+.34*lineGlow(r-1.842,106));
    c+=tint(float3(.128,.068,.03),float3(.084,.046,.097))*gaussian((p.xz-float2(-1.76,-.1))/float2(.56,2));
    c+=float3(.12,.52,.94)*(.145*lineGlow(r-1.30,8)+.6*lineGlow(r-1.3,79));
    c-=float3(.064,.094,.124)*lineGlow(r-1.42,155);
    c+=float3(.26,.55,.89)*.15*lineGlow(abs(p.x)-2.73,7);
    c*=1-(.54-1.21*altitude)*gaussian(p.xz/float2(.52,.43));
    c+=float3(.04,.58,1)*.18*gaussian((p.xz-float2(0,.39))/float2(.68,.27));
    return c;
}
[numthreads(8,8,1)]
void main(uint3 id:SV_DispatchThreadID){
    if(id.x>=(uint)sceneWidth||id.y>=(uint)sceneHeight)return;
    float2 plane=(float2(id.xy)+.5-.5*float2(sceneWidth,sceneHeight))*float2(2,-2)/sceneHeight;
    float theta=.092*pointerX+.016*sin(.32*seconds);
    float3 ro=float3(4.5*sin(theta),.21+pointerY*.122+.032*sin(.41*seconds),4.5*cos(theta));
    float3 forward=normalize(float3(0,-.182,0)-ro);
    float3 right=normalize(cross(forward,float3(0,1,0)));
    float3 up=cross(right,forward);
    float3 dir=normalize(3.68*forward+plane.x*right+plane.y*up);
    float2 uv=ro.xy-ro.z*dir.xy/dir.z;
    float wall=windowHit(ro,dir);
    float edge=ro.y+wall*dir.y-deck;
    float aa=wall*.34/sceneHeight;
    float distance=(deck-ro.y)/min(-.0001,dir.y);
    float3 p=ro+dir*distance,mirror=reflect(dir,float3(0,1,0));
    float2 projected=p.xy-p.z*mirror.xy/mirror.z;
    int count=abs(uv.x)>1.12?0:(int)Model::samples;
    int reflections=edge<aa&&p.z>0&&projected.y>-.96&&abs(projected.x)<1.02?(int)min(10,Model::samples+2):0;
    float phase=hash(floor(p.xz*sceneHeight))*6.283185;
    float4 pet=0,cat=0;
    // Primary rays and rough floor reflections use a single actor shader.
    [loop]for(int i=0;i<count+reflections;i++){
        bool reflection=i>=count;
        float2 jitter=rotate(float2(.0125,0),phase+(i-count)*2.39996)*sqrt(max(0.,i-count));
        float2 sub=rotate(float2(.78,0),i*2.39996)*sqrt((i+.5)/max(1,count))*1.17/sceneHeight;
        float4 c=trace(reflection?projected+jitter:uv+sub,reflection?mirror:dir,reflection);
        if(reflection)cat+=c/max(1,reflections);
        else pet+=c/max(1,count);
    }
    float3 bg=0;
    if(pet.a<1){
        if(edge<aa)bg=floorColor(ro,dir,distance,cat);
        if(edge>-aa)bg=lerp(bg,cabin(ro,dir,wall,false),smoothstep(-aa,aa,edge));
    }
    // Gentle shoulder for sunlit glass and highlights, in display space.
    float3 bright=max(bg-.876,0);
    bg=min(bg,.876)+bright/(1+bright*7.4);
    float3 rgb=pet.rgb+bg*(1-pet.a);
    rgb+=(hash(float2(id.xy))+hash(float2(id.yx)+47)-1)/255.;
    frame[id.xy]=float4(saturate(rgb.bgr),1);
}

