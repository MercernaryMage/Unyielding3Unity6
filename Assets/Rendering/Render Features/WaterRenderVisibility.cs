using System.Collections.Generic;
using UnityEngine;

internal static class WaterRenderVisibility
{
	const float waveBoundsPadding = 0.5f;
	static readonly HashSet<MeshRenderer> ponds = new HashSet<MeshRenderer>();
	static readonly HashSet<MeshRenderer> waterfalls = new HashSet<MeshRenderer>();
	static readonly Plane[] frustumPlanes = new Plane[6];

	internal static void RegisterPond(MeshRenderer renderer)
	{
		ponds.Add(renderer);
	}

	internal static void UnregisterPond(MeshRenderer renderer)
	{
		ponds.Remove(renderer);
	}

	internal static void RegisterWaterfall(MeshRenderer renderer)
	{
		waterfalls.Add(renderer);
	}

	internal static void UnregisterWaterfall(MeshRenderer renderer)
	{
		waterfalls.Remove(renderer);
	}

	internal static bool NeedsFoundationCapture(Camera camera)
	{
		return HasVisibleWater(camera, includeWaterfalls: false);
	}

	internal static bool NeedsPlanarReflection(Camera camera)
	{
		return HasVisibleWater(camera, includeWaterfalls: true);
	}

	static bool HasVisibleWater(Camera camera, bool includeWaterfalls)
	{
		int cullingMask = camera.cullingMask;
		bool hasFrustum = false;
		return IntersectsFrustum(camera, cullingMask, ponds, waveBoundsPadding, ref hasFrustum) ||
			(includeWaterfalls && IntersectsFrustum(camera, cullingMask, waterfalls, 0f, ref hasFrustum));
	}

	static bool IntersectsFrustum(Camera camera, int cullingMask, HashSet<MeshRenderer> renderers,
		float boundsPadding, ref bool hasFrustum)
	{
		foreach (MeshRenderer renderer in renderers)
		{
			if (renderer == null || !renderer.enabled || renderer.forceRenderingOff)
			{
				continue;
			}
			GameObject waterObject = renderer.gameObject;
			if (!waterObject.activeInHierarchy || (cullingMask & (1 << waterObject.layer)) == 0)
			{
				continue;
			}

			if (!hasFrustum)
			{
				GeometryUtility.CalculateFrustumPlanes(camera.cullingMatrix, frustumPlanes);
				hasFrustum = true;
			}

			Bounds bounds = renderer.bounds;
			bounds.Expand(boundsPadding * 2f);
			if (GeometryUtility.TestPlanesAABB(frustumPlanes, bounds))
			{
				return true;
			}
		}

		return false;
	}
}
