Shader "ABYSS/Beacon Glow"
{
    Properties { _Pulse("Pulse",Float)=0
                 _Gain("Gain",Float)=1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Pulse, _Gain;
            CBUFFER_END
            struct Varyings {float4 pos:SV_POSITION; float2 uv:TEXCOORD0;};
            Varyings Vert(float4 pos:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(pos.xyz);
                o.uv = uv*2-1;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float r2=dot(i.uv,i.uv);
                float core=exp(-260*r2);
                float veil=exp(-7*r2);
                float3 rgb=float3(1,0.012,0.003)*(core*(0.2+2.3*_Pulse)+veil*(0.009+0.22*_Pulse));
                rgb+=float3(0.8,0.25,0.10)*exp(-620*r2)*_Pulse;
                return half4(rgb*_Gain,0);
            }
            ENDHLSL
        }
    }
}
