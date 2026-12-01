using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class WaterFoundationSurface : MonoBehaviour
{
	static readonly HashSet<MeshRenderer> activeSurfaces = new HashSet<MeshRenderer>();
	MeshRenderer surfaceRenderer;

	void OnEnable()
	{
		surfaceRenderer = GetComponent<MeshRenderer>();
		activeSurfaces.Add(surfaceRenderer);
	}

	void OnDisable()
	{
		activeSurfaces.Remove(surfaceRenderer);
	}

	internal static bool HasActiveSurface(int cullingMask)
	{
		foreach (MeshRenderer surface in activeSurfaces)
		{
			if (surface != null && surface.enabled && !surface.forceRenderingOff &&
				(cullingMask & (1 << surface.gameObject.layer)) != 0)
			{
				return true;
			}
		}

		return false;
	}
}
