cbuffer Frame:register(b1){
    float width,height,time,zoom;
    float yaw,pitch,roll,stretch;
    float2 shift; float leftEar,rightEar;
    float blink,expression; float2 gaze;
    float shell,ears,visor,background;
    float4 bodyColor,earColor,glassColor,eyeColor,ringColor;
    float shellRough,shellCoat,glow,ambient;
    float thickness,ior,dispersion,frost;
    float reflectivity,bloom,pulse,samples;
    float4 light[6];
    float2 pick; float offsetY,reuseHistory;
    float smile,sleeping,thinking,heart;
    float breath,rotation,environmentPower,jitter;
    float shellDepth,shellIor,earDepth,earIor;
    float bodyClarity,bodyDispersion,earDispersion,earRough;
    float4 innerColor,eyeTop;
    float metal,transparency,pulseDepth,shine;
    float shadePower,shadeSoft,shadeSize,quality;
    float wide,wink,scowl,blush;
    float voice,joy,celebration,scanning;
    float listening,sadness,surprise,greeting;
    float shadowLevel,reflectLevel,refractLevel,particleLevel;
    float bloomLevel,facePower,boot,drift;
    float4 Style091, Ears091, Eyes091;
    float4 Wear091, Extras091, Tailor091;
    float4 FrameTint091, CapeTint091, ShirtTint091, HatTint091, TrimTint091, EarTips091;
    float4 Travel091;
}

// The procedural shell and the raster pass share an orthographic framing square.
// Scale around the middle of the silhouette so moving hems and long ears both fit.
bool dressed091(){
    return any(Wear091.yzw>0)||any(Extras091.xy>0);
}
float earLift091(){
    // A socket sewn through the cap sits higher than the bare mount.
    if(Extras091.x<8||Style091.y==3)return 0;
    bool lion=Extras091.x==9;
    if(Style091.y==0)return lion?.184:0;
    if(Style091.y==2)return lion?.303:.232;
    if(Style091.y==1)return lion?.251:.117;
    return lion?.206:.144;
}
float2 framing091(){
    float style=Style091.y,reach=Ears091.x,spread=Ears091.y;
    float top=max(1.05,style==3?.43+1.08*reach:.41+.64*reach);
    if(style==4)top=max(top,.41+(.658-.15*spread)*reach);
    if(style==0)top=max(top,.405+(.645-.104*spread)*reach);
    // The widest points of swept and hinged ears lie well beyond the shell.
    // Keep the fit tied to the chosen shape instead of tracking each tip oscillation.
    float outward=max(0,spread);
    float widthFit=1;
    if(style==4)widthFit=min(1,1.095/(.56+(.678+.14*outward)*reach));
    else if(style==5)widthFit=min(1,1.095/(.75+(.386+.175*outward)*reach));
    else if(style==3)widthFit=min(1,1.095/(.59+(.466+.349*outward)*reach));
    else widthFit=1-(.078*outward+.332*max(0,reach-1))*(style==0?1:.61);
    float lift=earLift091();
    if(lift>0)top=max(top,.408+lift+(style==4?.788:style==0?.713:style==5?.64:.549)*reach);
    if(Extras091.x==6||Extras091.x==5)top=max(top,1.14);
    if(Extras091.x==8)top=max(top,.75*cos(pitch)+.744*sin(pitch)+.298);
    if(Extras091.x==9)top=max(top,1.344);
    bool skirt=any(Wear091.zw>0)||Extras091.y>0;
    if(!skirt&&top<=1.05&&Extras091.x<8&&widthFit>=1)return float2(1,0);
    float bottom=skirt?1.45:.85;
    if(Wear091.z>0)bottom=Tailor091.y==6?1.635:Tailor091.y==4?1.51:1.57;
    if(Extras091.y==8)bottom=max(bottom,1.83);
    if(Extras091.y==9)bottom=max(bottom,1.56);
    float factor=min(widthFit,2.095/(top+bottom));
    if(Extras091.x==3)factor=min(.865,factor);
    if(Extras091.x>=8)factor=min(.816,factor);
    if(Extras091.y==8){
        // At a rear three-quarter angle the scarf ends swing out in projection.
        float2 depth=cos(pitch)*float2(.782,.828)+sin(pitch)*float2(1.335,1.538);
        float2 span=abs(sin(yaw)*depth-cos(yaw)*float2(1.145,.814));
        factor=min(factor,1.098/(max(span.x,span.y)+.238));
    }else if(Extras091.y==9){
        float depth=.847*cos(pitch)+1.414*sin(pitch);
        float extent=.828*abs(cos(yaw))+abs(depth*sin(yaw))+.112;
        factor=min(factor,1.106/extent);
    }
    // Extra clearance on a strong flick. Use the same fit for the shell, seams and hit pass.
    float sway=abs(roll)*.24+abs(shift.x)*.20+abs(shift.y)*.28+max(0,stretch-.017)*.54;
    // Long scarf tips reach beyond the lower left corner on a fast reversal.
    if(Extras091.y==8)sway+=abs(roll)*.25+abs(shift.x)*.08+max(0,-shift.y)*.22+max(0,stretch-.016)*.33;
    if(skirt)factor/=1+.053*max(0,Eyes091.w-1);
    if(skirt||widthFit<1)factor/=1+min(.155,max(0,sway-.04));
    return float2(factor,(.076+.5*(bottom-top))*factor);
}
float2 motion091(){
    return dressed091()?shift*float2(.56,.68/(1+1.5*abs(shift.y))):shift;
}

