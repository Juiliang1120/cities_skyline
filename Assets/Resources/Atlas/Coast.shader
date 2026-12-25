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
            #include "Atmosphere.hlsl"
            TEXTURE2D(_Detail);
            SAMPLER(sampler_Detail);
            TEXTURE2D(_BridgeShade);
            SAMPLER(sampler_BridgeShade);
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
            // World-space filtered noise stays registered across tiles and zoom levels.
            float3 Detail(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_Detail,sampler_Detail,uv/256.).rgb-.5;
            }
            half4 Frag(Raster i) : SV_Target
            {
                float2 p = i.world.xz;
                float dist = distance(_WorldSpaceCameraPos,i.world);
                float h = i.data.x;
                float3 rgb = i.tint;
                float2 rotated = float2(.8*p.x+.6*p.y,.8*p.y-.6*p.x);
                float3 fieldNoise = Detail(rotated*.047);
                float3 grain = Detail(p*.45+fieldNoise.xy);
                if (i.data.y < .5)
                {
                    if (h < 0)
                    {
                        // A broad swell and two wind-driven ripple scales. All
                        // offsets return to the same value at the clock wrap.
                        float2 drift = float2(sin(_WavePhase*.3),cos(_WavePhase*.2));
                        float3 waves = Detail(p*float2(.48,1.8)+fieldNoise.xy+drift);
                        float3 chop = Detail(rotated*float2(2.2,5.4)+waves.xy-drift*1.7);
                        float2 slope = .22*waves.xy+.16*chop.xy+.09*grain.xy;
                        float3 n = normalize(float3(slope.x,1.,slope.y));
                        float3 view = normalize(_WorldSpaceCameraPos-i.world);
                        float fresnel = pow(1.-saturate(dot(n,view)),3.);
                        float shine = pow(saturate(dot(reflect(-view,n),float3(-.58,.77,.26))),68.);
                        float shore = exp(min(0.,h)*.28);
                        rgb = lerp(float3(.095,.205,.26),float3(.285,.43,.435),shore);
                        rgb = lerp(rgb,float3(.71,.8,.84),.13+.55*fresnel);
                        rgb += .12*waves.z+.09*chop.z+.045*grain.z+.045*fieldNoise.z+.39*shine;
                        rgb = lerp(rgb,float3(.73,.77,.68),.44*smoothstep(-.45,0.,h+.14*waves.x));
                    }
                    else
                    {
                        float3 blades = Detail(rotated*3.6+grain.yz);
                        float moisture = fieldNoise.r*.09+grain.g*.06;
                        rgb += float3(.93,.84,.49)*moisture+.07*blades.b;
                        rgb *= 1.+.09*fieldNoise.z+.13*grain.r+.08*blades.r;
                        float contour = abs(frac(h*.1+.5)-.5);
                        rgb *= 1 - _Contours*.36*(1-smoothstep(0.,max(.022,fwidth(h)*.1),contour));
                    }
                    float shade = SAMPLE_TEXTURE2D(_BridgeShade,sampler_BridgeShade,p/2048.+.5).r;
                    rgb *= 1.-.48*shade*step(max(abs(p.x),abs(p.y)),1024.);
                    float d = length(p-_Point.xy);
                    float w = max(.28,fwidth(d));
                    float radius = max(6.,dist*.012);
                    float band = 1-smoothstep(w,2*w,abs(d-radius));
                    rgb = lerp(rgb,float3(1.,.86,.48),_Point.z*max(band,1-smoothstep(w,2*w,d)));
                }
                else if (i.data.y < 1.5)
                {
                    float3 leaves = Detail(p*1.9+i.world.y*float2(.47,-.75));
                    rgb *= 1.+.48*leaves.r+.23*grain.g;
                    rgb += .07*leaves.g;
                }
                rgb = AerialPerspective(rgb,dist);
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = SRGBToLinear(saturate(rgb));
                #endif
                return half4(rgb,1);
            }
            ENDHLSL
        }
    }
}
