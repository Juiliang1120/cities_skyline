Shader "Metropolis/FleetFinish"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Atmosphere.hlsl"
            float4 _Paint;
            struct Attributes
            {
                float3 position : POSITION;
                float3 normal : NORMAL;
                float4 tint : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 tint : COLOR;
            };
            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.world = TransformObjectToWorld(v.position);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.tint = v.tint;
                return o;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                float3 n = normalize(v.normal);
                float3 eye = GetWorldSpaceNormalizeViewDir(v.world);
                float3 sun = _AtlasSun.xyz;
                float sky = smoothstep(-.15,.42,reflect(-eye,n).y);
                float fresnel = pow(1 - saturate(dot(n,eye)),4);
                float shine = _AtlasSun.w*pow(saturate(dot(reflect(-sun,n),eye)),55);
                int kind = (int)round(v.tint.a*255);
                float3 rgb = kind == 1 ? _Paint.rgb : v.tint.rgb;
                float3 lit = rgb*(lerp(.83,.60+.37*saturate(dot(n,sun)),_AtlasSun.w)+.09*n.y);
                if (kind == 1 || kind == 3)
                    lit += .32*shine + (.04+.17*fresnel)*sky;
                if (kind == 2)
                    lit = lerp(rgb*.61,float3(.48,.65,.77),sky*(.36+.48*fresnel))+.22*shine;
                lit *= DayTint()*(1.-.35*ShadeAt(v.world.xz));
                if (kind == 4)
                    lit = lerp(rgb*.68,float3(1,.25,.18),_Paint.a);
                if (kind == 5) lit = rgb;
                lit = AerialPerspective(lit,distance(_WorldSpaceCameraPos,v.world));
                #ifndef UNITY_COLORSPACE_GAMMA
                    lit = SRGBToLinear(saturate(lit));
                #endif
                return half4(lit,1);
            }
            ENDHLSL
        }
    }
}
