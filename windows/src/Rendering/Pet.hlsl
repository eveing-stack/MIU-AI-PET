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

// The film and cabin cameras aim at the same geometry. The scene constants live in b0.
namespace Model {
#include "Cat.hlsl"
}
float4 trace(float2 uv,float3 rayDir,bool reflectionView=false){
    if(dot(uv,uv)>1.69)return 0;
    float4 actor=Model::actor(uv*1.2,rayDir,0,reflectionView);
    actor.rgb=Model::encode(actor.rgb/max(.00001,actor.a))*actor.a;
#ifdef MIU_FILM
    float3 lamp=fireball();
    actor.rgb+=ember*lamp.z*gaussian((uv-lamp.xy)/.69)*actor.a*.24;
#endif
    return actor;
}

