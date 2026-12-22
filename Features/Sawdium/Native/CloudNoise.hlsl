cbuffer CameraConstants : register(b0)
{
    float4 cloudTime : packoffset(c13);
    float4 rendererColor : packoffset(c122);
};

cbuffer DrawConstants : register(b1)
{
    float4 axisX : packoffset(c0);
    float4 axisY : packoffset(c1);
    float4 translation : packoffset(c3);
};

cbuffer MaterialConstants : register(b2)
{
    float4 tint : packoffset(c1);
};

#if CLOUD_FIXED
#if CLOUD_SMALL
static const int2 latticeOrigin = int2(-128, -32);
static const int2 latticeSize = int2(1024, 128);
#else
static const int2 latticeOrigin = int2(-128, -128);
static const int2 latticeSize = int2(1024, 1024);
#endif
#else
cbuffer LatticeConstants : register(b3)
{
    int2 latticeOrigin;
    int2 latticeSize;
};
#endif

Texture2D<float4> latticeA : register(t0);
Texture2D<float4> latticeB : register(t1);
#if CLOUD_WINNERS
Texture2D<float4> latticeWinners : register(t2);
#endif

struct CloudVertex
{
    float4 position : SV_Position;
    float4 uv : TEXCOORD0;
    float4 color : TEXCOORD1;
};

CloudVertex CloudVertexMain(uint vertex : SV_VertexID)
{
    CloudVertex result;
    float2 uv = float2((vertex << 1) & 2, vertex & 2);
    result.position = float4(uv.x * 2 - 1, 1 - uv.y * 2, 0, 1);
    result.uv = float4(uv, 0, 0);
    result.color = 1;
    return result;
}

float2 GradientDirection(float2 cell)
{
    float2 signCell = cell >= 0 ? 1.0 : -1.0;
    precise float2 p = frac(cell * (signCell * (1.0 / 289.0))) * (signCell * 289.0);
    precise float x = mad(p.x, 34.0, 1.0) * p.x;
    float sx = x >= 0 ? 1.0 : -1.0;
    x = mad(sx * 289.0, frac(x * (sx * (1.0 / 289.0))), p.y);
    x = mad(x, 34.0, 1.0) * x;
    sx = x >= 0 ? 1.0 : -1.0;
    x = frac(x * (sx * (1.0 / 289.0))) * (sx * 289.0);
    x = frac(x * (1.0 / 41.0));
    float g = mad(x, 2.0, -1.0);
    return normalize(float2(g - floor(mad(x, 2.0, -0.5)), abs(g) - 0.5));
}

float2 CellSeed(float2 cell)
{
    return frac(sin(float2(dot(cell, float2(47.63, 89.98)), dot(cell, float2(15.27, 99.41)))));
}

float2 CellOffset(float2 seed, float angle)
{
    float2 phase = seed * angle;
    return float2(sin(phase.x), cos(phase.y));
}

struct LatticeOutput
{
    float4 directionsAndFirst : SV_Target0;
    float4 secondAndThird : SV_Target1;
};

LatticeOutput LatticeMain(CloudVertex input)
{
    float2 cell = (float2)((int2)input.position.xy + latticeOrigin);
    float2 seed = CellSeed(cell);
    LatticeOutput row;
    row.directionsAndFirst = float4(GradientDirection(cell), CellOffset(seed, 2.33));
    row.secondAndThird = float4(CellOffset(seed, 2.0), CellOffset(seed, 3.51));
    return row;
}

float2 ReadGradient(int2 cell, bool useCache)
{
#if CLOUD_CACHE
    if (useCache) return latticeA.Load(int3(cell - latticeOrigin, 0)).xy;
#endif
    return GradientDirection(cell);
}

float Gradient(float2 location, bool useCache)
{
    int2 cell = (int2)floor(location);
    float2 f = frac(location);
    float d00 = dot(ReadGradient(cell, useCache), f);
    float d01 = dot(ReadGradient(cell + int2(0, 1), useCache), f - float2(0, 1));
    float d10 = dot(ReadGradient(cell + int2(1, 0), useCache), f - float2(1, 0));
    float d11 = dot(ReadGradient(cell + 1, useCache), f - 1);
    precise float2 cubic = f * (f * f);
    float2 weight = cubic * mad(f, mad(f, 6.0, -15.0), 10.0);
    return lerp(lerp(d00, d01, weight.y), lerp(d10, d11, weight.y), weight.x) + 0.5;
}

