using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public class WaterFoundationCaptureFeature : ScriptableRendererFeature {
	public const uint FoundationRenderingLayer = 1u << 1;

	static readonly int foundationColorTextureId = Shader.PropertyToID("_WaterFoundationColorTexture");
	static readonly int foundationDepthTextureId = Shader.PropertyToID("_WaterFoundationDepthTexture");

	class WaterFoundationCapturePass : ScriptableRenderPass {
		class PassData {
			public RendererListHandle rendererList;
		}

		readonly List<ShaderTagId> shaderTags = new() {
			new("UniversalForwardOnly"),
			new("UniversalForward"),
			new("SRPDefaultUnlit"),
			new("LightweightForward")
		};

		readonly Material depthMaterial;

		public WaterFoundationCapturePass(Material depthMaterial) {
			this.depthMaterial = depthMaterial;
			renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
		}

		RendererListHandle CreateRendererList(
			RenderGraph renderGraph,
			ContextContainer frameData,
			Material overrideMaterial) {
			UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
			UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
			UniversalLightData lightData = frameData.Get<UniversalLightData>();
			DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(
				shaderTags,
				renderingData,
				cameraData,
				lightData,
				SortingCriteria.CommonTransparent);
			drawingSettings.overrideMaterial = overrideMaterial;
			drawingSettings.overrideMaterialPassIndex = 0;
			FilteringSettings filteringSettings = new FilteringSettings(
				RenderQueueRange.transparent,
				-1,
				FoundationRenderingLayer);
			RendererListParams rendererListParams = new RendererListParams(
				renderingData.cullResults,
				drawingSettings,
				filteringSettings);
			return renderGraph.CreateRendererList(rendererListParams);
		}

		public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData) {
			UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
			RenderTextureDescriptor colorDescriptor = cameraData.cameraTargetDescriptor;
			colorDescriptor.msaaSamples = 1;
			colorDescriptor.depthBufferBits = 0;
			colorDescriptor.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
			colorDescriptor.depthStencilFormat = GraphicsFormat.None;
			RenderTextureDescriptor depthDescriptor = cameraData.cameraTargetDescriptor;
			depthDescriptor.msaaSamples = 1;
			depthDescriptor.graphicsFormat = GraphicsFormat.None;
			depthDescriptor.depthStencilFormat = GraphicsFormat.D32_SFloat;

			TextureHandle colorTexture = UniversalRenderer.CreateRenderGraphTexture(
				renderGraph,
				colorDescriptor,
				"_WaterFoundationColorTexture",
				true,
				FilterMode.Bilinear
			);
			TextureHandle depthTexture = UniversalRenderer.CreateRenderGraphTexture(
				renderGraph,
				depthDescriptor,
				"_WaterFoundationDepthTexture",
				true,
				FilterMode.Point
			);

			RendererListHandle depthRendererList = CreateRendererList(
				renderGraph,
				frameData,
				depthMaterial
			);
			using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(
				"Water Foundation Depth",
				out PassData passData)) {
				passData.rendererList = depthRendererList;
				builder.UseRendererList(depthRendererList);
				builder.SetRenderAttachmentDepth(depthTexture, AccessFlags.Write);
				builder.SetRenderFunc(static (PassData data, RasterGraphContext context) => {
					context.cmd.DrawRendererList(data.rendererList);
				});
			}

			RendererListHandle colorRendererList = CreateRendererList(
				renderGraph,
				frameData,
				null);
			using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(
				"Water Foundation Color",
				out PassData passData)) {
				passData.rendererList = colorRendererList;
				builder.UseRendererList(colorRendererList);
				builder.UseAllGlobalTextures(true);
				builder.SetRenderAttachment(colorTexture, 0, AccessFlags.Write);
				builder.SetRenderAttachmentDepth(depthTexture, AccessFlags.Read);
				builder.SetGlobalTextureAfterPass(colorTexture, foundationColorTextureId);
				builder.SetGlobalTextureAfterPass(depthTexture, foundationDepthTextureId);
				builder.SetRenderFunc(static (PassData data, RasterGraphContext context) => {
					context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.clear, 1, 0);
					context.cmd.DrawRendererList(data.rendererList);
				});
			}
		}
	}

	Material depthMaterial;
	WaterFoundationCapturePass capturePass;
	[SerializeField] Shader depthShader;

	public override void Create() {
		Shader captureDepthShader = depthShader != null ? depthShader : Shader.Find("Hidden/Water/FoundationDepth");
		if (capturePass != null && depthMaterial != null && depthMaterial.shader == captureDepthShader) return;

		CoreUtils.Destroy(depthMaterial);
		depthMaterial = captureDepthShader != null ? CoreUtils.CreateEngineMaterial(captureDepthShader) : null;
		capturePass = depthMaterial != null ? new WaterFoundationCapturePass(depthMaterial) : null;
	}

	public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData) {
		if (capturePass == null) return;
		if (renderingData.cameraData.camera.GetComponent<WaterPlanarReflectionCamera>() != null) return;

		CameraType cameraType = renderingData.cameraData.cameraType;
		if (cameraType == CameraType.Preview || cameraType == CameraType.Reflection) return;

		renderer.EnqueuePass(capturePass);
	}

	protected override void Dispose(bool disposing) {
		CoreUtils.Destroy(depthMaterial);
		depthMaterial = null;
		capturePass = null;
	}
}
