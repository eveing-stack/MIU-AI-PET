// Opaque fabrics and translucent glass are drawn in the same camera as Cat.hlsl.
// The colour target is linear premultiplied, with a separate readable Z surface.
#include "Cat.hlsl"
cbuffer WardrobeCamera:register(b2){ float4 camera091; }
struct Pin {
    float3 position:POSITION;
    float3 normal:NORMAL;
    float2 tex:TEXCOORD;
    float4 dye:COLOR;
    uint tag:BLENDINDICES;
};
struct Surface {
    float4 screen:SV_POSITION;
    float3 position:POSITION;
    float3 n:NORMAL;
    float2 tex:TEXCOORD;
    float4 dye:COLOR;
    nointerpolation uint tag:BLENDINDICES;
};
// One strand is a tapered, camera-facing strip with ten stations. Its root
// and surface normal come from the same deformed panel as the opaque undercoat.
void fibre(inout Pin v,uint id){
    uint mat=v.tag&127;
    bool curled=mat==20||mat==30;
    float t=(id>>1)/9.0;
    float3 h=frac((v.tex.x+1)*float3(.10783,.13919,.17413));
    h+=dot(h,h.yzx+33.33);
    float3 seed=frac((h.xxy+h.yxx)*h.zyx);
    float3 n=v.normal;
    float3 a=normalize(cross(n,abs(n.z)<.92?float3(0,0,1):float3(0,1,0)));
    float3 b=cross(n,a);
    float angle=6.2831853*seed.y;
    float size=v.tex.y*(.66+.55*seed.x);
    float flyaway=smoothstep(.87,1,seed.x)*seed.z;
    angle+=t*(curled?4.18+3.28*seed.z:1.45*seed.z-.73);
    if(curled)size*=.94+.253*flyaway;
    float3 curl=cos(angle)*a+sin(angle)*b;
    float3 tangent=cross(n,curl);
    float3 drift=sin(47*v.position.zxy+1.68*cos(v.position.yzx*37));
    drift-=n*dot(n,drift);
    float3 tip=n*(t-.08)+(curl*.23+drift*(mat==26?.27:.38))*t;
    if(mat==25){
        float side=sign(v.position.x);
        float above=smoothstep(.2,.8,v.position.y);
        tip.x+=.54*side*above*t;
        tip.y-=(.33+.42*above)*t;
        tip.z+=.09*t;
        // Fine flyaways part over a denser, gently waved undercoat.
        tip+=.075*drift*sin(5.17*t+seed.x)*t+.046*tangent*sin(8.4*t)*t;
        float3 comb=sin(v.position.yzx*91+1.62*cos(v.position.zxy*42));
        tip+=(comb-n*dot(comb,n))*.247*t*t;
        tip+=drift*.189*sin(4.506*t)*t;
        float clump=.505+.245*(comb.x+comb.y);
        tip*=.872+.191*clump+.136*flyaway;
    }
    if(curled){
        float crest=sin(t*(2.41+.7*seed.x));
        tip=n*(1.02*crest-.085+.21*t)+curl*(.57-.19*t)+drift*(.18+.386*t);
        tip+=tangent*.12*sin(8.6*t+seed.z*4);
        n=normalize(n+.156*curl);
    }
    float3 view=local(float3(camera091.xy*camera091.z,1));
    float3 across=cross(view,curled?tangent+.65*cos(t*3.0)*n:n+.29*curl+.18*drift);
    across*=rsqrt(max(1e-6,dot(across,across)));
    float strand=(curled?.00184:.00191)*(1-.46*flyaway);
    strand*=lerp(1.38,.92,saturate(min(width,height)*zoom/660));
    float edge=(id&1)?1:-1;
    v.position+=size*tip+across*edge*strand*(curled?.68+.32*sin(3*t):.092+.983*(1-t*t));
    v.normal=normalize(n+.093*curl+.155*drift+across*edge*(curled?.176:.15));
    v.tex=float2(t,seed.z);
}
Surface tailor(Pin v,uint id:SV_VertexID){
    uint pile=v.tag&127;
    if(pile==20||pile==30){
        // Shallow overlapping locks under the individual curls. Displace the root
        // and its opaque backing together so the rolls survive changes in scale.
        float3 w=46*v.position+1.314*sin(28*v.position.zxy);
        float3 curl=sin(w+1.04*cos(w.zxy));
        float3 grad=cos(w+1.04*cos(w.zxy));
        float mass=(curl.x+curl.y+curl.z)/3;
        v.position+=v.normal*(.018*mass-.008*mass*mass);
        v.normal=normalize(v.normal-(grad-v.normal*dot(grad,v.normal))*(.312-.225*mass));
    }
    if((v.tag&128)!=0)fibre(v,id);
    Surface s;
    float2 fit=framing091();
    float3 p=world(v.position);
    float2 gain=float2(1-stretch*.44,1+stretch)*fit.x;
    float2 origin=(motion091()-float2(0,.076))*fit.x+float2(0,fit.y);
    float2 projected=(origin+gain*(p.xy-p.z*camera091.xy*camera091.z))/(1-p.z*gain*camera091.z/1.2);
    s.screen=camera091.w<0?float4(garmentLight(p),1):float4(projected*.75,.5-p.z/6,1);
    s.position=v.position;
    s.n=world(v.normal);
    s.dye=v.dye;
    s.tag=v.tag;
    s.tex=v.tex;
    return s;
}
float line091(float x,float r,float aa){
    return 1-smoothstep(r-aa,r+aa,abs(frac(x+.5)-.5));
}
float4 weave(Surface s):SV_Target{
    uint part=s.tag>>8;
    uint mat=s.tag&255;
    // A lens must not expose an occluded scarf, rear hat brim or the far temple.
    float2 plane=(s.screen.xy*camera091.w-.5)*float2(2.666667,-2.666667);
    float3 eyeRay=normalize(float3((plane/1.2-camera091.xy)*camera091.z,-1));
    float3 n=normalize(s.n);
    float3 pointInShell;
    float3 incident=local(eyeRay);
    if(s.position.y>-.85 && bodyHit(s.position-3*incident,incident,pointInShell)<2.99995)discard;
    // Cut a bound opening from the same deformed ear surface used by the ray pass.
    float socket=1;
    bool hatFabric=Extras091.x==7||((mat&127)==20||mat==21||(mat&127)==25);
    if(part==9&&Extras091.x>=7&&hatFabric&&s.position.y>.055&&abs(s.position.z+.122)<.78){
        float side=s.position.x<0?-1:1;
        float3 basis=earBasis(s.position-earRoot091(side),side,earAngle091(side));
        socket=earField(basis,side);
        if(socket<.0095)discard;
    }
    if(background==-2)return float4(part/255.,0,0,1);
    n*=dot(eyeRay,n)>0?-1:1;
    float f=pow(1-saturate(-dot(eyeRay,n)),4);
    float3 r=reflect(eyeRay,n);
    float3 c=s.dye.rgb;
    uint pile=mat&127;
    if(pile==20||pile==25||pile==26||pile==30||mat==156){
        bool strand=(mat&128)!=0;
        bool curled=pile==20||pile==30;
        float loft=strand?(curled?sin(3*s.tex.x):s.tex.x):.095;
        float3 p=s.position;
        float3 wool=sin(p.xzy*67+1.87*sin(p.zyx*59));
        float folds=dot(wool,wool.yzx);
        float shade=1-.417*fabricShadow(world(p),n);
        float diffuse=dot(n,light[0].xyz);
        float3 lit=float3(.334,.321,.313)+ambient*float3(.193,.197,.204);
        lit+=light[1].rgb*light[0].w*(.365+.52*diffuse);
        lit+=.257*light[3].rgb*light[2].w*saturate(.32+dot(n,light[2].xyz));
        float3 pigment=linearize(c);
        float variation=.809+.193*loft+.03*folds;
        if(strand)variation*=.949+.124*s.tex.y;
        if(pile==30)variation*=.483+.511*saturate(-dot(eyeRay,n));
        else if(pile==20)variation*=.901+.115*saturate(p.y+.3);
        if(curled){
            float3 tufts=sin(p*float3(53,57,62)+1.32*sin(p.zxy*43));
            float hollows=saturate(.459+.232*(tufts.x+tufts.y+tufts.z));
            variation*=.739+.274*hollows;
            float recess=(1-smoothstep(-.888,-.47,p.y))*saturate(p.z+.317);
            variation*=1-.215*recess;
        }
        float3 silk=sqrt(pigment)*(.068+.283*pow(1-saturate(-dot(n,eyeRay)),2.4))*(.58+.55*loft);
        float3 edgeGlow=.36*light[5].rgb*light[4].w*pow(saturate(dot(n,normalize(float3(light[4].xy,.2)))),4);
        float3 warm=(pigment*(lit*variation+edgeGlow)+silk)*shade;
        if(pile==25){
            float blushBounce=1-smoothstep(.16,.85,loft);
            warm*=float3(1.139,1.139,1.231)*lerp(1,float3(1.024,.938,.935),blushBounce);
        }
        if(curled){
            warm=warm*float3(1.128,1.081,1.125)+float3(.029,.014,.006);
            float3 bounce=pigment*float3(1.035,.936,.919);
            float woolLight=.715+.257*dot(n,light[0].xyz)+.118*saturate(p.y+.1);
            warm=lerp(warm,bounce*woolLight,(strand?.21:.356)*(.736+.246*shade));
        }
        if(pile==25){
            float3 comb=sin(p.zxy*72+1.36*sin(p.yzx*52));
            warm*=.941+.04*dot(comb,comb.yzx)+.051*loft;
        }
        if(pile==26){
            float3 tufts=sin(87*p.zxy+2.54*cos(78*p.yzx));
            float depth=saturate(.54+.192*(tufts.x+tufts.y+tufts.z));
            warm*=float3(1.174,1.102,1.061)*(.86+.231*depth+.075*loft);
        }
        if(pile==28)warm*=float3(.98,.85,.92);
        float alpha=strand?(curled?.502:.612)*(1-.76*smoothstep(.5,1,s.tex.x)):1;
        return float4(warm*alpha,alpha);
    }
    // A flat silk-screen print follows the blue hood's fabric and lighting.
    if(part==8&&mat==12&&Tailor091.z==3&&s.position.z<-.76){
        float2 mark=float2(-s.position.x,s.position.y-.041)/.19;
        float distance=miuDistance(mark);
        float aa=clamp(.56*fwidth(distance),.004,.19);
        c=lerp(c,float3(.949,.965,1),1-smoothstep(-aa,aa,distance));
    }
    if(socket<.047&&Extras091.x==7){
        float welt=1-smoothstep(.03,.036,socket);
        float stitch=band(socket-.025,.0023)*smoothstep(.14,.32,frac(31*(s.position.y+s.position.z+.5*s.position.x)));
        float3 binding=lerp(float3(.41,.21,.112),float3(.777,.529,.301),smoothstep(.009,.018,socket));
        c=lerp(c,lerp(binding,float3(1,.903,.689),stitch),welt);
    }
    float opacity=s.dye.a;
    float2 uv=(part==8&&mat==12&&Tailor091.z==3&&s.position.z<-.4)?s.position.xy:s.tex;
    if(part==9&&mat==21)uv=s.position.xy*1.4/(1.1-.55*s.position.z);
    float2 du=fwidth(uv);
    float ao=.68+.32*smoothstep(.79,1.13,length(s.position*float3(.97,1.21,1.19)));
    ao*=1-.19*saturate((-s.position.y-.77)*4)*band(s.position.y+.889,.232);
    float occlusion=fabricShadow(world(s.position),n);
    // Soft penumbra of the pearl shell across the collar, animated in object space.
    float3 sphere=float3(1,1/.822,1/.824);
    float3 origin=s.position*sphere,dir=normalize(local(light[0].xyz)*sphere);
    float dist=max(0,-dot(origin,dir));
    float shadow=1-smoothstep(.93-.21*dist,1.06+.37*dist,length(origin+dir*dist));
    shadow*=saturate(light[0].w*shadePower*1.62)*saturate(shadowLevel);
    ao*=1-.18*shadow-.12*occlusion;
    float key=1-.67*max(shadow,occlusion);
    if(mat==24){
        float3 paint=ceramic(c,n,shell,f,ao,false);
        float i=clamp(round((uv.x-.5094)/.0252),0,6);
        float d=length(float2(uv.x-.5094-i*.0252,uv.y-.085));
        float aa=clamp(.55*fwidth(d),.0002,.006);
        float3 vent=lerp(float3(.01,.019,.036),float3(.36,.41,.54),smoothstep(.004,.007,d));
        return float4(lerp(vent,paint,smoothstep(.007-aa,.007+aa,d)),1);
    }
    if(mat==0)return float4(ceramic(c,n,shell,f,ao,false),1);
    float3 spec=studio(r,.018)+ibl(r,.18)*.43;
    if(mat==32){
        // Crosswise satin stitches on top of a raised cord. Arc length in
        // uv.x keeps the individual wraps aligned around the tight turns.
        float a=6.2831853*(uv.x*159+uv.y*36);
        float thread=(cos(a)+.36*cos(2*a))*(1-smoothstep(.0019,.0058,du.x));
        float3 tangent=world(ddx(s.position)*ddy(uv.y)-ddy(s.position)*ddx(uv.y));
        tangent*=rsqrt(max(1e-16,dot(tangent,tangent)));
        float3 nl=normalize(n-.213*thread*tangent);
        float scatter=saturate(.43+.57*dot(nl,light[0].xyz));
        float gleam=pow(saturate(dot(nl,normalize(light[0].xyz-eyeRay))),19);
        float3 filament=linearize(c)*(.31+.831*scatter*key+.216*ambient+.127*thread);
        filament+=(.205+.56*c)*gleam*shine+(.034+.17*f)*c+.055*spec*shine;
        return float4(filament*ao,1);
    }
    if(mat==31){
        float3 base=linearize(c);
        float nl=saturate(.42+.58*dot(n,light[0].xyz));
        float silk=pow(saturate(dot(n,normalize(light[0].xyz-eyeRay))),9)*shine;
        float filament=sin(uv.y*865+.7*sin(46*uv.x))*(1-smoothstep(.002,.009,du.y));
        float3 diffuse=base*(.51+.69*nl+.11*filament+.29*ambient);
        return float4((diffuse+(.028+.31*base)*silk+.094*base*f)*ao,1);
    }
    if(mat==27){
        float3 base=linearize(c);
        float3 pupil=base*(.35+.75*ibl(r,.18))+.023*ibl(r,.12)+.117*spec*shine;
        float3 axis=normalize(light[0].xyz-eyeRay);
        pupil+=.58*pow(saturate(dot(n,axis)),56)*shine;
        return float4(pupil*ao,1);
    }
    if(mat==22){
        // Satin aluminium with radial machining marks, sealed under a silk print.
        float rr=length(uv);
        float angle=atan2(uv.y,uv.x+.00001);
        float grain=sin(1657*rr+1.2*sin(15*angle))*(1-smoothstep(.0006,.004,du.x+du.y));
        float sweep=pow(abs(cos(angle-.72)),5)+.41*pow(abs(cos(angle+.95)),9);
        float3 base=linearize(c)*(.655+(.34*sweep+.041*grain)*smoothstep(.026,.136,rr)+.38*uv.y);
        float3 plate=base*(.76+ibl(r,.34)*.45*shine)+.054*spec*shine;
        float distance=miuDistance(uv/.09);
        float aa=clamp(.56*fwidth(distance),.004,.24);
        float3 ink=float3(.024,.048,.103)+.048*ibl(r,.29)*shine;
        return float4(lerp(ink,plate,smoothstep(-aa,aa,distance))*ao,1);
    }
    if(mat==23||mat==29||mat==19){
        float3 gold=linearize(c);
        float3 room=ibl(r,.265)*.59+environment(r)*.32;
        float3 flare=studio(r,.068)+.18*studio(r,.19);
        float3 burnish=gold*(.216+.85*room*shine)+(.088+.52*gold)*flare*shine;
        burnish+=gold*key*(.095+.154*dot(light[0].xyz,n));
        if(mat==29){
            float sweep=pow(saturate(dot(n,normalize(light[0].xyz-eyeRay))),6);
            burnish=burnish*float3(.955,.85,.84)+gold*(.051+.157*sweep);
            burnish+=.142*sweep*float3(1,.692,.441);
            burnish+=.34*pow(saturate(dot(n,normalize(light[0].xyz-eyeRay))),21)*float3(1,.72,.57)*shine;
            if(part==9&&abs(s.position.x)>.75){
                float radius=length(float2(abs(s.position.x)-1.039,s.position.y-.468));
                float under=(1-smoothstep(.106,.296,radius))*(1-smoothstep(.431,.582,s.position.z));
                burnish*=lerp(float3(1.043,1.064,1.046),float3(.425,.352,.258),under);
            }
        }
        if(mat==23||mat==29){
            // The gold picks up the red wool and silk, even as the bell swings.
            float3 neighbor=s.position.y<0?TrimTint091.rgb:HatTint091.rgb;
            float bounce=.1+.79*pow(saturate(dot(r,normalize(world(float3(-.83,-.34,-.6))))),3);
            float3 low=lerp(float3(.915,.591,.48),linearize(neighbor),bounce*.68);
            float3 halfWay=normalize(light[0].xyz-eyeRay);
            float glint=pow(saturate(dot(n,halfWay)),64);
            burnish*=lerp(low,float3(1.06,.986,.928),smoothstep(-.81,.12,r.y));
            burnish+=(.076+.26*gold)*glint*shine*light[0].w+.085*low;
        }
        if(mat==23){
            float2 p=float2(sin(6.2831853*uv.x)*sin(3.14159*uv.y),-cos(3.14159*uv.y));
            burnish=burnish*float3(1.032,.939,.875)*(.89+.192*max(0,r.y))+.047*studio(r,.133)*shine;
            float hole=min(length(p-float2(0,-.283))-.203,
                           max(p.y+.315,abs(p.x+.201*sq(p.y+.217))-.061));
            if(uv.x<.25||uv.x>.75){
                float aa=clamp(.54*fwidth(hole),.002,.044);
                burnish=lerp(float3(.033,.009,.006),burnish,smoothstep(-aa,aa,hole));
                burnish+=band(hole-.022,.014)*float3(.32,.24,.096);
            }
        }else if(mat==19){
            float rib=.5+.5*cos(94.248*uv.y+.37*sin(8.49*uv.x));
            float striae=sin(871*uv.x+2*sin(23*uv.y))*(1-smoothstep(.002,.008,du.x));
            float scatter=saturate(.49+.51*dot(n,light[0].xyz));
            float satin=pow(saturate(dot(n,normalize(light[0].xyz-eyeRay))),11);
            burnish=gold*(.173+.183*key+.051*striae+.852*scatter)*(.683+.342*sqrt(rib));
            burnish+=(.097+.155*gold)*satin*shine+(.061+.09*f)*gold+spec*.043*shine;
            // Recess beneath the second turn of the tapered horn.
            float inner=length(float2(abs(s.position.x)-1.005,s.position.y-.354));
            float occlusion=(1-smoothstep(.053,.161,inner))*(1-smoothstep(.477,.626,s.position.z));
            burnish*=lerp(float3(1,1,1),float3(.308,.182,.09),occlusion);
            burnish+=.076*flare*shine;
            burnish+=gold*(.045+.053*scatter)*room*shine;
            burnish*=lerp(float3(.592,.465,.359),1,smoothstep(.017,.165,inner));
        }
        return float4(burnish*ao,1);
    }
    if(mat==18){
        float3 cut=normalize(cross(ddx(s.position),ddy(s.position)));
        cut=world(cut)*sign(dot(n,world(cut)));
        float3 ray=reflect(eyeRay,cut);
        float3 dye=linearize(c);
        float glint=pow(saturate(dot(ray,light[0].xyz)),27);
        float sparkle=.24+.68*abs(sin(dot(cut,float3(7.1,12.4,14.7))));
        float3 color=dye*dye*(.36+.96*sparkle)+dye*ibl(ray,.14)*.41;
        return float4((color+shine*(.17*studio(ray,.029)+glint))*ao,1);
    }
    if(mat==16){
        float a=uv.x*6.2831853;
        float grain=(.5+.5*sin(uv.y*656.0))*(1-smoothstep(.001,.005,du.y));
        float brushed=pow(abs(cos(a-.73)),5)+.32*pow(abs(cos(a+.86)),9);
        float3 ring=linearize(c)*(.157+.43*brushed+.055*grain);
        return float4((ring+.081*spec*shine)*ao,1);
    }
    if(mat==17)return float4(linearize(c)*(1.04+glow*.65)+.11*spec*shine,1);
    if(mat==2){
        float3 pane=spec*.218+float3(.025,.047,.092)+.295*band(dot(n,float3(.25,.83,.42))-.515,.012);
        float highlight=saturate((spec.r+spec.b)*.5);
        float alpha=opacity+.47*f+.175*highlight*shine;
        alpha=saturate(alpha);
        return float4(lerp(c*c,pane,.63)*alpha,alpha);
    }
    if(mat==14){
        // Pigment below a clear glaze. Keep the reflected softbox small on the tiny fruit.
        float3 base=linearize(c);
        float nl=saturate(dot(n,light[0].xyz)*.64+.44)*key;
        float3 color=base*(.43+.73*nl+ambient*.28)+.15*base*base;
        float3 h=normalize(light[0].xyz-eyeRay+.0001);
        float glint=pow(saturate(dot(h,n)),135);
        color+=shine*((.056+.37*f)*spec+.058*ibl(r,.19)+.84*glint*key);
        return float4(color*ao,1);
    }
    if(mat==1||mat==11){
        float3 metalColor=lerp(linearize(c),1,.074+f*.38);
        float3 roomLight=ibl(r,.125)*.84+environment(r)*.43;
        float3 color=metalColor*(.158+roomLight*shine)+spec*(.71+f)*shine;
        if(mat==11)color+=linearize(c)*smoothstep(.01,.8,n.z)*.58;
        return float4(color*ao,1);
    }
    // One UV unit is 100 mm. Fade individual yarns before they fall below pixel size.
    float footprint=max(du.x,du.y);
    float weft=1-smoothstep(.0024,.009,footprint);
    float yarn=1-smoothstep(.009,.029,footprint);
    float2 loom=uv*float2(94,111)*6.2831853;
    float twill=sin(loom.x+.78*sin(loom.y*.5))*cos(loom.y+.5*sin(loom.x));
    float relief=.044*weft*twill;
    float nap=0;
    if(mat==4||mat==15){
        // Chevron loops with two yarns per column and a separately rounded rib.
        float2 st=uv*float2(22.5,23);
        float g=frac(st.x)-.5;
        float h=st.y-.92*abs(g);
        float strand=.5+.5*cos(6.2831853*(2*g+.168*sin(6.2831853*h)));
        float arc=.5-.5*cos(6.2831853*h);
        relief+=yarn*(.24*(strand-.50)+.145*(arc-.5))+.072*weft*sin(loom.y+7*arc);
        if(mat==15)relief+=.156*cos(106*uv.x)*(1-smoothstep(.014,.041,footprint));
        nap=.29;
    }else if(mat==5||mat==10){
        float2 d=max(.003,du*4.6);
        float2 bars=float2(line091(uv.x*8,.245,d.x),line091(uv.y*8,.245,d.y));
        bars=lerp(bars,.49,smoothstep(.31,.92,du*8));
        if(mat==5)c=lerp(c,float3(1,.961,.949),.395*(bars.x+bars.y));
        else{
            c*=.655+.222*(bars.x+bars.y);
            float thin=line091(uv.x*8,.027,d.x)+line091(uv.y*8,.025,d.y);
            c=lerp(c,float3(.985,.22,.46),.48*saturate(thin)*(1-smoothstep(.03,.071,footprint)));
        }
        relief+=.026*weft*sin(loom.x-loom.y);
    }else if(mat==6){
        float2 a=uv*float2(4,3.5);
        float2 cell=floor(a);
        float2 w=frac(a)-.5;
        float k=frac(sin(dot(cell,float2(127,311)))*521.57);
        w-=.26*sin(k*float2(9,4));
        float size=.038+.113*k;
        float star=1-smoothstep(-.35,clamp(footprint*1.8/size,.22,1.3),starSdf(w/size));
        c=lerp(c,float3(1,.908,.696),star);
        relief+=star*.13*weft*cos(loom.y);
        nap=.49;
    }else if(mat==8){
        float2 lace=frac(uv*float2(13,12)+float2(part==7?.5:0,part==10?.18:0))-.5;
        float radial=length(lace);
        float petal=max(.052-radial,radial-.178-.125*cos(5*atan2(lace.y,lace.x+.00001)));
        float aa=clamp(footprint*6.5,.022,.23);
        float hole=1-smoothstep(-aa,aa,petal);
        if(petal<-.46*aa)discard;
        float embroider=1-smoothstep(.011,.09+aa,abs(petal-.029));
        c*=1-.23*hole-.088*embroider;
        relief+=.19*yarn*embroider+.095*weft*cos(loom.x+loom.y);
        nap=.176;
    }else if(mat==9){
        float net=cos(297*uv.x+115*uv.y)+cos(297*uv.x-115*uv.y);
        float mesh=1-smoothstep(.003,.011,footprint);
        relief+=.031*mesh*net+.018*weft*twill;
        opacity=saturate(opacity*(.88+.082*mesh*net)+.36*f);
        nap=.125;
    }else if(mat==12){
        relief+=.046*yarn*sin(213*uv.x+4*sin(36*uv.y))*cos(179*uv.y);
        nap=.14;
    }else if(mat==3){
        relief=weft*.028*sin(1.16*loom.y+2.9*cos(loom.x))*sin(loom.x+.86*sin(loom.y));
    }else if(mat==28){
        float yarns=uv.y*133+9*uv.x;
        float twist=sin(yarns*6.28318+2.9*sin(uv.x*57));
        float ply=cos(uv.y*93+uv.x*34+1.34*sin(uv.x*18));
        c*=.987+.085*ply;
        relief+=.091*ply;
        relief+=.071*twist*yarn+.146*cos(354*uv.y+82*uv.x+3*sin(73*uv.x))*weft;
        c*=.908+.134*n.z+.043*sin(94*uv.y+34*uv.x);
        relief+=.124*sin(803*uv.y-196*uv.x)*weft;
        nap=.114;
    }else if(mat==21){
        c*=float3(.879,.7,.688);
        float2 damask=uv*float2(5,7);
        float2 scroll=frac(damask)-.5;
        float radius=length(scroll);
        float scallop=.238+.057*cos(5*atan2(scroll.y,scroll.x+.00001));
        float jacquard=band(radius-scallop,.044)+.73*band(radius-.079,.05);
        c=lerp(c,c*float3(1.22,1.45,1.31),jacquard*.46);
        relief+=.065*jacquard+.091*weft*twill;
        nap=.086;
    }else if(mat==13)nap=1;
    else if(mat==7){
        relief=.058*weft*sin(.9*loom.y+.4*sin(loom.x))+.012*yarn*sin(247*uv.y+.48*sin(76*uv.x));
        c*=.925+.075*saturate(-dot(n,eyeRay));
    }

    // Build the tangent in the deformed surface. Warp follows the actual fabric.
    float3 dx=world(ddx(s.position)),dy=world(ddy(s.position));
    float3 t0=dx*ddy(uv.y)-dy*ddx(uv.y);
    float3 u=t0*rsqrt(max(dot(t0,t0),1e-20));
    float3 v=cross(n,u);
    float3 fiberN=normalize(n-.41*(ddx(relief)*normalize(dx+1e-8)+ddy(relief)*normalize(dy+1e-8)));
    float3 diffuseLight=irradiance(fiberN)*.151+ambient*float3(.37,.427,.544)+.037;
    float gloss=0,rim=0;
    float3 reflection=0;
    [unroll]for(int i=0;i<3;i++){
        float4 l=light[2*i],t=light[2*i+1];
        if(i==0)l.w*=key;
        float lambert=saturate((dot(fiberN,l.xyz)+.42*t.w)/(1+.42*t.w));
        diffuseLight+=l.w*t.rgb*lambert*(i==0?.87:(i==1?.69:.37));
        float3 h=normalize(l.xyz-eyeRay+.0001);
        float nh=saturate(dot(h,fiberN));
        gloss+=l.w*pow(nh,mat==3?78:39);
        rim+=l.w*pow(saturate(dot(normalize(float3(l.xy,l.z*.2)),fiberN)),6);
        if(mat==7||mat==9||mat==21){
            float spread=.154+t.w*.245;
            float anisotropy=exp(-sq(dot(u,h)/spread)-sq(dot(v,h)/(.54+t.w*.28)));
            reflection+=t.rgb*l.w*(anisotropy*nh*lambert);
        }
    }
    float3 diffuseTerm=linearize(c)*(1+relief)*diffuseLight;
    float3 sheen=(.019+f*.224)*(.21+c)*(.38+.62*shine);
    if(mat==21){
        sheen+=.22*c*reflection*shine+c*(.04*gloss+.124*f)+.014*spec*shine;
    }else if(mat==7||mat==9){
        sheen+=(.41+.54*c)*reflection*shine*(mat==7?1.12:.44)+c*(.08*gloss+.30*f)+.048*spec*shine;
    }else if(mat==3)sheen+=.24*gloss+.105*spec*shine;
    else sheen+=.013*gloss;
    float fuzz=pow(saturate(1+dot(n,eyeRay)),1.75);
    sheen+=nap*(.11+c)*(.072+.59*fuzz)*(.27+diffuseLight);
    diffuseTerm*=1-.29*nap;
    if(mat==21)sheen*=.66;
    if(mat==28){
        // The key light skims across the yarn at the surface of each plait.
        float napLight=saturate(.53+.47*dot(light[0].xyz,v));
        float fiber=pow(saturate(1-sq(dot(u,normalize(light[0].xyz-eyeRay)))),4);
        sheen=sheen*.73+linearize(c)*(.226*napLight*fiber+.083*fuzz);
        diffuseTerm*=.968+.061*napLight;
    }
    float3 color=diffuseTerm+.67*sheen+(.013+.178*f)*rim*float3(.92,.79,1);
    return float4(color*ao*opacity,opacity);
}
