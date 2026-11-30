Shader "ScaryParty/Sky/Procedural Cartoon"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.06,0.08,0.20,1)
        _Middle ("Middle", Color) = (0.19,0.14,0.32,1)
        _Horizon ("Horizon", Color) = (0.55,0.32,0.43,1)
        _Cloud ("Cloud", Color) = (0.22,0.18,0.32,1)
        _Moon ("Moon", Color) = (0.86,0.84,1,1)
        _MoonDir ("Moon Direction", Vector) = (0.65,0.52,0.55,0)
        _MoonSize ("Moon angular radius", Range(0.01,0.2)) = 0.065
        _CloudCoverage ("Cloud Coverage", Range(0,1)) = 0.55
        _CloudSpeed ("Cloud Speed", Range(0,0.1)) = 0.008
        _Stars ("Stars", Range(0,1)) = 0.7
        _Night ("Night Amount", Range(0,1)) = 1
        _SkyTime ("Sky Time", Float) = 0
        _CloudEdge ("Cloud Edge", Range(0,1)) = 0.16
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Top, _Middle, _Horizon, _Cloud, _Moon, _MoonDir;
            float _MoonSize, _CloudCoverage, _CloudSpeed, _Stars, _Night, _SkyTime, _CloudEdge;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.direction = v.positionOS.xyz;
                return o;
            }
            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031,0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x+p.y)*p.x);
            }
            float Noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3.0-2.0*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }
            float CloudNoise(float2 p)
            {
                return Noise(p)*0.76 + Noise(p*2.03+19.7)*0.24;
            }
            float StarHash(float3 p)
            {
                p=frac(p*0.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float3 CloudLayer(float3 col, float2 p, float fade, float threshold, float3 tint)
            {
                float n=CloudNoise(p);
                float aa=max(fwidth(n),0.004);
                float mask=smoothstep(threshold-aa,threshold+aa,n)*fade;
                float band=smoothstep(threshold+0.085-aa,threshold+0.085+aa,n);
                float rim=smoothstep(threshold+0.025-aa,threshold+0.025+aa,n);
                float3 body=lerp(tint*0.82,tint*1.12,band);
                body=lerp(body*(1.0-_CloudEdge),body,rim);
                return lerp(col,body,mask);
            }
            half4 Frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d=normalize(i.direction);
                float h=saturate(d.y);
                float3 col=lerp(_Horizon.rgb,_Middle.rgb,smoothstep(0,0.36,h));
                col=lerp(col,_Top.rgb,smoothstep(0.28,0.95,h));
                col=lerp(_Horizon.rgb*0.55,col,smoothstep(-0.35,0.025,d.y));
                // Sparse, seam-free stars on a 3D directional grid; no texture or per-star objects.
                float3 sp=d*105.0;
                float3 cell=floor(sp);
                float sd=length(frac(sp)-0.5);
                float starAA=clamp(fwidth(sd),0.025,0.3);
                float star=(1.0-smoothstep(0.13,0.13+starAA,sd))*step(0.985,StarHash(cell));
                col+=star*_Stars*_Night*smoothstep(0.08,0.32,h)*float3(0.75,0.82,1.0);
                // Chord distance produces an angular disc without UV seams.
                float md=length(d-normalize(_MoonDir.xyz));
                float ma=max(fwidth(md),0.001);
                float disc=1.0-smoothstep(_MoonSize-ma,_MoonSize+ma,md);
                float glow=1.0-smoothstep(_MoonSize,_MoonSize*2.5,md);
                float visible=_Night*smoothstep(0.0,0.07,d.y);
                col+=_Moon.rgb*glow*0.13*visible;
                col=lerp(col,_Moon.rgb,disc*visible);
                // Planar projection fades out near the horizon, avoiding division artifacts.
                float2 p=d.xz/max(d.y+0.20,0.18);
                float fade=smoothstep(0.015,0.16,d.y)*(1.0-smoothstep(0.78,1.0,d.y));
                float coverage=saturate(_CloudCoverage);
                float threshold=lerp(0.88,0.32,coverage);
                float t=_SkyTime*_CloudSpeed;
                col=CloudLayer(col,p*2.2+float2(t*0.45,t*0.13)+7.1,fade*0.58*step(0.001,coverage),threshold+0.06,_Cloud.rgb*0.88);
                col=CloudLayer(col,p*3.3+float2(t,t*0.24),fade*step(0.001,coverage),threshold,_Cloud.rgb);
                return half4(max(col,0.0),1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
