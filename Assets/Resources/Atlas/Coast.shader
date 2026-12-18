Shader "Metropolis/Coast"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Point;
                float _WavePhase, _Contours;
            CBUFFER_END
            struct InputVertex { float3 pos : POSITION; float4 tint : COLOR; float2 data : TEXCOORD0; };
            struct Raster { float4 clipPos : SV_POSITION; float3 world : TEXCOORD0; float3 tint : COLOR; float2 data : TEXCOORD1; };
            Raster Vert(InputVertex v)
            {
                Raster o;
                o.world = TransformObjectToWorld(v.pos);
                o.clipPos = TransformWorldToHClip(o.world);
                o.tint = v.tint.rgb;
                o.data = v.data;
                return o;
            }
            float Grain(float2 p)
            {
                float3 h = frac(p.xyx * .1031);
                h += dot(h,h.yzx + 33.33);
                return frac((h.x+h.y)*h.z);
            }
            half4 Frag(Raster i) : SV_Target
            {
                float2 p = i.world.xz;
                float dist = distance(_WorldSpaceCameraPos,i.world);
                float h = i.data.x;
                float3 rgb = i.tint;
                if (i.data.y < .5)
                {
                    float t = _WavePhase;
                    float r = sin(dot(p,float2(.18,.6))+t*.9+sin(p.x*.13+t*.3)*1.5)
                            + sin(dot(p,float2(-.32,.84))-t*1.1);
                    float detail = saturate(1-dist/1800.);
                    if (h < 0)
                    {
                        float3 deep = float3(.095,.32,.43);
                        float3 shallow = float3(.33,.75,.72);
                        rgb = lerp(deep,shallow,exp(h*.088));
                        rgb += .023*r*detail + .17*smoothstep(1.82,2.,r)*detail;
                        rgb = lerp(rgb,float3(.87,.96,.89),.68*smoothstep(-1.3,-.2,h+.23*r));
                    }
                    else
                    {
                        rgb += (Grain(floor(p*.65))-.5)*.055*detail;
                        float contour = abs(frac(h*.1+.5)-.5);
                        rgb *= 1 - _Contours*.36*(1-smoothstep(0.,max(.022,fwidth(h)*.1),contour));
                    }
                    float d = length(p-_Point.xy);
                    float w = max(.28,fwidth(d));
                    float radius = max(6.,dist*.012);
                    float band = 1-smoothstep(w,2*w,abs(d-radius));
                    rgb = lerp(rgb,float3(1.,.86,.48),_Point.z*max(band,1-smoothstep(w,2*w,d)));
                }
                rgb = lerp(rgb,float3(.76,.85,.87),smoothstep(550.,3700.,dist));
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = SRGBToLinear(saturate(rgb));
                #endif
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
