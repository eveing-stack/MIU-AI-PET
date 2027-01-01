// EVEING • MIU studio optics. Camera looks down -Z. All rays and materials remain procedural.
#include "Appearance.hlsli"
float4 VS(uint id:SV_VertexID):SV_Position {
    return float4(id==2?3:-1,id==1?3:-1,0,1);
}
float2 turn(float2 p,float a){
    float s,c; sincos(a,s,c);
    return float2(c*p.x-s*p.y,s*p.x+c*p.y);
}
float3 local(float3 p){
    p.xy=turn(p.xy,roll);
    p.xz=turn(p.xz,yaw);
    p.yz=turn(p.yz,pitch);
    return p;
}
float3 world(float3 p){
    p.yz=turn(p.yz,-pitch);
    p.xz=turn(p.xz,-yaw);
    p.xy=turn(p.xy,-roll);
    return p;
}
float sq(float a){return a*a;}
float gauss(float2 v){return exp2(-dot(v,v));}
float band(float d,float w){return exp2(-sq(d/w));}
float3 linearize(float3 c){return c*c;}
float3 encode(float3 c){
    // soft highlight shoulder, preserve dark blues
    c=max(c,0);
    return sqrt(min(c,.86)+.14*(1-exp(-max(c-.86,0)*7.14)));
}
float2 panelUV(float3 r,float3 axis){
    float3 x=normalize(cross(float3(.0001,1,0),axis));
    return float2(dot(x,r),dot(cross(axis,x),r));
}
// Rectangular softboxes, with two diffuser panes in the key reflection.
float3 studio(float3 r,float blur){
    float3 c=0;
    [loop]for(int i=0;i<3;i++){
        float4 l=light[2*i],t=light[2*i+1];
        float2 uv=panelUV(r,l.xyz);
        float soft=t.w*.055+blur;
        float2 v=abs(uv)/float2(i==0?.61:.37,i==2?.47:.157);
        float a=length(v*v);
        float p=(1-smoothstep(.94-soft*2,1+soft*3,a))*smoothstep(.32,.67,dot(r,l.xyz));
        if(i==0)p*=1-.89*band(uv.x+.27,.01+blur*.04)*saturate(1-blur*3);
        c+=t.rgb*l.w*(p*(i==0?1.04:.46)+.085*pow(saturate(dot(r,l.xyz)),7));
    }
    return c;
}
float3 boxArc(float3 r,float3 axis,float w,float h,float blur){
    float2 uv=panelUV(r,axis);
    float v=length(pow(abs(uv/float2(w,h)),4));
    float cut=1-.94*band(uv.x+w*.38,.008+blur*.035);
    return cut*smoothstep(.2,.71,dot(axis,r))*(1-smoothstep(1-blur,1+blur*3,v))*lerp(.13,1.14,saturate(.62-uv.x/w));
}
float3 environment(float3 r) {
    float horizon=band(r.y+.16,.1);
    float3 c=lerp(float3(.14,.36,.67),float3(.94,.96,1),smoothstep(-.72,.85,r.y));
    c*=.46+.47*smoothstep(-.6,.43,r.x*r.z)+.34*horizon;
    c+=float3(.18,.4,.6)*band(r.x-.45,.08);
    c+=float3(.52,.62,.7)*band(r.x+.68,.16);
    return c*.79+float3(1,.965,.96)*smoothstep(.65,.72,-r.x)*band(r.y-.31,.22)*1.8
      +light[2].w*light[3].rgb*band(r.x-.18,.036)*smoothstep(.26,.53,r.y)*1.6;
}
#include "Glass.hlsli"
float3 ceramic(float3 base,float3 n,float mat,float f,float ao,bool isEar){
    float rough=isEar?earRough:shellRough,coat=isEar?.65:shellCoat;
    float3 r=reflect(float3(0,0,-1),n);
    float3 diff=float3(.42,.55,.86)*ambient*(1+.34*n.y);
    diff=diff*.57+irradiance(n)*(.08+.23*ambient);
    float3 sheen=ibl(r,rough)*(.061+.16*f)*coat;
    float cinema=mat==2?1:0;
    float metallic=isEar?(mat==3?.96:mat==5?.84:mat==6?.41:mat==7?.82:mat==8?.26:0):metal;
    float3 pigment=linearize(base);
    if(mat==8){
        float3 iridescence=.60+.40*cos(9*n.z+float3(3.65,1.04,-.65)+1.34*n.x);
        pigment*=.60+.67*iridescence;
    }
    float3 rim=0;
    [loop]for(int i=0;i<3;i++){
        float4 l=light[2*i],t=light[2*i+1];
        float nl=dot(n,l.xyz);
        float lambert=saturate((nl+.49*t.w)/(1+.49*t.w));
        float3 h=normalize(l.xyz+float3(0,0,1.0001));
        float nh=saturate(dot(n,h));
        float a=.046+.47*rough+.17*t.w;
        if(mat==5)a*=lerp(.47,1.32,saturate(abs(dot(h,float3(n.y,-n.x,0)))*2.82));
        float ggx=sq(a*a/max(.0001,1-nh*nh*(1-a*a)));
        float3 power=l.w*t.rgb;
        diff+=power*lambert*(i==0?.56:(i==1?.43:.13));
        sheen+=ggx*power*coat*(.83-.45*rough);
        rim+=(i==0?float3(1,.83,.67):float3(.13,.85,1.55))*power*
             pow(saturate(dot(n,normalize(float3(l.xy,l.z*.3)))),6)*(i==2?1.35:.7);
    }
    float3 cool=float3(.055,.50,1.02)*sq(saturate(.63*n.x-.78*n.y));
    float3 c=pigment*(diff+float3(.072,.079,.109)+cool*.34);
    c*=lerp(float3(1,1,1),float3(.55,.67,.85),cinema);
    c+=(isEar?.52:bodyColor.w)*(1-n.z)*float3(.053,.029,.06)*(.6+.4*cos(11*n.z+float3(0,1,2)));
    float3 enamel=sheen*.49+coat*studio(r,.025+rough*.32)*(.23+.21*f);
    float3 panel=normalize(light[0].xyz+float3(.02,.31,-.94));
    enamel+=boxArc(r,panel,.62,.144,.05+rough*.48)*light[1].rgb*light[0].w*coat*.77;
    enamel+=boxArc(r,normalize(light[2].xyz+float3(0,.47,-.84)),.15,.46,.25)*light[3].rgb*light[2].w*coat*.37;
    if(mat==9){
        float3 scatter=irradiance(-n)*.64+float3(.11,.21,.14)*smoothstep(.1,.7,f);
        c=lerp(c,scatter*sqrt(pigment)*1.31,.35+f*.4);
    }
    c+=enamel*shine;
    if(metallic>.001){
        float3 mirror=ibl(r,rough)*.56+environment(r)*(.24-.13*rough)+studio(r,rough*.29)*.70;
        if(mat==3)mirror+=float3(.24,.36,.45)*band(r.y+.21*sin(r.x*6),.065);
        if(mat==5)mirror*=.96+.04*cos((n.y+.3*n.x)*135);
        c=lerp(c,lerp(pigment,1,f*.53)*(.064+mirror*shine)+enamel*shine*.54,metallic);
    }
    if(!isEar&&transparency>0)c=lerp(c,pigment*(.1+irradiance(-n)*.4)+ibl(r,rough)*.39*shine,transparency*.67);
    c+=rim*(.092+f*1.75+cinema*.23)+f*(float3(.37,.38,.41)+cool*.72);
    c+=cinema*pow(saturate(1-n.z),2.1)*(float3(.072,.61,1.34)*saturate(n.x-n.y)+float3(1.8,.56,.072)*saturate(-n.x+n.y));
    return c*ao;
}
// Refraction at two boundaries of a curved shell. Channel-dependent IOR splits the reflected room near grazing angles.
float3 crystal(float3 p,float3 ray,float3 n,float3 base,float f,float amount,float ao,float side,float angle){
    bool isEar=side!=0;
    float rough=isEar?earRough:shellRough,coat=isEar?.90:shellCoat;
    float3 inc=room(ray,side,angle);
    float3 r=reflect(inc,n);
    float ri=isEar?earIor:shellIor;
    float spread=(isEar?earDispersion:bodyDispersion)*min(1,refractLevel);
    RayPath path=glassPath(p,ray,isEar?earDepth:shellDepth,ri,side,angle);
    float3 transmitted=0;
    float3 attenuate=beer(linearize(base),path.travel,amount);
    float3 reflected=(ibl(path.reflection,rough)*.56+environment(path.reflection)*.45)*shine;
    float3 secondary=reflectLevel>1?ibl(path.ghost,rough+.08)*beer(base,path.echo,amount)*shine:0;
    float fr=lerp(fresnel(ri,-dot(path.direction,path.inner)),1,path.total);
    [unroll]for(int k=0;k<3;k++){
        // Per-wavelength rays share the green intersection, then exit at distinct Snell angles.
        float eta=max(1,ri+(k-1)*.08125*spread);
        float3 t=refract(ray,local(n),1/eta);
        if(isEar){
            float3 en=local(n);en.x*=side;en.xy=turn(en.xy,angle);
            t=refract(ray,en,1/eta);
        }
        float3 exitRay=lerp(ray,refract(t,path.inner,eta),min(1,refractLevel));
        float3 v=dot(exitRay,exitRay)>.01?room(exitRay,side,angle):path.reflection;
        float3 env=environment(v)*.45+ibl(v,rough)*.39;
        transmitted[k]=lerp(env[k],reflected[k],fr)*attenuate[k]+.14*reflected[k]+(.04+.21*fr)*secondary[k];
    }
    float edge=1-smoothstep(.064,.61,n.z);
    float3 c=transmitted*lerp(float3(.56,.79,1),float3(1.06,.99,.99),smoothstep(-.44,.72,n.y))*linearize(base);
    float focus=saturate(.94-rough*2);
    float az=atan2(n.y,n.x);
    float arc=band(n.z-(.76+.025*sin(3*az)),.012+rough*.062);
    float panes=band(sin(az*4+.34),.69);
    c+=(.44+.46*coat)*arc*panes*focus*saturate(n.y+.24)*light[0].w;
    float3 prism=exp2(-pow(abs((n.z-.196+float3(-.023,0,.023)*spread)/.009),2));
    c+=prism*focus*.68*band(cos(az*5),.25);
    c+=float3(.042,.063,.087)+float3(.011,.109,.24)*saturate(-n.y);
    float3 front=(environment(r)*.89+ibl(r,rough)*.69)*shine;
    c=lerp(c,front,.08+.86*path.fr);
    c+=attenuate*(.22+.52*coat)*reflected*band(fr-.56,.127)*(1-.7*rough);
    c+=studio(r,rough*.12)*(.78+f)*coat*shine+float3(.31,.49,.7)*band(n.z-.17,.035);
    float3 ref=environment(reflect(float3(0,0,-1),normalize(n+float3(.08,-.16,0))));
    float3 split=float3(-1,0,1)*spread*1.23;
    c*=1-edge*.65;
    c*=1-(isEar?.41:.24)*band(n.z-.57,.11);
    c+=float3(.43,.57,.74)*band(n.z-.52,.012)*focus;
    c+=edge*(ref*.31+float3(.125,.17,.24)*(.68+.7*cos(n.z*54+split*1.8)));
    c+=pow(1-saturate(abs(n.z-.30)*4.0),12)*(.27+studio(r,.18));
    c+=edge*exp2(-pow(abs((n.z-.245+split*.016)/.014),2))*float3(.62,.73,.88);
    c+=boxArc(r,normalize(light[0].xyz+float3(0,.4,-1.08)),.67,.118,.125)*light[0].w;
    c+=float3(.48,.57,.92)*light[2].w*band(r.y-.39,.09)*smoothstep(.35,.62,r.x);
    float streak=pow(saturate(.5+.5*cos(atan2(n.y,n.x)*11+1.24)),9);
    float3 glints=exp2(-pow(abs((n.z-.37+split*.028)/.051),2));
    c+=streak*glints*float3(.96,1.23,1.67);
    c+=float3(.35,.46,.64)*band(n.z-.47,.017)*(.28+.46*streak);
    c*=1-.22*band(n.z-.398,.047);
    if(rough>.35)c=lerp(c,irradiance(n)*linearize(base)*.7,saturate(rough-.28));
    if(!isEar){
        c=lerp(c,c*linearize(base)*(.11+ibl(r,rough)*.88),metal);
        c+=(bodyColor.w-.52)*float3(.095,.052,.115)*(1-n.z);
        c=lerp(irradiance(n)*linearize(base)*.71,c,saturate(transparency/.92));
    }
    return (c*amount+float3(.51,.67,.83)*(1-amount))*ao;
}
float heartSdf(float2 p){
    p.x=abs(p.x);p.y+=.5;
    if(p.y+p.x>1)return length(p-float2(.25,.75))-.353553;
    return min(length(p-float2(0,1)),length(p-.5*max(p.x+p.y,0)))*sign(p.x-p.y);
}
float starSdf(float2 p){
    p=abs(p);float2 q=sqrt(p);
    return (q.x+q.y)*(q.x+q.y)-1;
}
float3 eye(float2 p,float side){
    float2 center=float2(.345*HatTint091.w,.005);
    float2 localEye=(p-center)/ShirtTint091.w;
    float2 gridEye=localEye+float2(.063*gaze.x*(side-1),0)/ShirtTint091.w;
    float2 target=float2(.063*gaze.x*side,.067*gaze.y)/ShirtTint091.w;
    p=gridEye-target;
    float closing=max(blink,side>0?wink:0);
    p=turn(p,scowl*.40);
    float open=(1-closing)*saturate(1-.82*smile-.90*sleeping-.41*sadness-.18*max(0,scowl)-saturate(-scowl*side)*.5);
    float bend=.056*smile-.027*sleeping-.048*sadness+.077*(side>0?wink:0);
    p+=thinking*float2(.022,-.029);
    float2 radii=float2(.082-.012*wide+.026*smile+.022*sleeping+.021*(side>0?wink:0),lerp(.010,.131,open));
    radii*=1+.20*surprise+.05*listening*cos(time*5);
    float style=Style091.x;
    float2 cell=0;
    float spacing=(style==1?.027:.036)*Style091.z;
    float focus=saturate(1-2*(sleeping+sadness+scowl+heart+celebration+surprise+thinking+voice+listening+scanning));
    float like=max(heart,Eyes091.y==2?focus:0);
    float arc=max(smile,Eyes091.y==1?focus:0);
    if(style==1||style==2){
        float2 grid=gridEye/spacing;
        cell=grid-round(grid);
        p=turn(round(grid)*spacing-target,scowl*.40)+thinking*float2(.022,-.029);
        bend+=.095*max(0,arc-smile);
        radii.x+=.032+.046*arc;
        radii.y=max(spacing*.57,radii.y*(1-.85*arc));
    }
    if(style==4){
        bend+=.062-.085*sadness-.053*sleeping;
        radii=float2(.131,.013+.01*open);
    }
    if(style==5){
        radii=float2(.031+.016*listening,.015+open*.023);
        p.y=sign(p.y)*max(0,abs(p.y)-open*(.059+.029*voice*sin(time*13)+.025*thinking*sin(time*7+side)));
        p.x=sign(p.x)*max(0,abs(p.x)-.039*closing);
    }
    float2 q=float2(p.x/radii.x,(p.y+bend*(sq(p.x/radii.x)-.52))/radii.y);
    float d=length(q);
    if(like>.001){
        float h=heartSdf(p/float2(.22,.21));
        if(Eyes091.y==2&&heart<.01)h=abs(h)-.103;
        d=lerp(d,1+h*1.95,like*(1-closing));
    }
    if(Eyes091.z>.01){
        float2 v=p*float2(side,1);
        float check=abs(v.y-((v.x<-.03)?-.87:1.13)*(v.x+.03)+.061);
        d=lerp(d,max(abs(v.x)/.125,check/.027),Eyes091.z*(1-closing));
    }
    if(celebration>.001)d=lerp(d,1+starSdf(turn(p,.17*sin(time*6))/float2(.151,.171)),celebration*(1-closing));
    float3 ice=lerp(eyeColor.rgb,float3(1,.21,.43),heart);
    ice=lerp(ice,float3(1,.64,.082),celebration);
    ice=lerp(ice,float3(1,.25,.047),saturate(scowl));
    float3 top=lerp(eyeTop.rgb,lerp(ice,1,.67),saturate(heart+celebration+scowl));
    float3 core=lerp(ice*float3(.56,.76,1.03),top,smoothstep(-.75,.72,q.y));
    core=lerp(core,ice*1.12,smoothstep(.86,1,d));
    float feather=clamp(.60/(min(width,height)*zoom*min(radii.x,radii.y)),.012,.25);
    float3 c=linearize(core)*(1-smoothstep(1-feather,1+feather,d));
    if(style==0)c+=float3(1,1,1)*(1-smoothstep(.013,.017,length(p-float2(-.024*side,.059))))*smoothstep(.45,1,open);
    float2 halo=p/(float2(.135,.081+.107*open)*eyeTop.w);
    float spread=gauss(halo*1.55);
    if(bloomLevel>1)spread+=.062*gauss(halo*.72);
    c+=bloom*linearize(ice)*float3(.37,.31,.86)*spread;
    c+=bloom*linearize(ice)*.30*band(d-1,.073)+.38*band(d-.964,.026);
    if(style==1||style==2){
        float radius=(style==1?length(cell):max(abs(cell.x),abs(cell.y)));
        float size=(style==1?.327:.391)*Style091.w;
        float pixels=spacing*min(width,height)*zoom*.39;
        float aa=clamp(.29/max(.1,pixels),.035,.22);
        float diode=1-smoothstep(size-aa,size+aa,radius);
        float lit=1-smoothstep(.91,1.09,d);
        float3 led=linearize(lerp(ice,top,.24+.28*saturate(q.y)));
        float cover=lerp(.55,diode,smoothstep(.89,2.15,pixels));
        c=led*(lit*(2.12*cover+.026*bloom)+bloom*.19*spread);
    }else if(style==3){
        float iris=length(q*float2(.88,1));
        float3 ring=linearize(ice)*(.14+.27*sq(sin(atan2(q.y,q.x)*16+iris*7)));
        ring*=smoothstep(.36,.55,iris)*(1-smoothstep(.9,1.14,iris));
        ring+=linearize(ice)*(1.6*band(iris-.94,.12)+.9*band(iris-.45,.055)+bloom*.21*spread);
        ring+=1.45*gauss((q-float2(-.31*side,.47))/.19)+.63*gauss((q-float2(.34*side,-.40))/.096);
        c=lerp(c,ring,open*(1-max(like,celebration)));
    }
    if(side>0&&sadness>.01){
        float phase=frac(time*.71);
        c+=linearize(ice)*gauss((p-float2(.093,-.09-.16*phase*phase))/float2(.018,.027))*sin(phase*3.14159)*sadness;
    }
    return c*eyeColor.w*(1-.41*sleeping)*facePower;
}
float3 display(float2 p){
    float side=p.x<0?-1:1;
    p.x=abs(p.x)-.063*gaze.x*(side-1);
    float3 c=eye(p,side);
    float2 b=p-float2(.443,-.195);
    float d=1;
    [unroll]for(int i=-1;i<=1;i++){
        float2 q=b-float2(i*.035,0);
        q.x-=side*q.y*.41;
        q.y-=clamp(q.y,-.013,.013);
        d=min(d,length(q));
    }
    float3 accents=(float3(.157,.028,.085)*(1-smoothstep(.0025,.005,d))+float3(.036,.004,.018)*gauss(b/float2(.1,.055)))*(.18+blush*3.5);
    if(voice>.001){
        float wave=sin(time*10+.86*floor(p.x*32));
        float arc=length(float2(frac(p.x*32+.5)-.5,max(0,abs(p.y+.201)-.016*(1.27+wave))*32));
        accents+=linearize(eyeColor.rgb)*voice*(1-smoothstep(.15,.35,arc))*(1-smoothstep(.07,.09,p.x));
    }
    if(scanning>.001){
        float stripe=p.y+.23-.034*sin(time*3.5);
        accents+=linearize(eyeColor.rgb)*scanning*.88*band(stripe,.006)*gauss(float2((p.x-.14*sin(time*3.5))/.184,0));
    }
    return c+accents*facePower;
}
// Rounded visor on the front half of the dielectric dome. Interior features sit behind the outer interface.
float3 curvedBox(float3 h,float3 axis,float3 tint,float strength,float haze,float cut) {
    // Curved studio strip. Image of the source is parameterized on the reflected hemisphere.
    float2 dir=normalize(axis.xy+float2(.0004,.0001));
    float2 a=h.xy*float2(1,1.085);
    float2 v=normalize(a+.00001);
    float tangent=dot(v,float2(-dir.y,dir.x));
    float across=length(a)-(.712-.161*axis.z-.043*tangent+.008*sin(time*.92)*step(1.5,visor));
    float s=.004+haze*.057;
    float flank=smoothstep(.64,.81+s,dot(dir,v));
    float panel=1-smoothstep(.077,.078+s,abs(across));
    float cutout=1-cut*(1-smoothstep(.009,.011+s,abs(tangent-.22)));
    float feather=band(tangent+.048,.42)*(.84+.22*saturate(-tangent));
    return strength*tint*flank*((panel*cutout+.27*band(across,.143))*feather);
}
float3 face(float3 p,float3 normal,float3 substrate,float border,float f){
    float crystalRim=visor==1?1:0;
    float3 n=normalize(lerp(normal,float3(p.x*.75,(p.y+.038)*1.09,1),.28));
    float3 inc=local(float3(0,0,-1));
    RayPath path=glassPath(p,inc,thickness,ior,0,0);
    float2 uv=p.xy+path.direction.xy*path.travel+local(path.transmission).xy*.009*(1-path.total);
    n.y+=breath*.005;
    n=normalize(n);
    float3 front=world(n);
    float3 r=reflect(float3(0,0,-1),front);
    float3 tint=linearize(glassColor.rgb);
    float3 c=tint*(.095+.26*sq(saturate(border))+.28*(1-glassColor.w));
    c+=float3(.005,.031,.111)*pow(saturate(border),5)*saturate(-p.y*2+.5);
    float3 attenuation=beer(.6+.4*tint,path.travel,glassColor.w);
    c+=display(uv)*lerp(1,attenuation,.8);
    float guard=smoothstep(.12,.28,length(float2(abs(uv.x)-.345,uv.y)));
    float3 echo=ibl(path.reflection,frost)*.13+ibl(path.ghost,frost+.06)*beer(tint,path.echo,glassColor.w)*.04;
    c+=guard*echo*(.008+.34*path.total)*reflectivity;
    float fr=sq((ior-1)/(ior+1));
    float3 axis=normalize(light[0].xyz+float3(.0,.24,-.74));
    float3 env=studio(r,frost*.27)*.032+ibl(r,frost)*(.003+.015*guard);
    env+=boxArc(r,axis,.657,.19,.11+frost*.87)*light[1].rgb*light[0].w*.138;
    env+=boxArc(r,normalize(light[2].xyz+float3(0,.42,-.41)),.52,.155,.13+frost)*light[3].rgb*light[2].w*.31;
    float3 key=light[1].rgb;
    if(visor<1.5)key*=float3(.89,1,1.54);
    env+=curvedBox(front,light[0].xyz,key,light[0].w*(visor==0?4.36:3.11),frost,visor==2?.15:.94);
    env+=curvedBox(front,light[2].xyz,light[3].rgb*float3(.7,.91,1.68),light[2].w*1.23,frost+.60,.0);
    float3 highlight=env*(.12+fr*6+f)*reflectivity*(1-frost*.56);
    highlight*=lerp(.12,1,guard)*lerp(1,.68,crystalRim);
    highlight+=crystalRim*guard*curvedBox(front,normalize(float3(.39,.89,.12)),float3(.39,.62,1),.42*light[2].w,frost+.1,.07)*reflectivity;
    highlight*=smoothstep(.21,.8,border)*(.74+.26*saturate(p.y*3+.66));
    c+=highlight;
    float dist=1-border;
    float3 reflectRay=path.reflection;
    float3 blue=linearize(ringColor.rgb);
    float3 edgeTint=float3(.028,.177,.59)+studio(reflectRay,.05);
    c+=edgeTint*pow(saturate(border),18)*(.061+.23*crystalRim)*reflectivity;
    float rimWidth=.0051+.00059*thickness+.0006*crystalRim;
    float split=min(1,refractLevel)*dispersion*(.002+.044*path.travel)*(1+crystalRim);
    float3 edge=exp2(-pow(abs((dist+float3(-split,0,split))/(rimWidth*.87)),2));
    float sweep=saturate(boot*1.22-abs(atan2(p.x,p.y))*.31831);
    float intensity=ringColor.w*(1+pulseDepth*(.5*sin(time*pulse*4)-.5+.16*breath))*(.04+.96*smoothstep(.01,.19,sweep));
    float3 ring=intensity*(edge*(blue*1.19+.48)+blue*float3(.2,.73,1)*innerColor.w*.41*band(dist,.028));
    ring+=intensity*blue*(.26+.44*crystalRim)*band(dist+.022,.004);
    ring+=crystalRim*intensity*(blue+.13)*band(dist-.019,.0036);
    c*=1-.80*band(dist-.018,.03);
    float3 base=lerp(c,substrate,smoothstep(-.007,.019,-dist));
    base*=1-.55*band(dist+.013,.019);
    base+=float3(.24,.52,.89)*band(dist+.017,.005)*reflectivity;
    base*=1-.28*band(dist+.043,.012);
    return base+ring;
}