float2 ReadOffset(int2 cell, int style, float angle, bool useCache)
{
#if CLOUD_CACHE
    if (useCache)
    {
        int2 xy = cell - latticeOrigin;
        if (style == 0) return latticeA.Load(int3(xy, 0)).zw;
        float4 offsets = latticeB.Load(int3(xy, 0));
        return style == 1 ? offsets.xy : offsets.zw;
    }
#endif
    return CellOffset(CellSeed(cell), angle);
}

float Voronoi(float2 location, int style, float angle, bool useCache)
{
    int2 cell = (int2)floor(location);
    float2 f = frac(location);
    float closest = 64.0;
#if CLOUD_WINNERS
    const int origin = -16;
    const int width = 128;
#if CLOUD_SMALL
    const int height = 32;
#else
    const int height = 128;
#endif
    const int bins = 4;
    [branch] if (useCache && all(cell >= origin) && all(cell < origin + int2(width, height)))
    {
        int2 bin = (cell - origin) * bins + (int2)(f * bins);
        bin.y += style * 2 * height * bins;
        float4 xCandidates = latticeWinners.Load(int3(bin, 0));
        [branch] if (xCandidates.w > -10.0)
        {
            float4 yCandidates = latticeWinners.Load(int3(bin + int2(0, height * bins), 0));
            precise float4 dx = (xCandidates - f.x) + 0.5;
            precise float4 dy = (yCandidates - f.y) + 0.5;
            float2 d0 = float2(dx.x, dy.x);
            float2 d1 = float2(dx.y, dy.y);
            float2 d2 = float2(dx.z, dy.z);
            float2 d3 = float2(dx.w, dy.w);
            return sqrt(min(min(dot(d0, d0), dot(d1, d1)), min(dot(d2, d2), dot(d3, d3))));
        }
    }
#endif
    [unroll]
    for (int y = -1; y <= 1; ++y)
        [unroll]
        for (int x = -1; x <= 1; ++x)
        {
            int2 neighbor = int2(x, y);
            float2 sampleOffset = mad(ReadOffset(cell + neighbor, style, angle, useCache), 0.5, neighbor);
            precise float2 delta = (sampleOffset - f) + 0.5;
            closest = min(closest, dot(delta, delta));
        }
    return sqrt(closest);
}

float Shape(float2 pa, float2 pb, float2 pc, float2 pd, float2 pe, float2 pf, bool useCache)
{
    float va = Voronoi(pa, 0, 2.33, useCache);
    float vb = Voronoi(pb, 1, 2.0, useCache);
    float vc = Voronoi(pc, 2, 3.51, useCache);
    float ga = Gradient(pd, useCache);
    float gb = Gradient(pe, useCache);
    float gc = Gradient(pf, useCache);
    return saturate(mad(gb, gc, mad(va, vb, ga * vc)));
}

float4 CloudMain(CloudVertex input) : SV_Target
{
#if CLOUD_OPAQUE_RIGHT
    [branch] if (tint.w >= 2 && input.position.x >= tint.w)
        discard;
#endif
    float2 uv = input.uv.xy;
    float2 scale = float2(length(axisX.xyz), length(axisY.xyz));
    float2 a = mad(cloudTime.xx, float2(0.05, 0), translation.xy * 0.01);
    float2 b = mad(cloudTime.xx, float2(0.03, 0), translation.xy * 0.004);
    float2 c = mad(cloudTime.xx, float2(0.015, 0), translation.xy * 0.0015);
    precise float2 pa = (mad(a, 0.9, uv) * scale) * 6.5;
    precise float2 pb = ((uv + a) * scale) * 5.0;
    precise float2 pc = ((uv + b) * scale) * 6.56;
    precise float2 pd = (mad(b, 0.9, uv) * scale) * 4.94;
    precise float2 pe = (mad(c, 0.9, uv) * scale) * 8.43;
    precise float2 pf = ((uv + c) * scale) * 7.68;
    float alpha;
#if CLOUD_CACHE
    float2 low = min(min(min(pa, pb), min(pc, pd)), min(pe, pf));
    float2 high = max(max(max(pa, pb), max(pc, pd)), max(pe, pf));
    [branch] if (all(low >= latticeOrigin + 1) && all(high < latticeOrigin + latticeSize - 1))
        alpha = Shape(pa, pb, pc, pd, pe, pf, true);
    else
#endif
        alpha = Shape(pa, pb, pc, pd, pe, pf, false);
    float4 v = input.color * rendererColor;
    return float4(v.rgb * tint.rgb, alpha * v.a);
}
