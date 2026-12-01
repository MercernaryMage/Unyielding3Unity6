using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class WaterFoundationSurface : MonoBehaviour
{
	MeshRenderer surfaceRenderer;

	void OnEnable()
	{
		surfaceRenderer = GetComponent<MeshRenderer>();
		WaterRenderVisibility.RegisterPond(surfaceRenderer);
	}

	void OnDisable()
	{
		WaterRenderVisibility.UnregisterPond(surfaceRenderer);
	}
}