// Tapered ellipsoid with a rounded triangular profile. Trace only inside the bounding interval.
float2 tip091(float side){return side<0?EarTips091.xz:EarTips091.yw;}
float earAngle091(float side){
    float base=Style091.y==3?.195:Style091.y==4?1.025:Style091.y==5?.78:.507;
    if(Extras091.x>=8)base-=Style091.y==2?.366:Style091.y==4?.291:Style091.y==5?.182:0;
    float bend=(side<0?leftEar:rightEar);
    return base+Ears091.y*.25+bend*(.35+Ears091.w)+(Style091.y==5?tip091(side).x:0);
}
float3 earSpace091(float3 p,float side){
    float2 tip=tip091(side);
    if(Style091.y==5)p.yz=turn(p.yz,-tip.y);
    else{
        // Inverse bend. Fix the socket; allow the tip to trail in depth as well as sideways.
        float h=max(0,p.y-.105*Ears091.x);
        float u=saturate(h/(Ears091.x*(Style091.y==3?.95:Style091.y==1?.42:.61)));
        float2 curve=tip*u*(1.6-.6*u);
        p.xz-=h*curve;
        p.y+=.63*h*dot(curve,curve);
    }
    p.y/=Ears091.x;
    p.z+=p.y*Ears091.z*.35;
    if(Style091.y==2){
        float fold=max(p.y-.29,0);
        p.x-=.84*fold;
        p.z-=fold*.81;
    }
    if(Style091.y==3)p.x-=p.y*p.y*(.07+.12*Ears091.w*(leftEar+rightEar));
    return p;
}
float earField(float3 p,float side){
    p=earSpace091(p,side);
    float type=Style091.y;
    float3 r=p-float3(0,.21,0);
    if(type==1)return (length(r/float3(.32,.325,.216))-1)*.134;
    if(type==2){
        float3 ab=float3(.22,-.079,.255);
        float3 q=p-float3(0,.275,0);
        float3 tip=q-ab*saturate(dot(q,ab)/dot(ab,ab));
        float bent=(length(tip/float3(.144,.136,.106))-1)*.049;
        float root=(length(r/float3(.293,.24,.19))-1)*.084;
        return min(root,bent);
    }
    if(type==3)return (length((p-float3(0,.4,0))/float3(.19,.663,.155))-1)*.093;
    if(type==4)return (length(float3(p.x/(.249-.136*p.y),(p.y-.195)/.595,p.z/.126))-1)*.083;
    if(type==5){
        float3 q=abs(r)-float3(.223-.162*r.y,.366,.097);
        float wing=length(max(q,0))+min(max(q.x,max(q.y,q.z)),0)-.042;
        float hinge=length(float2(length(p.xy)-.202,max(0,abs(p.z)-.137)))-.036;
        return min(wing,hinge)*.58;
    }
    float v=(p.y-.21)/.49;
    float w=.339*clamp(1-.54*v,.415,1.32);
    return (length(float3(p.x/w,v,p.z/(w*.69)))-1)*min(w*.585,.17)*min(Ears091.x,1);
}
float3 earRoot091(float side){
    float lift=earLift091();
    float seat=Style091.y==0?.36*lift:-.38*lift;
    return float3(side*(.49+.19*lift),.407+lift,-.122+seat);
}
float3 earBasis(float3 p,float side,float angle){
    p.x*=side;
    p.xy=turn(p.xy,angle);
    return p;
}
float traceEar(float3 ro,float3 rd,float side,out float3 coord,out float3 normal){
    float angle=earAngle091(side);
    float3 o=earBasis(ro-earRoot091(side),side,angle);
    float3 d=earBasis(rd,side,angle);
    float3 q=o-float3(0,(Style091.y==3?.40:.21)*Ears091.x,0);
    float bound=(Style091.y==3?.933:Style091.y==4?.725:.619)*max(1,Ears091.x);
    float t=-dot(q,d), disc=bound*bound-dot(q,q)+t*t;
    coord=normal=0;
    if(disc<0)return 1e3;
    float limit=t+sqrt(disc);
    t-=sqrt(disc);
    [loop]for(int i=0;i<52 && t<limit;i++){
        float3 p=o+d*t;
        float distance=earField(p,side);
        if(distance<.00015){
            coord=p;
            float2 e=float2(.001,0);
            float3 n=normalize(float3(earField(p+e.xyy,side)-earField(p-e.xyy,side),
                                     earField(p+e.yxy,side)-earField(p-e.yxy,side),
                                     earField(p+e.yyx,side)-earField(p-e.yyx,side)));
            n.xy=turn(n.xy,-angle);
            n.x*=side;
            normal=world(n);
            return t;
        }
        t+=distance;
    }
    return 1e3;
}
float3 earShade(float3 p,float3 n,float ao,float side,float3 rd){
    float angle=earAngle091(side);
    float f=pow(1-saturate(n.z),3.2);
    float3 c=ears==1||ears==4?crystal(p,earBasis(rd,side,angle),n,earColor.rgb,f,earColor.w,ao,side,angle):ceramic(earColor.rgb,n,ears,f,ao,true);
    p=earSpace091(p,side);
    float type=Style091.y;
    float y=(p.y-.368)/.206;
    float2 v=float2(p.x/(.121*clamp(1-.18*y,.67,1.3)),y);
    if(type==1)v=float2(p.x/.176,(p.y-.296)/.141);
    if(type==2)v=float2(p.x/.16,(p.y-.235)/.128);
    if(type==3)v=float2(p.x/.103,(p.y-.536)/.401);
    if(type==4)v=float2(p.x/(.141-.071*p.y),(p.y-.367)/.283);
    if(type==5)v=float2(p.x/.101,(p.y-.326)/.201);
    float d=type==5?max(abs(v.x),abs(v.y)):length(v);
    if(type==5)c*=.51+.39*smoothstep(.054,.085,abs(frac(p.y*12)-.5));
    float edge=1-d;
    c*=.89;
    float3 inner=lerp(float3(.003,.027,.212),float3(.036,.38,1),saturate(.46+.54*y));
    inner+=float3(.07,.45,1)*band(edge,.115)+float3(.25,.32,.52)*band(edge-.024,.024);
    inner*=glow*(.73+.58*earColor.w)*(.39+.61*ao);
    inner*=innerColor.rgb*float3(4.1,1.44,1);
    inner+=innerColor.rgb*listening*band(edge-.39,.18)*(.33+.27*sin(time*9+side));
    float k=smoothstep(.0,.06,p.z);
    c*=1-.54*band(edge+.032,.056)*k;
    c=lerp(c,inner,k*smoothstep(-.038,.007,edge));
    c+=innerColor.rgb*band(edge-.027,.012)*k*glow;
    c+=linearize(innerColor.rgb)*float3(.55,.48,.38)*band(edge,.27)*k*glow*innerColor.w;
    c*=1-.29*band(edge+.116,.092)*k;
    return c;
}
float bodyHit(float3 ro,float3 rd,out float3 normal){
    // Work around the minimum of the cubic along the ray, keeping the tangent roots stable.
    float3 scale=float3(1,1/.822,1/.824);
    float3 o=ro*scale,d=rd*scale;
    float t=-dot(o,d)/dot(d,d);
    float3 p=o+t*d;
    float a=dot(d,d)+.13*(p.y*d.x*d.x+2*p.x*d.x*d.y);
    float b=.13*(2*p.x*p.y*d.x+p.x*p.x*d.y);
    t-=b/(2*a);
    p=o+t*d;
    a=dot(d,d)+.13*(p.y*d.x*d.x+2*p.x*d.x*d.y);
    float c=dot(p,p)+.13*p.y*p.x*p.x-1;
    normal=0;
    if(c>=0)return 1e3;
    float e=.13*d.x*d.x*d.y;
    float u=sqrt(-c/a);
    [unroll]for(int i=0;i<3;i++)u=sqrt(-c/(a-u*e));
    p-=d*u;
    normal=normalize(float3(p.x*(1+.13*p.y),p.y+.065*p.x*p.x,p.z)*scale);
    return t-u;
}
float4 sparks(float2 uv){
    // Each glint drifts up independently and fades before touching the image edge.
    float4 fx=0;
    float energy=saturate(celebration+greeting*.82+surprise*.62);
    if(particleLevel>=1 && energy>.005 && uv.y>.08 && abs(uv.x)>.63){
        float phase=frac(time*1.14+(uv.x<0?.4:0));
        float2 pos=float2(.982+.037*sin(phase*6.28),.315+.467*phase);
        float2 d=float2(abs(uv.x),uv.y)-pos;
        float pulse=sin(phase*3.14159);
        float star=starSdf(d/(.045+.044*pulse));
        float a=saturate(.22*gauss(d/.069)+1-smoothstep(-.16,.16,star))*pulse*energy;
        fx=float4(lerp(float3(.64,.86,1),float3(1,.764,.22),celebration),1)*a;
        if(particleLevel>1){
            d+=float2(.012,.140);
            float glint=gauss(d/.017)*pulse*energy;
            fx=fx*(1-glint)+float4(1,.69,.35,1)*glint;
        }
    }
    if(sleeping>.015 && uv.x>-.25 && uv.x<.65 && uv.y>.57){
        // Four little breaths, one beat apart. Draw vector strokes before the supersample resolve.
        [unroll]for(int i=0;i<4;i++){
            float phase=frac(time*.234+i*.25+.115);
            float s=.032+.058*phase;
            float2 center=float2(-.234+.74*phase+.017*sin(phase*6.2832),
                                 .751+.276*phase+.023*sin(phase*3.14159));
            float2 p=turn((uv-center)/s,-.159-.12*sin(phase*6.28+time*.55));
            float2 d=abs(p);
            float horizontal=length(float2(max(0,d.x-.82),d.y-.88));
            float diagonal=length(p-float2(.82,.88)*clamp(dot(p,float2(.82,.88))/1.4468,-1,1));
            float z=min(horizontal,diagonal);
            float aa=1.1/(min(width,height)*s);
            float opacity=smoothstep(.0,.075,phase)*(1-smoothstep(.86,1,phase))
                         *smoothstep(.2+.60*phase,.38+.61*phase,sleeping);
            float a=(1-smoothstep(.18-aa,.18+aa,z))*opacity;
            float3 tint=lerp(float3(.223,.526,.99),float3(.538,.841,1),saturate(.54+p.y*.47));
            fx=fx*(1-a)+float4(tint,1)*a;
        }
    }
    return fx;
}
Texture2D<float4> wardrobeColor:register(t6);
Texture2D<float> wardrobeZ:register(t7);
#if defined(MIU_FILM) || defined(MIU_STAGE)
Texture2D<float4> reflectionColor:register(t8);
Texture2D<float> reflectionZ:register(t9);
#endif
SamplerState clothSampler:register(s2);
Texture2D<float> garmentDepth:register(t10);
SamplerComparisonState shadeSampler:register(s3);
// Keep shadow texels locked to the key light as the pet rotates and cloth folds.
float3 garmentLight(float3 p){
    float3 l=light[0].xyz;
    float3 right=normalize(cross(abs(l.y)>.99?float3(0,0,1):float3(0,1,0),l));
    return float3(float2(dot(right,p),dot(cross(l,right),p))*.55,.5-dot(l,p)/5);
}
float fabricShadow(float3 p,float3 normal){
    if(shadowLevel<.5||light[0].w<=0||background==-2)return 0;
    float3 map=garmentLight(p+normal*.005);
    map.xy=.5+map.xy*float2(.5,-.5);
    float facing=saturate(dot(normal,light[0].xyz));
    float radius=lerp(.0011,.0049,light[1].w);
    map.z-=(.005+.019*(1-facing))/5;
    float sum=0;
    float2 tap=float2(radius,0);
    int count=shadowLevel>1?12:6;
    [loop]for(int i=0;i<count;i++){
        float2 uv=map.xy+tap*sqrt((i+.5)/count);
        sum+=garmentDepth.SampleCmpLevelZero(shadeSampler,uv,map.z);
        tap=float2(-.73737*tap.x-.67549*tap.y,.67549*tap.x-.73737*tap.y);
    }
    return (1-sum/count)*smoothstep(.06,.47,facing)*saturate(light[0].w)*saturate(1.67*shadePower);
}
// A rounded geometric MIU monogram. The axes point right and up on the rear surface.
float miuDistance(float2 p){
    float2 m=float2(abs(p.x+.845),p.y);
    float2 v=m-float2(0,-.052),dir=float2(.435,.473);
    float d=length(v-dir*saturate(dot(v,dir)/dot(dir,dir)));
    d=min(d,length(float2(m.x-.435,m.y-clamp(m.y,-.42,.421))));
    d=min(d,length(float2(p.x-.023,p.y-clamp(p.y,-.42,.421))));
    float2 u=float2(abs(p.x-.854),p.y+.032);
    d=min(d,u.y>0?length(float2(u.x-.39,max(0,u.y-.453))):abs(length(u)-.39));
    return d-.099;
}
// Under the clear coat. Only pigment changes, so the surface normal stays continuous.
float3 rearPrint(float3 p,float3 n,float3 base){
    float2 uv=float2(-p.x,p.y+.042)/.167;
    float edge=miuDistance(uv);
    float aa=clamp(5.2/(zoom*min(width,height)*max(.35,n.z)),.005,.15);
    float3 ink=float3(.423,.465,.545);
    float lightness=dot(base,float3(.2126,.7152,.0722));
    float3 printed=ink*(.34+.60*lightness)+.46*max(base-.78,0);
    return lerp(base,printed,1-smoothstep(-aa,aa,edge));
}

