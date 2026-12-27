Shader "Skybox/ABYSS Deep Sea Diagonal"
{
    Properties
    {
        _Upper ("Upper Water", Color) = (0.019608,0.141176,0.196078,1)
        _Deep ("Deep Water", Color) = (0.007843,0.043137,0.066667,1)
        _Light ("Scattered Light", Color) = (0.035294,0.223529,0.305882,1)
        _Entry ("Entry X (0 Left, 1 Right)", Range(0,1)) = 0.72
        _Tilt ("Degrees Left From Vertical", Range(-65,65)) = 35
        _Width ("Beam Width",Range(0.08,1.4)) = 0.53
        _Rays ("Ray Contrast",Range(0,1)) = 0.54
        _Speed ("Drift Speed",Range(0,2)) = 0.15
        _Gain ("Brightness", Range(0,5)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Upper, _Deep, _Light;
                float _Entry, _Tilt, _Width, _Rays, _Speed, _Gain;
            CBUFFER_END
            struct Varyings {float4 positionCS : SV_POSITION; float3 proj : TEXCOORD0;};
            Varyings Vert(float4 vertex : POSITION)
            {
                Varyings o;
                float4 p = TransformObjectToHClip(vertex.xyz);
                o.positionCS = p;
                o.proj = float3(p.x,p.y*_ProjectionParams.x,p.w);
                return o;
            }
            // Top-left origin. Film framing remains stable during a camera pan.
            float3 Water(float x, float depth, float aspect, float timeSec)
            {
                float t = timeSec * _Speed;
                float u = ((x-_Entry)*aspect + depth*tan(_Tilt*0.017453293))/(1.0+0.32*depth);
                float z = u/_Width;
                float beam = exp(-z*z);
                float rays = 0.5 + 0.24*sin(23*u+t) + 0.16*sin(49*u-0.8*t+1.4) + 0.10*sin(91*u+0.55*t);
                float falloff = 1.0-smoothstep(0.01,0.93,depth);
                float scatter = beam * (1.0 + _Rays*(rays-0.58));
                float3 baseWater = lerp(_Deep.rgb,_Upper.rgb,falloff);
                float3 water = baseWater + (_Light.rgb-_Upper.rgb)*scatter*falloff;
                float edge = (x-0.5)*(x-0.5);
                return water * (_Gain*(1.0-0.95*edge));
            }
            float4 Frag(Varyings input) : SV_Target
            {
                float2 ndc = input.proj.xy / input.proj.z;
                float aspect = _ScreenParams.x/_ScreenParams.y;
                return float4(Water(0.5+0.5*ndc.x,0.5-0.5*ndc.y,aspect,_Time.y),1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
