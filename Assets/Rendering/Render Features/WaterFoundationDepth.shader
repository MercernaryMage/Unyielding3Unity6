Shader "Hidden/Water/FoundationDepth" {
	Properties {
		[HideInInspector] _North("North", Float) = 0
		[HideInInspector] _South("South", Float) = 0
		[HideInInspector] _West("West", Float) = 0
		[HideInInspector] _East("East", Float) = 0
	}

	SubShader {
		Tags {
			"RenderPipeline" = "UniversalPipeline"
		}

		Pass {
			Name "FoundationDepth"
			Tags { "LightMode" = "UniversalForward" }

			ColorMask 0
			Cull Off
			ZTest LEqual
			ZWrite On

			HLSLPROGRAM

			#pragma vertex vert
			#pragma fragment frag

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			struct Attributes {
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
			};

			struct Varyings {
				float4 positionHCS : SV_POSITION;
				float3 normalOS : TEXCOORD0;
			};

			CBUFFER_START(UnityPerMaterial)
				float _North;
				float _South;
				float _West;
				float _East;
			CBUFFER_END

			Varyings vert(Attributes IN) {
				Varyings OUT;
				OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
				OUT.normalOS = IN.normalOS;
				return OUT;
			}

			half4 frag(Varyings IN) : SV_Target {
				float3 normalOS = normalize(IN.normalOS);
				float faceEnabled = 0;
				faceEnabled += step(0.5, normalOS.z) * _North;
				faceEnabled += step(0.5, -normalOS.z) * _South;
				faceEnabled += step(0.5, -normalOS.x) * _West;
				faceEnabled += step(0.5, normalOS.x) * _East;
				clip(faceEnabled - 0.5);
				return 0;
			}
			ENDHLSL
		}
	}

	Fallback Off
}