// Opposing horizon samples cancel on flat slopes. The small radii describe
// the roots of a curl, while the larger radii shade cuffs, knots and metal trim.
float contact091(float2 at,float z,float pixels){
    if(shadowLevel<.5||shadePower<=0)return 1;
    float reach=max(1.0,pixels*.375);
    float2 axis=float2(.92388,.38268);
    int count=shadowLevel>1?12:6;
    float cavity=0;
    [loop]for(int i=0;i<count;i++){
        float phase=(i+.55)/count;
        float r=max(1.0,reach*(.014+.153*phase*phase));
        float2 stepUV=round(axis*r);
        float d=length(stepUV)/reach;
        float fwd=(z-wardrobeZ.Load(int3(at+stepUV,0)))*6;
        float rev=(z-wardrobeZ.Load(int3(at-stepUV,0)))*6;
        float2 rise=float2(fwd,rev);
        float2 angle=rise*rsqrt(d*d+rise*rise);
        angle*=smoothstep(.006,.035,abs(rise))*(1-smoothstep(.098,.39,abs(rise)));
        cavity+=saturate(angle.x+angle.y-.09);
        axis=float2(.36236*axis.x-.93204*axis.y,.93204*axis.x+.36236*axis.y);
    }
    return 1-min(.313,cavity/count*.731)*saturate(1.47*shadePower);
}

