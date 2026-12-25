Shader "Metropolis/CanopyShadow"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One One
            BlendOp Max
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _AtlasSun;
            struct InputVertex { float3 centre : POSITION; float3 corner : TEXCOORD0; };
            struct Raster { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float2 shape : TEXCOORD1; };
            Raster Vert(InputVertex v)
            {
                Raster o;
                float h=v.centre.y;
                float r=v.corner.z;
                float2 delta=-_AtlasSun.xz*h/_AtlasSun.y;
                float2 axis=normalize(delta);
                float span=length(delta);
                float2 p=v.centre.xz;
                o.shape=float2(r,h);
                if(r<0.)
                {
                    o.uv=v.corner.xy*(1.-2./r);
                    p+=delta-o.uv*r;
                }
                else
                {
                    float reach=r+.49*span;
                    float2 q=v.corner.xy*float2(reach,r)*1.22;
                    p+=.49*delta+axis*q.x+float2(-axis.y,axis.x)*q.y;
                    o.uv=float2((q.x-.14*span)/(r+.26*span),q.y/r);
                    // Distance from the crown centre back to the trunk in ellipse units.
                    o.shape.y=.63*span/(r+.26*span);
                }
                o.position=float4(p/1536.,.5,1.);
                #if UNITY_UV_STARTS_AT_TOP
                    o.position.y=-o.position.y;
                #endif
                return o;
            }
            half4 Frag(Raster i) : SV_Target
            {
                float r=i.shape.x;
                float d=length(i.uv);
                float edge=d+.055*sin(9.*i.uv.x+3.*i.uv.y)*cos(8.*i.uv.y);
                float shadow=1.-smoothstep(.50,1.15,edge);
                if(r<0.) shadow=saturate(.5+(d-1.)*r*.39)*saturate(i.shape.y*.5);
                else
                {
                    float foot=i.uv.x+i.shape.y;
                    float trunk=(1.-smoothstep(.04,.24,abs(i.uv.y)))*smoothstep(-.11,.04,foot)
                               *(1.-smoothstep(-.65,0.,i.uv.x));
                    float root=1.-smoothstep(.06,.48,length(float2(foot*1.8,i.uv.y)));
                    shadow=max(shadow,max(.61*trunk,.75*root));
                }
                return half4(shadow,0,0,1);
            }
            ENDHLSL
        }
    }
}
