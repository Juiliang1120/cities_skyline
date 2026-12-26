Shader "Metropolis/Road"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite On
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Atmosphere.hlsl"
            struct VertexInput { float3 position : POSITION; float4 tint : COLOR; float3 data : TEXCOORD0; };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 tint : COLOR;
                float3 world : TEXCOORD0;
                float3 data : TEXCOORD1;
            };
            Varyings Vert(VertexInput v)
            {
                Varyings o;
                o.world=TransformObjectToWorld(v.position);
                o.position=TransformWorldToHClip(o.world);
                o.tint=v.tint;
                o.data=v.data;
                return o;
            }

            float3 RoadColour(float3 rgb,float3 world,float3 data)
            {
                int kind=(int)round(data.x);
                if(kind==0) return rgb;
                float dist=distance(_WorldSpaceCameraPos,world);
                if(kind==5) return AerialPerspective(Leaves(rgb,world,data.yz),dist);

                float2 p=world.xz;
                float shade=ShadeAt(p);
                if(kind==7) return AerialPerspective(rgb*DayTint()*(1.-.35*shade),dist);

                // Both winding orders occur on curved ribbons and cut junctions.
                float3 n=cross(ddx(world),ddy(world));
                n*=rsqrt(max(1.e-16,dot(n,n)));
                if(n.y<0.) n=-n;
                // Thin curb triangles include the step up from the road.
                if(kind==2) n=normalize(lerp(float3(0.,1.,0.),n,.12));
                float3 light=Sunlight(n,shade);
                if(kind==1)
                {
                    // Aggregate and wear are registered in metres across every seam.
                    float3 wear=Detail(p*.29);
                    float3 grit=Detail(p*12.);
                    float3 eye=normalize(_WorldSpaceCameraPos-world);
                    float sheen=pow(saturate(dot(reflect(-eye,n),_AtlasSun.xyz)),14.);
                    rgb*=.93+.13*wear.r+.19*grit.z+.085*Detail(p*2.4).y;
                    rgb+=.082*sheen*_AtlasSun.w*(1.-shade);
                }
                else if(kind==2)
                {
                    float3 stone=Detail(p*4.);
                    // Filter slab joints to subpixel coverage at planning distances.
                    float2 slab=p/1.25;
                    float2 span=max(fwidth(slab),float2(.001,.001));
                    float2 joint=1.-smoothstep(float2(0.,0.),span+.018,abs(frac(slab+.5)-.5));
                    float2 coverage=joint*saturate(.025/span);
                    rgb*=.91+.085*stone.r+.045*Detail(p*.45).b-.16*max(coverage.x,coverage.y);
                }
                else if(kind==3) rgb*=.88+.19*Detail(p*3.).g;
                else if(kind==4) light=lerp(light,float3(1.,1.,1.),.10+.19*(1.-_AtlasSun.w));
                // Soft sky fill keeps the street hierarchy readable in moonlight.
                float night=1.-_AtlasSun.w;
                if(kind==1 || kind==2) light+=float3(.145,.133,.099)*night;
                return AerialPerspective(rgb*light,dist);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 rgb=saturate(RoadColour(i.tint.rgb,i.world,i.data));
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb=SRGBToLinear(rgb);
                #endif
                return half4(rgb,i.tint.a);
            }
            ENDHLSL
        }
    }
}
