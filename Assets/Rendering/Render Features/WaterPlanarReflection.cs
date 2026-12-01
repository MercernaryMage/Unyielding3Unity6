using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class WaterPlanarReflection : MonoBehaviour
{
	const float clipPlaneOffset = 0.025f;
	const float renderScale = 0.5f;
	const int maximumTextureSize = 1024;
	const int minimumTextureSize = 64;

	static readonly int reflectionAvailableId = Shader.PropertyToID("_WaterPlanarReflectionAvailable");
	static readonly int reflectionRenderingId = Shader.PropertyToID("_WaterPlanarReflectionRendering");
	static readonly int reflectionTextureId = Shader.PropertyToID("_WaterPlanarReflectionTexture");
	static readonly int reflectionTextureTexelSizeId = Shader.PropertyToID("_WaterPlanarReflectionTexture_TexelSize");
	static readonly int reflectionViewProjectionId = Shader.PropertyToID("_WaterPlanarReflectionVP");
	static readonly string[] excludedLayerNames = { "Water", "UI" };

	Camera sourceCamera;
	Camera reflectionCamera;
	RenderTexture reflectionTexture;
	UniversalRenderPipeline.SingleCameraRequest renderRequest;
	float waterHeight;
	int waterSurfaceCount;

	internal static WaterPlanarReflection RegisterSurface(Renderer waterRenderer)
	{
		if (waterRenderer == null) return null;

		Camera mainCamera = Camera.main;
		if (mainCamera == null) return null;

		if (!mainCamera.TryGetComponent(out WaterPlanarReflection reflection))
			reflection = mainCamera.gameObject.AddComponent<WaterPlanarReflection>();

		if (reflection.waterSurfaceCount++ == 0)
		{
			reflection.waterHeight = waterRenderer.bounds.center.y;
		}
		return reflection;
	}

	internal void UnregisterSurface()
	{
		waterSurfaceCount--;
		if (waterSurfaceCount == 0)
		{
			ReleaseReflectionTexture();
		}
	}

	void Awake()
	{
		sourceCamera = GetComponent<Camera>();
		renderRequest = new UniversalRenderPipeline.SingleCameraRequest();
	}

	void OnEnable()
	{
		RenderPipelineManager.beginCameraRendering += BeginCameraRendering;
	}

	void OnDisable()
	{
		RenderPipelineManager.beginCameraRendering -= BeginCameraRendering;
		ReleaseReflectionTexture();
		if (reflectionCamera != null)
		{
			CoreUtils.Destroy(reflectionCamera.gameObject);
			reflectionCamera = null;
		}
	}

	void BeginCameraRendering(ScriptableRenderContext context, Camera camera)
	{
		if (waterSurfaceCount == 0 || camera != sourceCamera || !sourceCamera.isActiveAndEnabled) return;

		if (WaterRenderVisibility.NeedsPlanarReflection(camera))
		{
			EnsureReflectionCamera();
			if (EnsureReflectionTexture())
			{
				ConfigureReflectionCamera();
				RenderReflection();
				return;
			}
		}

		Shader.SetGlobalFloat(reflectionAvailableId, 0);
	}

	void EnsureReflectionCamera()
	{
		if (reflectionCamera != null) return;

		GameObject reflectionObject = new("Water Planar Reflection Camera");
		reflectionObject.hideFlags = HideFlags.HideAndDontSave;
		reflectionObject.AddComponent<WaterPlanarReflectionCamera>();
		reflectionCamera = reflectionObject.AddComponent<Camera>();
		reflectionCamera.enabled = false;

		UniversalAdditionalCameraData cameraData = reflectionObject.AddComponent<UniversalAdditionalCameraData>();
		cameraData.renderPostProcessing = false;
		cameraData.renderShadows = false;
		cameraData.requiresColorOption = CameraOverrideOption.Off;
		cameraData.requiresDepthOption = CameraOverrideOption.Off;
	}

	static int ReflectionTextureSize(int pixels)
	{
		return Mathf.Clamp(Mathf.RoundToInt(pixels * renderScale), minimumTextureSize, maximumTextureSize);
	}

	bool EnsureReflectionTexture()
	{
		int width = ReflectionTextureSize(sourceCamera.pixelWidth);
		int height = ReflectionTextureSize(sourceCamera.pixelHeight);
		RenderTextureFormat format = sourceCamera.allowHDR && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
			? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;

		if (reflectionTexture == null || reflectionTexture.width != width ||
			reflectionTexture.height != height || reflectionTexture.format != format)
		{
			ReleaseReflectionTexture();
			reflectionTexture = new RenderTexture(width, height, 16, format)
			{
				name = "Water Planar Reflection",
				filterMode = FilterMode.Bilinear,
				useMipMap = false,
				autoGenerateMips = false,
				wrapMode = TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
		}

		return reflectionTexture.IsCreated() || reflectionTexture.Create();
	}

	void ConfigureReflectionCamera()
	{
		reflectionCamera.CopyFrom(sourceCamera);
		// Alpha marks reflected scenery. Empty pixels get sky from the water shader.
		reflectionCamera.clearFlags = CameraClearFlags.SolidColor;
		reflectionCamera.backgroundColor = Color.clear;
		reflectionCamera.enabled = false;
		reflectionCamera.allowMSAA = false;
		reflectionCamera.useOcclusionCulling = false;
		reflectionCamera.targetTexture = reflectionTexture;
		reflectionCamera.depth = sourceCamera.depth - 1;

		reflectionCamera.cullingMask = sourceCamera.cullingMask & ~LayerMask.GetMask(excludedLayerNames);

		// Mirroring a horizontal plane takes y to 2 * waterHeight - y.
		Matrix4x4 reflectionMatrix = Matrix4x4.identity;
		reflectionMatrix.m11 = -1;
		reflectionMatrix.m13 = 2 * waterHeight;
		Vector3 reflectedPosition = reflectionMatrix.MultiplyPoint(sourceCamera.transform.position);
		reflectionCamera.transform.SetPositionAndRotation(reflectedPosition, sourceCamera.transform.rotation);
		reflectionCamera.worldToCameraMatrix = sourceCamera.worldToCameraMatrix * reflectionMatrix;

		Vector4 clipPlane = WaterClipPlane(reflectionCamera.worldToCameraMatrix, waterHeight + clipPlaneOffset);
		reflectionCamera.projectionMatrix = sourceCamera.CalculateObliqueMatrix(clipPlane);
	}

	static Vector4 WaterClipPlane(Matrix4x4 worldToCamera, float height)
	{
		Vector3 point = worldToCamera.MultiplyPoint(new Vector3(0, height, 0));
		Vector3 normal = worldToCamera.MultiplyVector(Vector3.up).normalized;
		return new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal));
	}

	void RenderReflection()
	{
		bool previousInvertCulling = GL.invertCulling;
		bool rendered = false;
		Shader.SetGlobalFloat(reflectionRenderingId, 1);
		Shader.SetGlobalFloat(reflectionAvailableId, 0);
		GL.invertCulling = !previousInvertCulling;

		try
		{
			renderRequest.destination = reflectionTexture;
			if (RenderPipeline.SupportsRenderRequest(reflectionCamera, renderRequest))
			{
				RenderPipeline.SubmitRenderRequest(reflectionCamera, renderRequest);
				rendered = true;
			}
		}
		finally
		{
			GL.invertCulling = previousInvertCulling;
			Shader.SetGlobalFloat(reflectionRenderingId, 0);
		}

		Matrix4x4 gpuProjection = GL.GetGPUProjectionMatrix(reflectionCamera.projectionMatrix, true);
		int width = reflectionTexture.width;
		int height = reflectionTexture.height;
		Shader.SetGlobalTexture(reflectionTextureId, reflectionTexture);
		Shader.SetGlobalVector(reflectionTextureTexelSizeId, new Vector4(1f / width, 1f / height, width, height));
		Shader.SetGlobalMatrix(reflectionViewProjectionId, gpuProjection * reflectionCamera.worldToCameraMatrix);
		Shader.SetGlobalFloat(reflectionAvailableId, rendered ? 1 : 0);
	}

	void ReleaseReflectionTexture()
	{
		if (reflectionTexture == null) return;

		if (reflectionCamera != null && reflectionCamera.targetTexture == reflectionTexture)
			reflectionCamera.targetTexture = null;
		renderRequest.destination = null;
		if (Shader.GetGlobalTexture(reflectionTextureId) == reflectionTexture)
		{
			Shader.SetGlobalFloat(reflectionAvailableId, 0);
			Shader.SetGlobalTexture(reflectionTextureId, null);
		}

		reflectionTexture.Release();
		CoreUtils.Destroy(reflectionTexture);
		reflectionTexture = null;
	}
}

[DisallowMultipleComponent]
public class WaterPlanarReflectionCamera : MonoBehaviour
{
}
