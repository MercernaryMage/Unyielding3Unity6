using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public class WaterFoundationCaptureFeature : ScriptableRendererFeature
{
	public const uint FoundationRenderingLayer = 1u << 1;

	const string colorTextureName = "_WaterFoundationColorTexture";
	const string depthTextureName = "_WaterFoundationDepthTexture";
	static readonly int foundationColorTextureId = Shader.PropertyToID(colorTextureName);
	static readonly int foundationDepthTextureId = Shader.PropertyToID(depthTextureName);

	class WaterFoundationCapturePass : ScriptableRenderPass
	{
		class PassData
		{
			public RendererListHandle rendererList;
		}

		readonly List<ShaderTagId> shaderTags = new()
		{
			new("UniversalForwardOnly"),
			new("UniversalForward"),
			new("SRPDefaultUnlit"),
			new("LightweightForward")
		};

		readonly Material depthMaterial;

		public WaterFoundationCapturePass(Material depthMaterial)
		{
			this.depthMaterial = depthMaterial;
			renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
		}

		void CreateRendererLists(RenderGraph renderGraph, ContextContainer frameData,
			out RendererListHandle depthList, out RendererListHandle colorList)
		{
			UniversalRenderingData renderingData = frameData.Get<UniversalRenderingData>();
			DrawingSettings drawingSettings = RenderingUtils.CreateDrawingSettings(shaderTags, renderingData,
				frameData.Get<UniversalCameraData>(), frameData.Get<UniversalLightData>(), SortingCriteria.CommonTransparent);
			FilteringSettings filtering = new(RenderQueueRange.transparent, -1, FoundationRenderingLayer);

			// Capture depth and color from the same faces, in the same draw order.
			drawingSettings.overrideMaterial = depthMaterial;
			drawingSettings.overrideMaterialPassIndex = 0;
			depthList = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawingSettings, filtering));
			drawingSettings.overrideMaterial = null;
			colorList = renderGraph.CreateRendererList(new RendererListParams(renderingData.cullResults, drawingSettings, filtering));
		}

		public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
		{
			RenderTextureDescriptor descriptor = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;
			descriptor.msaaSamples = 1;
			RenderTextureDescriptor colorDescriptor = descriptor;
			colorDescriptor.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
			colorDescriptor.depthStencilFormat = GraphicsFormat.None;
			RenderTextureDescriptor depthDescriptor = descriptor;
			depthDescriptor.graphicsFormat = GraphicsFormat.None;
			depthDescriptor.depthStencilFormat = GraphicsFormat.D32_SFloat;

			TextureHandle colorTexture = UniversalRenderer.CreateRenderGraphTexture(renderGraph, colorDescriptor,
				colorTextureName, true, FilterMode.Bilinear);
			TextureHandle depthTexture = UniversalRenderer.CreateRenderGraphTexture(renderGraph, depthDescriptor,
				depthTextureName, true, FilterMode.Point);

			CreateRendererLists(renderGraph, frameData, out var depthRendererList, out var colorRendererList);
			using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(
				"Water Foundation Depth",
				out PassData passData))
			{
				passData.rendererList = depthRendererList;
				builder.UseRendererList(depthRendererList);
				builder.SetRenderAttachmentDepth(depthTexture, AccessFlags.Write);
				builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
				{
					context.cmd.DrawRendererList(data.rendererList);
				});
			}

			using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(
				"Water Foundation Color",
				out PassData passData))
			{
				passData.rendererList = colorRendererList;
				builder.UseRendererList(colorRendererList);
				builder.UseAllGlobalTextures(true);
				builder.SetRenderAttachment(colorTexture, 0, AccessFlags.Write);
				builder.SetRenderAttachmentDepth(depthTexture, AccessFlags.Read);
				builder.SetGlobalTextureAfterPass(colorTexture, foundationColorTextureId);
				builder.SetGlobalTextureAfterPass(depthTexture, foundationDepthTextureId);
				builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
				{
					context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.clear, 1, 0);
					context.cmd.DrawRendererList(data.rendererList);
				});
			}
		}
	}

	Material depthMaterial;
	WaterFoundationCapturePass capturePass;
	[SerializeField] Shader depthShader;

	public override void Create()
	{
		Shader captureDepthShader = depthShader != null ? depthShader : Shader.Find("Hidden/Water/FoundationDepth");
		if (capturePass != null && depthMaterial != null && depthMaterial.shader == captureDepthShader) return;

		CoreUtils.Destroy(depthMaterial);
		depthMaterial = captureDepthShader != null ? CoreUtils.CreateEngineMaterial(captureDepthShader) : null;
		capturePass = depthMaterial != null ? new WaterFoundationCapturePass(depthMaterial) : null;
	}

	public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
	{
		if (capturePass == null) return;
		CameraType cameraType = renderingData.cameraData.cameraType;
		if (cameraType == CameraType.Preview || cameraType == CameraType.Reflection) return;

		Camera camera = renderingData.cameraData.camera;
		if (camera.TryGetComponent<WaterPlanarReflectionCamera>(out _) ||
			!WaterFoundationSurface.HasActiveSurface(camera.cullingMask))
		{
			return;
		}

		renderer.EnqueuePass(capturePass);
	}

	protected override void Dispose(bool disposing)
	{
		CoreUtils.Destroy(depthMaterial);
		depthMaterial = null;
		capturePass = null;
	}
}
