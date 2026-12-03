#ifndef MARCH_COMMON
#define MARCH_COMMON

static const int numThreads = 8;

struct Triangle
{
    float3 a;
    float3 b;
    float3 c;
};

static const int tetraTriangulation[16][7] =
{
    { -1, -1, -1, -1, -1, -1, -1 }, // 0000 0x0
    { 0, 2, 1, -1, -1, -1, -1 }, // 0001 0x1
    { 0, 3, 4, -1, -1, -1, -1 }, // 0010 0x2
    { 2, 1, 4, 4, 1, 3, -1 }, // 0011 0x3
    { 1, 5, 3, -1, -1, -1, -1 }, // 0100 0x4
    { 0, 2, 5, 0, 5, 3, -1 }, // 0101 0x5
    { 0, 5, 4, 0, 1, 5, -1 }, // 0110 0x6
    { 2, 5, 4, -1, -1, -1, -1 }, // 0111 0x7
    { 2, 4, 5, -1, -1, -1, -1 }, // 1000 0x8
    { 0, 4, 5, 0, 5, 1, -1 }, // 1001 0x9
    { 0, 5, 2, 0, 3, 5, -1 }, // 1010 0xA
    { 1, 3, 5, -1, -1, -1, -1 }, // 1011 0xB
    { 2, 4, 1, 4, 3, 1, -1 }, // 1100 0xC
    { 0, 4, 3, -1, -1, -1, -1 }, // 1101 0xD
    { 0, 1, 2, -1, -1, -1, -1 }, // 1110 0xE
    { -1, -1, -1, -1, -1, -1, -1 }, // 1111 0xF
};

static const int tetraCornerIndexAFromEdge[6] = { 0, 0, 0, 1, 1, 2 };
static const int tetraCornerIndexBFromEdge[6] = { 1, 2, 3, 2, 3, 3 };

Triangle createTriangle(float3 a, float3 b, float3 c)
{
    Triangle tri;
    tri.a = a;
    tri.b = b;
    tri.c = c;
    return tri;
}

int index(int3 coords, int3 dimensions)
{
    return coords.z * dimensions.x * dimensions.y + coords.y * dimensions.x + coords.x;
}

float3 interpolateVertex(float4 a, float4 b, float isoLevel)
{
    float t = (isoLevel - a.w) / (b.w - a.w);
    return lerp(a.xyz, b.xyz, t);
}

#endif