float4 actor(float2 screen,float3 ray,float4 backdrop,bool reflectionView=false){
    float2 map=screen*float2(.375,-.375)+.5;
    float2 fit=framing091();
    screen=(screen-float2(0,fit.y))/fit.x;
    float3 ro=float3(screen-motion091()+float2(0,.076),0)-3*ray;
    ro.xy/=float2(1-stretch*.44,1+stretch);
    ro=local(ro);
    float3 rd=local(ray);
    float3 n;
    float t=bodyHit(ro,rd,n);
    float3 lp,ln,rp,rn;
    float lt=traceEar(ro,rd,-1,lp,ln);
    float rt=traceEar(ro,rd,1,rp,rn);
    float3 c=0;
    float hit=0;
    float coverage=1;
    if(min(lt,rt)<t){
        hit=3;
        float3 p=ro+min(lt,rt)*rd;
        float ao=.53+.47*smoothstep(.92,1.19,length(p*float3(1,1.21,1.21)));
        c=earShade(lt<rt?lp:rp,lt<rt?ln:rn,ao,lt<rt?-1:1,rd);
    }else if(t<100){
        float3 p=ro+t*rd;
        float3 normal=world(n);
        float f=pow(1-saturate(normal.z),3.2);
        float ao=1-.216*gauss((float2(abs(p.x),p.y)-float2(.59,.64))/float2(.29,.21))*saturate(1.2-abs(p.z)*1.8);
        float2 v=float2(p.x/.837,(p.y+.035)/.589);
        float border=length(float2(v.x*(1+.147*v.y),v.y));
        if(background==-2){
            hit=1;
            if(p.z>0 && border<1.047){
                hit=abs(border-1)<.046?5:2;
                if(length((float2(abs(p.x),p.y)-float2(.345*HatTint091.w,0))/(float2(.146,.15)*ShirtTint091.w))<1)hit=4;
            }
        }else{
            [branch]if(p.z<=0 || border>.995){
                coverage=1-transparency*(.31+.17*normal.z)*(p.z<=0?1:smoothstep(.998,1.124,border));
                [branch]if(shell==1||shell==4)c=crystal(p,rd,normal,bodyColor.rgb,f,bodyClarity,ao,0,0);
                else c=ceramic(bodyColor.rgb,normal,shell,f,ao,false);
                [branch]if(p.z<-.52&&abs(p.x)<.35&&abs(p.y+.042)<.19)c=rearPrint(p,normal,c);
            }
            [branch]if(p.z>0 && border<1.16)c=face(p,n,c,border,f);
        }
    }
    float nearest=min(t,min(lt,rt));
    [branch]if(dressed091()&&nearest<100&&background!=-2){
        float3 p=world(ro+nearest*rd);
        float3 normal=nearest==t?world(n):normalize(p);
        c*=1-.29*fabricShadow(p,normal);
    }
    float4 result=nearest>=100?backdrop:float4(c,1)*coverage+backdrop*(1-coverage);
    [branch]if(dressed091() && all(abs(map-.5)<.5)){
        float4 layer=0;
        float meshZ=1;
#if defined(MIU_FILM) || defined(MIU_STAGE)
        if(reflectionView){
            layer=reflectionColor.SampleLevel(clothSampler,map,0);
            meshZ=reflectionZ.SampleLevel(clothSampler,map,0);
        }else
#endif
        {
            layer=wardrobeColor.SampleLevel(clothSampler,map,0);
            uint mx,my;
            wardrobeZ.GetDimensions(mx,my);
            int3 pixel=int3(map*float2(mx,my),0);
            meshZ=wardrobeZ.Load(pixel);
            if(background==-2)layer=wardrobeColor.Load(pixel);
            else if((Extras091.x>=8||Extras091.y>=8||Tailor091.y==9)&&layer.a>.001)
                layer.rgb*=contact091(pixel.xy,meshZ,mx);
        }
        float headZ=(min(min(lt,rt),t)-3)*ray.z;
        // Cast the near edge of wool and brocade onto the exposed ceramic shell.
        if(!reflectionView && nearest<100 && background!=-2 && (Extras091.x>=8 || Extras091.y>=8 || Tailor091.y==9) && (layer.a<.98 || 3-6*meshZ<=headZ)){
            uint mx,my;
            wardrobeZ.GetDimensions(mx,my);
            result.rgb*=contact091(map*float2(mx,my),.5-headZ/6,mx);
        }
        if(layer.a>.0001&&3-6*meshZ>headZ){
            if(background==-2)hit=round(layer.r*255);
            result=layer+result*(1-layer.a);
        }
    }
    if(background==-2)return float4(hit/255,0,0,1);
    if(screen.y>.08){
        float4 fx=sparks(screen-motion091());
        result=fx+result*(1-fx.a);
    }
    return result;
}
float4 scene(float2 uv){
    float2 screen=(uv-.5*float2(width,height)+float2(0,offsetY))*float2(1,-1)*2.431/(min(width,height)*zoom);
    float3 bg=float3(0,0,0);
    float alpha=background<0?0:1;
    if(background>=0){
        float3 lightBack=lerp(float3(.896,.939,.999),float3(.736,.836,.982),saturate(.49+.17*screen.x+.18*screen.y));
        float3 darkBack=lerp(float3(.119,.185,.29),float3(.424,.54,.718),saturate(.42-.41*screen.y-.072*screen.x));
        bg=lerp(lightBack,darkBack,background);
        bg+=float3(.075,.089,.111)*gauss((screen+.08)*.76);
        bg-=.035*(1-background)*smoothstep(.54,1.55,length(screen));
        float bounce=band(.26*screen.x*screen.x+.31*screen.x+screen.y-.77,.18);
        bg+=(1-background)*float3(.038,.03,.025)*bounce;
        bg+=float3(.095,.021,.008)*background*gauss((screen+float2(.92,.29))*1.32);
        bg+=float3(.016,.061,.072)*background*gauss((screen-float2(.94,-.52))*1.48);
    }
    float2 fit=framing091();
    float floorY=Wear091.z>0?(Tailor091.y==6?1.62:1.565):1.486;
    if(Extras091.y==8)floorY=1.69;
    float baseline=any(Wear091.zw>0)||Extras091.y>0?fit.y-floorY*fit.x:-1.013;
    float2 ground=screen-float2(motion091().x-.085*light[0].x*light[0].w,baseline);
    float spread=clamp(1+shift.y*.95,.73,1.48)*shadeSize;
    ground.y/=max(.28,(.28+1.2*shadeSoft)*(.84+light[1].w*.25));
    float shadow=.53*gauss(ground/(float2(.49,.044)*spread))+(shadowLevel>1?.205:0)*gauss(ground/(float2(.75,.097)*shadeSize));
    if(Extras091.y>=8)shadow=.27*gauss(ground/(float2(.47,.081)*spread))+.15*gauss(ground/(float2(.71,.178)*shadeSize));
    shadow*=saturate(1.1-shift.y*1.65)*(.86+.14*light[0].w);
    shadow=shadowLevel>0?saturate(shadow*shadePower*1.25):0;
    bg=lerp(bg,float3(.039,.105,.215),shadow);
    bg+=float3(.024,.085,.138)*gauss(float2(ground.x/.54,(ground.y+.111)/.094))*(.61+background*.39);
    float3 caustic=0;
    if((shell==1||shell==4)&&shadowLevel>1){
        float focus=(shellIor-1)*shellDepth*.015;
        float dx=abs(ground.x)-.64-focus;
        float dy=ground.y-.006*breath+.035*shift.y+.18*dx*dx;
        float3 split=float3(-1,0,1)*bodyDispersion*focus*.19;
        float3 streak=exp2(-pow(abs((dy+.19*dx+split)/(.009+.035*shellRough)),2));
        streak+=.23*band(dy+.095*dx-.019,.008+.027*shellRough);
        caustic=float3(.048,.102,.15)*gauss(float2(dx/.156,dy/.055))*streak*(1-shellRough)*bodyClarity*light[0].w;
    }
    if(background<0){alpha=shadow;bg=float3(.039,.105,.215);}
    if(background<0){
        float falloff=(1-smoothstep(.915,1.19,abs(screen.x)))*(1-smoothstep(1.065,1.19,abs(screen.y)));
        alpha*=falloff;
        caustic*=falloff;
    }
    float weight=saturate(max(caustic.x,max(caustic.y,caustic.z)));
    float4 backdrop=float4(linearize(bg)*alpha+caustic,alpha+(1-alpha)*weight);
    return actor(screen,float3(0,0,-1),backdrop);
}
float4 PS(float4 pos:SV_Position):SV_Target{
    float4 c=0;
    const float2 x4[4]={float2(-.375,-.125),float2(.125,-.375),float2(.375,.125),float2(-.125,.375)};
    const float2 x8[8]={float2(1,-3),float2(-1,3),float2(5,1),float2(-3,-5),
                        float2(-5,5),float2(-7,-1),float2(3,7),float2(7,-7)};
    [loop]for(int i=0;i<(int)samples;i++){
        float2 delta=x4[i&3];
        if(samples==2)delta=x4[i*2];
        if(samples==8)delta=x8[i]*.0625;
        if(samples==16){
            delta+=x4[i>>2]*.5;
            delta=frac(delta+.5)-.5;
        }else if(jitter>0 && reuseHistory>.5){
            // Opposite pairs share a phase and stay centred at the pixel even on thin highlights.
            int phase=((int)jitter-1+(i&1))&3;
            delta+=x4[phase]*(i<2?.08:-.08);
        }
        c+=scene(background==-2?pick:pos.xy+(samples==1?0:delta));
    }
    c/=samples;
    if(background!=-2)c.rgb=encode(c.rgb/max(c.a,.00001))*c.a;
    float grain=frac(52.982*frac(dot(pos.xy,float2(.06711056,.00583715))))-.5;
    if(background!=-2)c.rgb+=grain*c.a/255;
    return saturate(c);
}



