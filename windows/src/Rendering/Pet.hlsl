// MIU, a small floating ceramic robot. All lighting is computed in object space.
cbuffer Pose : register(b0) {
    float size, time, yaw, pitch;
    float lean, altitude, stretch, blink;
    float smile, wide, wink, scowl;
    float blush, voice, thinking, sleep;
    float ear, joy, gazeX, gazeY;
    float affection, celebration, scanning, listening;
    float sadness, surprise, asymmetry, greeting;
#ifdef MIU_STAGE
    float sceneWidth,sceneHeight,seconds,night;
    float pointerX,pointerY;
#elif defined(MIU_FILM)
    float screenW,screenH,seconds,night;
    float azimuth,elevation,distanceToPet,scale;
    float2 framing;
    float dawn,powerOn;
    float3 spark;
    float sparkle;
    float awake,finish,fadeOut,landing;
#endif
}

static const float3 ice=float3(.065,.68,1);

static const float3 white=float3(1,1,1);
float2 rotate(float2 v,float a){
    float s,c;sincos(a,s,c);
    return float2(v.x*c-v.y*s,v.x*s+v.y*c);
}
float3 toLocal(float3 p){
    p.xy=rotate(p.xy,lean);
    p.xz=rotate(p.xz,yaw);
    p.yz=rotate(p.yz,pitch);
    return p;
}
float3 toWorld(float3 p){
    p.yz=rotate(p.yz,-pitch);
    p.xz=rotate(p.xz,-yaw);
    p.xy=rotate(p.xy,-lean);
    return p;
}
float gaussian(float2 v){return exp2(-dot(v,v));}
float lineGlow(float d,float spread){return exp2(-abs(d)*spread);}
#ifdef MIU_FILM
// The fireball is a shared moving key light for the water, peaks and ceramic.
float3 fireball(){
    float u=saturate((seconds-17.16)/1.39);
    float2 head=float2(1.348,1.176)-float2(2.54,1.619)*u*(.95+.10*u);
    float intensity=smoothstep(.0,.24,u)*(1-smoothstep(.725,1,u));
    return float3(head,intensity*(.664+.336*lineGlow(u-.598,8)));
}
static const float3 ember=float3(1,.584,.278);
#endif
float softbox(float3 r,float3 axis,float width,float height){
    float3 u=normalize(cross(axis,float3(0,1,0)));
    float3 v=cross(u,axis);
    float2 h=abs(float2(dot(u,r),dot(v,r)))/float2(width,height);
    return smoothstep(.6,.92,dot(axis,r))*(1-smoothstep(.72,1.23,length(h*h)));
}
// A broad key, a narrow strip and a second clear coat above the ceramic.
float microfacet(float3 n,float3 light,float roughness){
    float3 h=normalize(light+float3(0,0,1));
    float a=roughness*roughness;
    float nh=saturate(dot(n,h));
    float d=a/max(.0001,1-nh*nh*(1-a));
    return d*d*saturate(dot(n,light));
}
float3 porcelain(float3 n,float3 r,float fresnel){
    float nl=saturate(.5+.5*dot(n,float3(-.42,.85,.32)));
    float3 c=lerp(float3(.225,.323,.57),float3(.955,.958,.981),nl*nl);
    float3 key=normalize(float3(-.38,.86,.55));
    c+=float3(.117,.113,.105)*microfacet(n,key,.24);
    c+=float3(.058,.102,.157)*microfacet(n,normalize(float3(.83,.16,.44)),.29);
    c+=float3(.095,.087,.125)*softbox(r,normalize(float3(.65,.60,.44)),.047,.52);
    c+=float3(.117,.058,.14)*pow(saturate(dot(n,normalize(float3(-.78,-.62,-.07)))),9);
    c+=float3(.014,.049,.073)*pow(saturate(dot(n,normalize(float3(.78,-.22,.6)))),8);
    c+=float3(.125,.18,.29)*smoothstep(.2,.95,-n.x);
    c+=float3(-.18,.23,.52)*pow(saturate(dot(n,normalize(float3(.66,-.88,.13)))),3);
    c+=float3(.095,.065,.06)*pow(saturate(dot(n,normalize(float3(-.92,.24,.3)))),5);
    c+=float3(.155,.17,.21)*softbox(r,normalize(float3(-.65,.63,-.18)),.55,.24);
    c+=float3(.14,.19,.32)*softbox(r,normalize(float3(.8,.36,-.2)),.38,.59);
    c+=float3(.15,.18,.28)*smoothstep(.65,1,r.y);
    c=lerp(c,lerp(white,float3(.37,.96,1),saturate(n.x-n.y)),fresnel);
#ifdef MIU_FILM
    float3 edge=lerp(float3(.32,.63,1),float3(1,.67,.461),dawn);
    float3 strip=normalize(float3(-1.32+.5*seconds,.48,-.64));
    float3 pearly=c*lerp(float3(.024,.041,.087),float3(.89,.92,.995),powerOn);
    pearly+=edge*softbox(r,strip,.146,.74)*(.68-.36*powerOn);
    pearly+=float3(.67,.72,.948)*(.19+.52*(1-powerOn))*lineGlow(dot(r,strip)-.88,142);
    pearly+=edge*fresnel*(.36-.26*powerOn);
    pearly+=float3(.29,.166,.078)*sparkle*pow(saturate(dot(r,normalize(spark))),12);
    pearly+=float3(.145,.073,.036)*dawn*saturate(-n.x);
    pearly*=1-night*float3(.483,.417,.244);
    pearly+=night*float3(.382,.488,.818)*fresnel;
    pearly+=night*float3(.226,.129,.108)*pow(saturate(dot(n,normalize(float3(-.72,.48,-.36)))),3);
    float3 star=fireball();
    float2 light=star.xy-framing;
    float3 from=normalize(float3(light.x,light.y,-.586));
    from.xz=rotate(from.xz,-azimuth);
    float lit=saturate(dot(n,from));
    pearly+=star.z*ember*(.386*lit+.58*lit*fresnel+.663*pow(saturate(dot(r,from)),15));
    float sunrise=smoothstep(21.74,22.25,seconds)*(1-smoothstep(22.25,23.18,seconds));
    pearly+=float3(.677,.329,.13)*sunrise*(.32+.69*fresnel)*saturate(dot(n,float3(-.69,-.62,-.34)));
    c=lerp(pearly,c,landing);
#endif
    return c;
}
// Tapered ears, narrower at the tips. The local tilt is different on each side.
float3 earLocal(float3 p,float side,float twitch){
    p.x=p.x*side-.46;p.y-=.40;p.z+=.10;
    p.xy=rotate(p.xy,.49+ear+twitch+side*asymmetry);
    return p;
}
float earDist(float3 p){
    float w=clamp(.286-.35*p.y,.12,.32);
    return (length(float3(p.x/w,(p.y-.075)/.397,p.z/(w*.78)))-1)*min(w*.64,.158);
}
float3 earNormal(float3 p){
    float2 d=float2(.001,0);
    return normalize(float3(earDist(p+d.xyy),earDist(p+d.yxy),earDist(p+d.yyx))-earDist(p));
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
float3 eyeLight(float2 p,float side){
    p-=float2(.305*side+gazeX*.078,gazeY*.068);
    p=rotate(p,-side*scowl*.39);
    float lid=blink*(1-sleep)*(side>0?1-wink:1);
    float eyeWide=saturate(wide+(side>0?.39:-.38)*saturate(-scowl*1.56));
    float w=lerp(.145,.063,eyeWide);
    float arc=(smile*.102*(1-eyeWide)*lid-.026*sleep);
    // Closest point on a finite parabola, including its round end caps.
    float k=arc/(w*w);
    float nearX=min(abs(p.x),w);
    [unroll]for(int i=0;i<3;i++){
        float dy=arc*.47-k*nearX*nearX-p.y;
        float slope=-2*k*nearX;
        nearX=clamp(nearX-(nearX-abs(p.x)+dy*slope)/max(.25,1+slope*slope-2*k*dy),0,w);
    }
    float nearY=arc*.47-k*nearX*nearX;
    float thickness=lerp(.012,.039,lid)*(1-.34*smoothstep(.34,1,nearX/w));
    float dist=length(float2(abs(p.x)-nearX,p.y-nearY))-thickness;
    float open=smoothstep(.24,.625,eyeWide);
    float2 oval=float2(.088-.011*eyeWide,.016+.11*eyeWide*lid)*(1+.11*surprise);
    dist=lerp(dist,(length(p/oval)-1)*min(oval.x,oval.y),open);
    float mood=max(affection,celebration);
    if(mood>.003){
        float2 q=p/float2(1,max(.16,lid));
        float heart=heartSdf(q/.235)*.235;
        float star=starSdf(rotate(q,side*.14*sin(time*5))/float2(.16,.18))*.10;
        dist=lerp(dist,lerp(heart,star,celebration),mood);
    }
    // Resolve the emissive silhouette analytically. Its antialiased boundary tracks physical pixels,
    // independently of the much broader glow reflected inside the dark glass.
    float px=2.0/size;
    float coverage=1-smoothstep(-.62*px,.62*px,dist);
    float rim=1-smoothstep(-.6*px,.6*px,dist-.0045);
    float outside=max(0,dist);
    float3 glow=float3(.006,.152,.94)*.46*lineGlow(outside,24)
               +ice*.34*lineGlow(outside,89)
               +float3(.02,.115,.54)*.39*gaussian(p/float2(.19,.15));
    float3 core=lerp(float3(.57,.938,1),white,smoothstep(-.048,.015,p.y));
    float2 lens=p/oval;
    float3 iris=lerp(float3(.076,.594,1),float3(.57,.941,1),smoothstep(-1,.68,lens.y));
    iris+=float3(.27,.093,.026)*gaussian((lens-float2(-.12,.35))/float2(.8,.65));
    iris+=.32*(1-smoothstep(.158,.18,length((lens-float2(-.28,.42))*float2(.9,1.36))));
    iris+=.20*(1-smoothstep(.056,.078,length((lens-float2(.07,.28))*float2(.9,1.36))));
    core=lerp(core,iris,open);
    float3 edgeColor=float3(.05,.81,1);
    float heat=saturate(scowl);
    glow=lerp(glow,float3(.895,.14,.026)*.8*lineGlow(outside,19)+float3(.23,.024,0)*gaussian(p/.19),heat);
    core=lerp(core,float3(1,.805,.46),heat);
    edgeColor=lerp(edgeColor,float3(1,.362,.068),heat);
    glow=lerp(glow,float3(.96,.03,.31)*.79*lineGlow(outside,19)+float3(.19,.019,.09)*gaussian(p/.17),affection);
    core=lerp(core,lerp(float3(1,.316,.556),float3(1,.79,.88),smoothstep(-.104,.103,p.y)),affection);
    edgeColor=lerp(edgeColor,float3(1,.244,.524),affection);
    glow=lerp(glow,float3(.96,.405,.034)*.84*lineGlow(outside,19)+float3(.24,.11,0)*gaussian(p/.19),celebration);
    core=lerp(core,float3(1,.957,.717),celebration);
    edgeColor=lerp(edgeColor,float3(1,.70,.099),celebration);
    float3 light=lerp(lerp(glow,edgeColor,rim),core,coverage);
    if(sadness>.01&&side>0){
        float phase=frac(time*.71);
        float2 drop=p-float2(.092,-.086-.16*phase*phase);
        light+=ice*sadness*gaussian(drop/float2(.018,.027))*sin(phase*3.14159);
    }
    float2 cheeks=p-float2(side*.055,-.166);
    light+=float3(.96,.35,.57)*blush*(.69+joy*.09*sin(time*4))*gaussian(cheeks/float2(.11,.05));
    float marks=abs(frac((cheeks.x-cheeks.y*.42)*29+.5)-.5);
    light+=float3(1,.68,.74)*blush*.6*(1-smoothstep(.065,.16,marks))*(1-smoothstep(.95,1,length(cheeks/float2(.048,.021))));
    return light*lerp(white,float3(.175,.466,.85),sleep);
}
float3 display(float3 p,float3 r,float f){
    float2 uv=p.xy+float2(0,.142);
    float3 c=float3(.005,.018,.051)+float3(.06,.10,.19)*smoothstep(-.19,-.52,uv.y);
    c+=float3(.04,.086,.18)*f;
    float3 eyes=eyeLight(uv,1)+eyeLight(uv,-1);
#ifdef MIU_FILM
    eyes*=awake;
#endif
    c+=eyes;
    float bar=round(uv.x/.046);
    float a=voice*(.4+.6*sin(10*time+bar*1.7));
    float2 loc=abs(uv-float2(bar*.046,-.242));
    float glow=length(float2(loc.x,max(0,loc.y-abs(a)*.037)));
    c+=ice*saturate(voice+thinking*(.56+.44*cos(bar-time*6)))*lineGlow(max(0,glow-.01),110)*step(abs(bar),2.5);
    c+=float3(.31,.39,.50)*softbox(r,normalize(float3(.46,.86,.28)),.58,.18);
    c+=float3(.12,.19,.26)*softbox(r,normalize(float3(-.91,.3,.22)),.19,.59);
    c+=float3(.20,.245,.32)*pow(saturate(dot(r,normalize(float3(.36,.73,.47)))),7);
    c+=.039*smoothstep(.1,.12,r.y)*saturate(r.y);
    // Dark glass, with a soft reflected strip and a separate highlight from the outer shell.
    c+=float3(.14,.195,.27)*softbox(r,normalize(float3(-.65,.695,-.18)),.045,.39);
    c+=float3(.04,.055,.092)*softbox(r,normalize(float3(.84,-.28,-.39)),.31,.15);
    c+=float3(.085,.134,.24)*microfacet(normalize(float3(uv.x,uv.y*1.36,.575)),
        normalize(float3(.63+.11*sin(time*.69),.82,.34)),.105);
    c+=ice*.26*scanning*lineGlow(uv.y-.30*sin(time*3.5),72);
    c+=float3(.138,.147,.26)*listening*gaussian(float2(uv.x/.49,(uv.y+.33)/.18))*(.68+.31*sin(time*6));
#ifdef MIU_FILM
    float3 strip=normalize(float3(-.92+seconds*.648,.86,.31));
    float3 gloss=float3(.376,.579,.947)*softbox(r,strip,.057,.58)*(1-powerOn);
    gloss+=float3(.72,.42,.16)*sparkle*pow(saturate(dot(r,normalize(spark))),97);
    if(seconds>14.18&&seconds<21.8){
        float sweep=(seconds-14.68)/1.76;
        float2 proj=float2(uv.x+.061*sin(r.x*1.61),uv.y-.19*uv.x+.086*uv.x*uv.x);
        float2 pos=proj-float2(.743-1.408*sweep,.128-.178*sweep);
        float2 ray=rotate(pos,-.125);
        float tip=1.31*gaussian(pos/.012)+.379*gaussian(pos/.063)+.131*gaussian(pos/.195);
        tip+=.32*lineGlow(pos.x,487)*lineGlow(pos.y,47)+.51*lineGlow(pos.y,432)*lineGlow(pos.x,19);
        float tail=lineGlow(ray.y,213)*exp2(-max(0,ray.x)*7)*smoothstep(-.009,.007,ray.x);
        float energy=smoothstep(0,.257,sweep)*(1-smoothstep(.679,1.12,sweep));
        gloss+=float3(1,.823,.642)*energy*(tip+.797*tail);
        gloss+=night*float3(.141,.15,.372)*lineGlow(r.y-.426+.513*r.x+.102*sin(time),4);
        float3 star=fireball();
        float2 path=rotate(proj-float2(.287*star.x,.091+.139*star.y),-.186);
        float stroke=lineGlow(path.y,124)*exp2(-4*abs(path.x))*smoothstep(-.016,.027,path.x);
        gloss+=star.z*ember*(.579*stroke+1.33*gaussian(path/.029)+.23*gaussian(path/.162));
    }
    c=lerp(eyes+(c-eyes)*(.094+.906*powerOn)+gloss,c,landing);
#endif
    return c;
}
float4 sparks(float2 uv){
    // Each glint drifts up independently and fades before touching the image edge.
    float4 fx=0;
    float energy=saturate(celebration+greeting*.82+surprise*.62);
    if(energy>.005 && uv.y>.08 && abs(uv.x)>.63){
        float phase=frac(time*1.14+(uv.x<0?.4:0));
        float2 pos=float2(.876+.021*sin(phase*6.28),.278+.48*phase);
        float2 d=float2(abs(uv.x),uv.y)-pos;
        float pulse=sin(phase*3.14159);
        float star=starSdf(d/(.045+.044*pulse));
        float a=saturate(.22*gaussian(d/.069)+1-smoothstep(-.16,.16,star))*pulse*energy;
        fx=float4(lerp(float3(.64,.86,1),float3(1,.764,.22),celebration),1)*a;
    }
    if(sleep>.015 && uv.x>-.25 && uv.x<.65 && uv.y>.57){
        // Four little breaths, one beat apart. Draw vector strokes before the supersample resolve.
        [unroll]for(int i=0;i<4;i++){
            float phase=frac(time*.234+i*.25+.115);
            float s=.032+.058*phase;
            float2 center=float2(-.171+.74*phase+.017*sin(phase*6.2832),
                                 .638+.216*phase+.032*sin(phase*3.14159));
            float2 p=rotate((uv-center)/s,-.159-.12*sin(phase*6.28+time*.55));
            float2 d=abs(p);
            float horizontal=length(float2(max(0,d.x-.82),d.y-.88));
            float diagonal=length(p-float2(.82,.88)*clamp(dot(p,float2(.82,.88))/1.4468,-1,1));
            float z=min(horizontal,diagonal);
            float aa=1.1/(size*s);
            float opacity=smoothstep(.0,.075,phase)*(1-smoothstep(.86,1,phase))
                         *smoothstep(.2+.60*phase,.38+.61*phase,sleep);
            float a=(1-smoothstep(.18-aa,.18+aa,z))*opacity;
            float3 tint=lerp(float3(.223,.526,.99),float3(.538,.841,1),saturate(.54+p.y*.47));
            fx=fx*(1-a)+float4(tint,1)*a;
        }
    }
    return fx;
}
float4 trace(float2 uv,float3 rayDir){
#if defined(MIU_STAGE) || defined(MIU_FILM)
    float4 shadow=0;
#else
    float2 sh=uv-float2(0,-.907);
    float4 shadow=float4(.05,.1,.24,1)*(.32*gaussian(sh/float2(.296-altitude*.5,.031)));
#endif
    if(uv.y>0)shadow=sparks(uv);
#ifdef MIU_FILM
    if(dot(uv,uv)>1.66)return shadow;
#else
    if(dot(uv,uv)>1.24)return shadow;
#endif
    uv.y-=altitude;
    uv*=float2(stretch,1/stretch);
    float3 origin=toLocal(float3(uv,0)-1.48*rayDir);
    float3 dir=toLocal(rayDir);
    float3 radii=float3(.834,.692,.696);
    float3 center=float3(0,-.076,0);
    float3 o=(origin-center)/radii,d=dir/radii;
    float A=dot(d,d),B=dot(d,o),C=dot(o,o)-1;
    float h=B*B-A*C;
    float t=h>=0?(-B-sqrt(max(h,0)))/A:4;
    float3 color=0;
    if(t<3){
        float3 p=origin+t*dir;
        float3 n=normalize((p-center)/(radii*radii));
        float2 q=(p.xy+float2(0,.14))/float2(.69,.485);
        q.x*=1+.094*q.y;
        float radius=length(q);
        float3 bevel=normalize(float3(q.x,q.y*1.3,0)+.0001);
        float3 normal=normalize(n+bevel*(.31*lineGlow(radius-1,65)-.18*lineGlow(radius-1.054,42)));
        float3 world=toWorld(normal);
        float3 r=reflect(rayDir,world);
        float f=pow(1-saturate(dot(world,-rayDir)),2.35);
        float3 porcelainColor=porcelain(world,r,f);
        porcelainColor*=1-.16*gaussian((abs(p.xy)-float2(.5,.405))/float2(.21,.12))*step(.1,p.y);
        float3 plate=display(p,r,f);
#ifdef MIU_STAGE
        // The curved glass and the ceramic shell catch the same lights as the deck.
        float3 rim=lerp(float3(1,.64,.35),float3(.76,.35,1),night);
        float warm=saturate(-world.x*.85+world.y*.35);
        porcelainColor*=1-night*float3(.097,.071,.022);
        porcelainColor+=rim*warm*warm*.13+ice*.095*saturate(-world.y);
        float edge=smoothstep(.57,.91,radius);
        float arc=r.y-.38+.26*r.x*r.x;
        plate+=edge*(.15*rim*warm+.137*ice*lineGlow(arc,23)+.057*ice*lineGlow(arc+.05,62));
#endif
        float band=saturate((radius-.82)*5.1);
        plate+=band*band*(float3(.016,.052,.097)+float3(.04,.112,.17)*saturate(-q.y));
        float seal=radius-1.099;
        float panel=smoothstep(.21,.91,abs(q.x));
        porcelainColor+=panel*(-.127*lineGlow(seal,218)+.074*lineGlow(seal-.012,206));
        porcelainColor+=.098*ice*lineGlow(radius-1.061,21);
        porcelainColor-=float3(.069,.046,.026)*gaussian((abs(p.xy)-float2(.48,.414))/float2(.153,.094))*step(.1,p.y);
        float3 trim=lerp(float3(.021,.061,.157),float3(.10,.365,.76),.5+.5*r.y);
        float edgeSweep=pow(saturate(dot(normalize(q+.00001),float2(cos(time*2.6),sin(time*2.6)))),12);
        trim+=ice*(.74+.26*sin(time*2.3)+edgeSweep*(.3+thinking))*lineGlow(radius-1.028,134);
        trim+=float3(.73,.82,.96)*lineGlow(radius-1.008,170);
        trim+=white*.48*lineGlow(radius-1.045,130);
#ifdef MIU_FILM
        float lightSweep=abs(atan2(q.x,q.y))*.31831;
        float sweep=smoothstep(.06,1.48,seconds)*1.18;
        float lit=smoothstep(-.055,.095,sweep-lightSweep);
        trim*=lerp(.038,1,lit);
        trim+=float3(.386,.78,1)*lineGlow(lightSweep-sweep,23)*lineGlow(radius-1.025,36);
#endif
        color=lerp(plate,trim,smoothstep(.992,1.001,radius));
        color=lerp(color,porcelainColor,smoothstep(1.049,1.061,radius));
        color+=ice*.12*lineGlow(radius-1.048,18);
    }
    if(uv.y>.022 && abs(uv.x)>.078){
        float side=uv.x>0?1:-1;
        float beat=fmod(time+(side>0?4.1:0),7.9);
        float twitch=beat<.61?.145*sin(beat*14)*sin(beat*5.15):0;
        twitch+=.061*listening*sin(time*9+side)-.048*affection*cos(time*5+side);
        float3 ro=earLocal(origin,side,twitch);
        float3 rd=earLocal(origin+dir,side,twitch)-ro;
        float z=.56;
        [loop]for(int j=0;j<34 && z<min(t,2.28);j++){
            float3 p=ro+rd*z;
            float dist=earDist(p);
            if(dist<.00055){
                float3 n=earNormal(p);
                n.xy=rotate(n.xy,-.49-ear-twitch-side*asymmetry);n.x*=side;
                n=toWorld(n);
                float3 r=reflect(rayDir,n);
                color=porcelain(n,r,pow(1-saturate(dot(n,-rayDir)),2));
                float inner=length(float2(p.x/(.134-.16*p.y),(p.y-.188)/.193));
                float3 inside=lerp(float3(.10,.41,.91),float3(.58,.73,.98),smoothstep(.05,.38,p.y));
                inside+=float3(.27,.49,.72)*lineGlow(inner-.77,20);
                inside+=float3(.023,.174,.31)*listening*(.61+.39*sin(7*time+side))*lineGlow(inner-.5,5);
                inside+=float3(.252,-.056,-.021)*affection;
                inside-=float3(.096,.13,.15)*lineGlow(inner-.94,16);
#ifdef MIU_FILM
                inside*=.046+.954*smoothstep(.36,1.65,seconds);
#endif
                color=lerp(color,inside,1-smoothstep(.80,.97,inner));
                color*=.71+.29*smoothstep(.02,.32,p.y);
                return float4(saturate(color),1);
            }
            z+=dist;
        }
    }
    return t<3?float4(saturate(color),1):shadow;
}
#if !defined(MIU_STAGE) && !defined(MIU_FILM)
float4 shade(float2 pos){
    float2 uv=(pos*2./size-1)*float2(1,-1);
    float4 c=0;
    [loop]for(int i=0;i<4;i++){
        float2 jitter=rotate(float2(.65,.27),i*1.57079633)/size;
        c+=trace(uv+jitter,float3(0,0,-1))*.25;
    }
    return c;
}
#ifdef PET_DESKTOP
float4 vertex(uint id:SV_VertexID):SV_Position{
    return float4(id==1?3:-1,id==2?-3:1,0,1);
}
float4 pixel(float4 pos:SV_Position):SV_Target{return shade(pos.xy);}
#else
RWTexture2D<float4> image:register(u0);
[numthreads(8,8,1)]
void main(uint3 id:SV_DispatchThreadID){
    if(id.x>=(uint)size || id.y>=(uint)size)return;
    image[id.xy]=shade(id.xy+.5).bgra;
}
#endif
#endif
