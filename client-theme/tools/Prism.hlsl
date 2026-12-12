sampler2D surface : register(s0);
float4 lens : register(c0);
// A moving prism, in viewport space. Keep samples premultiplied.
float4 main(float2 uv : TEXCOORD) : COLOR {
    float d = (uv.y-lens.y) + .78*(uv.x-lens.x) - lens.z;
    float band = saturate(1-abs(d)*5);
    float power = band*band*lens.w;
    float2 normal = float2(.44,1);
    float2 base = uv - normal*(d*.22*power);
    float2 split = normal*(.0023*power);
    float4 mid = tex2D(surface,base);
    float4 red = tex2D(surface,base+split);
    float4 blue = tex2D(surface,base-split);
    float3 light = float3(.065,.042,.072)*power;
    return float4(min(mid.a,float3(red.r,mid.g,blue.b)+light*mid.a),mid.a);
}
