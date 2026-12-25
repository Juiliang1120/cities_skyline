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
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Atmosphere.hlsl"
            struct VertexInput { float3 position : POSITION; float4 tint : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float4 tint : COLOR; };
            Varyings Vert(VertexInput v)
            {
                Varyings o;
                o.position = TransformObjectToHClip(v.position);
                o.tint = v.tint;
                // Leave translucent construction and selection aids vivid.
                if(v.tint.a>.999)
                    o.tint.rgb=AerialPerspective(o.tint.rgb,distance(_WorldSpaceCameraPos,TransformObjectToWorld(v.position)));
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.tint.rgb = SRGBToLinear(o.tint.rgb);
                #endif
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return i.tint; }
            ENDHLSL
        }
    }
}
