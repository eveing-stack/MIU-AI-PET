// Reject history outside the current neighbourhood. Work on premultiplied foreground and alpha together.
Texture2D<float4> current : register(t4);
Texture2D<float4> previous : register(t5);
float4 resolve(float4 pos:SV_Position):SV_Target {
    int3 p=int3(pos.xy,0);
    int3 dx=int3(1,0,0),dy=int3(0,1,0);
    float4 c=current.Load(p),h=previous.Load(p);
    float4 left=current.Load(p-dx),right=current.Load(p+dx);
    float4 top=current.Load(p-dy),bottom=current.Load(p+dy);
    float4 lo=min(c,min(min(left,right),min(top,bottom)));
    float4 hi=max(c,max(max(left,right),max(top,bottom)));
    float4 diff=abs(h-c);
    float change=max(max(diff.r,diff.g),max(diff.b,diff.a));
    // Limit reuse to stable high-contrast edges. Moving speculars must not drag the prior pose.
    float4 span=hi-lo;
    float contrast=max(max(span.r,span.g),max(span.b,span.a));
    float reuse=.41*smoothstep(.02,.16,contrast)*(1-smoothstep(.009,.065,change));
    float4 mixed=lerp(c,clamp(h,lo,hi),reuse);
    return float4(min(mixed.rgb,mixed.a),mixed.a);
}
