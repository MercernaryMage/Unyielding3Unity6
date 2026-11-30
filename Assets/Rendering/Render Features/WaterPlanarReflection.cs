using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class WaterPlanarReflection : MonoBehaviour {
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
	bool hasWaterSurface;

	public static void RegisterSurface(Renderer waterRenderer) {
		if (waterRenderer == null) return;

		Camera mainCamera = Camera.main;
		if (mainCamera == null) return;

		if (!mainCamera.TryGetComponent(out WaterPlanarReflection reflection))
			reflection = mainCamera.gameObject.AddComponent<WaterPlanarReflection>();

		if (!reflection.hasWaterSurface) {
			reflection.waterHeight = waterRenderer.bounds.center.y;
			reflection.hasWaterSurface = true;
		}
	}

	void Awake() {
		sourceCamera = GetComponent<Camera>();
		renderRequest = new UniversalRenderPipeline.SingleCameraRequest();
	}

	void OnEnable() {
		RenderPipelineManager.beginCameraRendering += BeginCameraRendering;
	}

	void OnDisable() {
		RenderPipelineManager.beginCameraRendering -= BeginCameraRendering;
		ReleaseReflectionTexture();
		if (reflectionCamera != null) {
			CoreUtils.Destroy(reflectionCamera.gameObject);
			reflectionCamera = null;
		}
	}

	void BeginCameraRendering(ScriptableRenderContext context, Camera camera) {
		if (!hasWaterSurface || camera != sourceCamera || !sourceCamera.isActiveAndEnabled) return;

		EnsureReflectionCamera();
		if (!EnsureReflectionTexture()) {
			Shader.SetGlobalFloat(reflectionAvailableId, 0);
			return;
		}
		ConfigureReflectionCamera();
		RenderReflection();
	}

	void EnsureReflectionCamera() {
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

	bool EnsureReflectionTexture() {
		int width = Mathf.Clamp(
			Mathf.RoundToInt(sourceCamera.pixelWidth * renderScale),
			minimumTextureSize,
			maximumTextureSize
		);
		int height = Mathf.Clamp(
			Mathf.RoundToInt(sourceCamera.pixelHeight * renderScale),
			minimumTextureSize,
			maximumTextureSize
		);

		RenderTextureFormat format = sourceCamera.allowHDR && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
			? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;

		if (reflectionTexture == null || reflectionTexture.width != width ||
			reflectionTexture.height != height || reflectionTexture.format != format) {
			ReleaseReflectionTexture();
			reflectionTexture = new RenderTexture(width, height, 16, format) {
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

	void ConfigureReflectionCamera() {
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
		reflectionCamera.transform.position = reflectedPosition;
		reflectionCamera.transform.rotation = sourceCamera.transform.rotation;
		reflectionCamera.worldToCameraMatrix = sourceCamera.worldToCameraMatrix * reflectionMatrix;

		Vector4 clipPlane = CameraSpacePlane(
			reflectionCamera.worldToCameraMatrix,
			new Vector3(0, waterHeight + clipPlaneOffset, 0),
			Vector3.up
		);
		reflectionCamera.projectionMatrix = sourceCamera.CalculateObliqueMatrix(clipPlane);
	}

	void RenderReflection() {
		bool previousInvertCulling = GL.invertCulling;
		bool rendered = false;
		Shader.SetGlobalFloat(reflectionRenderingId, 1);
		Shader.SetGlobalFloat(reflectionAvailableId, 0);
		GL.invertCulling = !previousInvertCulling;

		try {
			renderRequest.destination = reflectionTexture;
			if (RenderPipeline.SupportsRenderRequest(reflectionCamera, renderRequest)) {
				RenderPipeline.SubmitRenderRequest(reflectionCamera, renderRequest);
				rendered = true;
			}
		} finally {
			GL.invertCulling = previousInvertCulling;
			Shader.SetGlobalFloat(reflectionRenderingId, 0);
		}

		Matrix4x4 gpuProjection = GL.GetGPUProjectionMatrix(
			reflectionCamera.projectionMatrix,
			true
		);
		Shader.SetGlobalTexture(reflectionTextureId, reflectionTexture);
		Shader.SetGlobalVector(
			reflectionTextureTexelSizeId,
			new Vector4(
				1.0f / reflectionTexture.width,
				1.0f / reflectionTexture.height,
				reflectionTexture.width,
				reflectionTexture.height)
			);
		Shader.SetGlobalMatrix(
			reflectionViewProjectionId,
			gpuProjection * reflectionCamera.worldToCameraMatrix
		);
		Shader.SetGlobalFloat(reflectionAvailableId, rendered ? 1 : 0);
	}

	static Vector4 CameraSpacePlane(
		Matrix4x4 worldToCameraMatrix,
		Vector3 position,
		Vector3 normal) {
		Vector3 cameraPosition = worldToCameraMatrix.MultiplyPoint(position);
		Vector3 cameraNormal = worldToCameraMatrix.MultiplyVector(normal).normalized;
		return new Vector4(
			cameraNormal.x,
			cameraNormal.y,
			cameraNormal.z,
			-Vector3.Dot(cameraPosition, cameraNormal)
		);
	}

	void ReleaseReflectionTexture() {
		if (reflectionTexture == null) return;

		if (reflectionCamera != null && reflectionCamera.targetTexture == reflectionTexture)
			reflectionCamera.targetTexture = null;
		renderRequest.destination = null;
		if (Shader.GetGlobalTexture(reflectionTextureId) == reflectionTexture) {
			Shader.SetGlobalFloat(reflectionAvailableId, 0);
			Shader.SetGlobalTexture(reflectionTextureId, null);
		}

		reflectionTexture.Release();
		CoreUtils.Destroy(reflectionTexture);
		reflectionTexture = null;
	}
}

[DisallowMultipleComponent]
public class WaterPlanarReflectionCamera : MonoBehaviour { }
