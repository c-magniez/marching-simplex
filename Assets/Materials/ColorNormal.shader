// Wireframe effect inspired from 'Unity Wireframe Shaders' at
// https://github.com/Chaser324/unity-wireframe/blob/master/Packages/unity-wireframe/Runtime/Shaders/Wireframe.cginc

Shader "Custom/ColorNormal"
{
    Properties
    {
        _WireThickness ("Wire Thickness", Range(0, 800)) = 100
        _WireSmoothness ("Wire Smoothness", Range(0, 10)) = 3
        _WireColor ("Wire Color", Color) = (0, 1, 0, 1)
        _MaxTriSize ("Max Triangle Size", Float) = 25.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }

        Pass
        {
            Tags { "LightMode"="ForwardBase" }

            CGPROGRAM
            #pragma target 4.0

            #pragma vertex vert
            #pragma geometry geom
            #pragma fragment frag
            #pragma multi_compile_fwdbase

            #include "UnityCG.cginc"

            float _WireThickness;
            float _WireSmoothness;
            float4 _WireColor;
            float _MaxTriSize;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2g
            {
                float4 vertex : SV_POSITION;
                float4 worldPosition : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            struct g2f
            {
                float4 vertex : SV_POSITION;
                float3 normal : TEXCOORD0;
                float4 dist : TEXCOORD1;
                float maxTriSize : TEXCOORD2;
            };

            // --------------------------------------------------
            // Vertex shader
            // --------------------------------------------------

            v2g vert(appdata v)
            {
                v2g o;

                o.vertex = UnityObjectToClipPos(v.vertex);
                o.worldPosition = mul(unity_ObjectToWorld, v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);

                return o;
            }

            // --------------------------------------------------
            // Geometry shader
            // --------------------------------------------------

            [maxvertexcount(3)]
            void geom(triangle v2g i[3], inout TriangleStream<g2f> stream)
            {
                float2 p0 = i[0].vertex.xy / i[0].vertex.w;
                float2 p1 = i[1].vertex.xy / i[1].vertex.w;
                float2 p2 = i[2].vertex.xy / i[2].vertex.w;

                float2 edge0 = p2 - p1;
                float2 edge1 = p2 - p0;
                float2 edge2 = p1 - p0;

                float4 worldEdge0 = i[0].worldPosition - i[1].worldPosition;
                float4 worldEdge1 = i[1].worldPosition - i[2].worldPosition;
                float4 worldEdge2 = i[0].worldPosition - i[2].worldPosition;

                float area = abs(edge1.x * edge2.y - edge1.y * edge2.x);

                float wireThickness = 800.0 - _WireThickness;

                float maxTriSize = max(
                    length(worldEdge0),
                    max(length(worldEdge1), length(worldEdge2))
                );

                g2f o;

                // Vertex 0
                o.vertex = i[0].vertex;
                o.normal = i[0].normal;
                o.dist.xyz = float3(area / length(edge0), 0, 0)
                           * o.vertex.w * wireThickness;
                o.dist.w = 1.0 / o.vertex.w;
                o.maxTriSize = maxTriSize;
                stream.Append(o);

                // Vertex 1
                o.vertex = i[1].vertex;
                o.normal = i[1].normal;
                o.dist.xyz = float3(0, area / length(edge1), 0)
                           * o.vertex.w * wireThickness;
                o.dist.w = 1.0 / o.vertex.w;
                stream.Append(o);

                // Vertex 2
                o.vertex = i[2].vertex;
                o.normal = i[2].normal;
                o.dist.xyz = float3(0, 0, area / length(edge2))
                           * o.vertex.w * wireThickness;
                o.dist.w = 1.0 / o.vertex.w;
                stream.Append(o);
            }

            // --------------------------------------------------
            // Fragment shader
            // --------------------------------------------------

            fixed4 frag(g2f i) : SV_Target
            {
                float3 normal = normalize(i.normal);
                float3 baseColor = 0.5 + normal * 0.5;

                float minDistanceToEdge =
                    min(i.dist.x, min(i.dist.y, i.dist.z)) * i.dist.w;

                if (minDistanceToEdge > 0.9 || i.maxTriSize > _MaxTriSize)
                {
                    return float4(baseColor, 1.0);
                }

                float t = exp2(
                    -_WireSmoothness *
                    minDistanceToEdge * minDistanceToEdge
                );

                float3 finalColor = lerp(baseColor, _WireColor.rgb, t);

                return float4(finalColor, 1.0);
            }

            ENDCG
        }

        // --------------------------------------------------
        // Shadow caster pass
        // --------------------------------------------------

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster

            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                V2F_SHADOW_CASTER;
            };

            v2f vert(appdata v)
            {
                v2f o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }

            ENDCG
        }
    }
}