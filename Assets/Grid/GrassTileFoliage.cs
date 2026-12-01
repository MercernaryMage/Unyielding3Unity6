using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter))]
public sealed class GrassTileFoliage : MonoBehaviour
{
	const float MaxBend = 0.12f; // Matches the world-space displacement limit in MeadowGrass.shader.
	const float BladeHeightScale = 1.75f;
	const float MaxBladeWidth = 0.092f;
	const float RootLift = 0.001f;
	const float ShortBladeFraction = 0.70f;
	const float RootOcclusionRadius = 0.20f;
	const float GridDarkCore = 0.025f;
	const float GridFadeDistance = 0.18f;
	const int BladesPerAxis = 27;
	const int ShortBladeSegments = 3;
	const int TallBladeSegments = 4;

	// Horizontal handles for a cubic Bézier from (0, 0) to (1, 1).
	// Their heights are one-third and two-thirds of the blade, respectively.
	static readonly Vector2[] BladeCurveHandles =
	{
		new Vector2(0.00f, 0.10f), // Late lean
		new Vector2(0.03f, 0.34f), // Gradual lean
		new Vector2(0.10f, 0.57f), // Gentle sweep
		new Vector2(0.25f, 0.74f), // Even sweep
		new Vector2(0.43f, 0.93f), // Early arch
		new Vector2(0.58f, 1.02f), // Broad arch
		new Vector2(0.18f, 1.17f), // Late hook
		new Vector2(0.49f, 1.28f), // Returning hook
		new Vector2(-0.16f, 0.42f), // Gentle S-curve
		new Vector2(-0.31f, 0.83f), // Deeper S-curve
		new Vector2(0.51f, 0.15f), // Early lean with a late sweep
		new Vector2(0.26f, 0.30f), // Upright tip sweep
	};

	[SerializeField] Material grassMaterial;

	Mesh patch;
	MeshRenderer grassRenderer;

	internal void Initialize(int seed, Vector2Int tileCoordinates)
	{
		Mesh ground = GetComponent<MeshFilter>().sharedMesh;
		if (patch != null || grassMaterial == null || ground == null || ground.subMeshCount != 2) return;

		Bounds first = ground.GetSubMesh(0).bounds;
		Bounds second = ground.GetSubMesh(1).bounds;
		Bounds turf = first.size.x < second.size.x ? first : second;
		Vector3 scale = transform.lossyScale;
		Bounds footprint = ground.bounds;
		Vector2 tileSize = new Vector2(footprint.size.x * scale.x, footprint.size.z * scale.z);
		patch = BuildPatch(tileSize, seed, tileCoordinates);

		GameObject grass = new GameObject("Meadow Grass", typeof(MeshFilter), typeof(MeshRenderer));
		grass.layer = gameObject.layer;
		grass.transform.SetParent(transform, false);
		grass.transform.localPosition = new Vector3(footprint.center.x, turf.center.y, footprint.center.z);
		// Combat and Level Editor give the same tile different vertical scales.
		grass.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
		grass.GetComponent<MeshFilter>().sharedMesh = patch;
		grassRenderer = grass.GetComponent<MeshRenderer>();
		grassRenderer.sharedMaterial = grassMaterial;
		grassRenderer.shadowCastingMode = ShadowCastingMode.Off;
	}

	internal void SetVisible(bool visible)
	{
		if (grassRenderer != null) grassRenderer.enabled = visible;
	}

	void OnDestroy()
	{
		if (patch != null) Destroy(patch);
	}

	static Vector2 SampleDrift(Vector2 gridPosition)
	{
		// Sample in grid coordinates so the same drifts continue through tile seams in both scenes.
		Vector2 point = new Vector2(
			gridPosition.x * 0.53f + gridPosition.y * 0.30f,
			gridPosition.y * 0.82f - gridPosition.x * 0.37f);
		float meadow = Mathf.PerlinNoise(point.x + 22.3f, point.y + 8.8f);
		float variation = Mathf.PerlinNoise(point.x * 1.9f + 51.1f, point.y * 1.9f + 14.7f);
		float strength = Mathf.Clamp01(0.5f + 1.65f * (Mathf.Lerp(meadow, variation, 0.22f) - 0.5f));
		return new Vector2(strength, Mathf.Lerp(meadow, variation, 0.55f));
	}

	static Mesh BuildPatch(Vector2 tileSize, int seed, Vector2Int tileCoordinates)
	{
		const int maxBlades = BladesPerAxis * BladesPerAxis;
		const int vertexCapacity = maxBlades * (TallBladeSegments * 2 + 1);
		const int indexCapacity = maxBlades * (TallBladeSegments * 2 - 1) * 3;
		List<Vector3> positions = new List<Vector3>(vertexCapacity);
		List<Vector3> normals = new List<Vector3>(vertexCapacity);
		List<Vector4> bladeRoots = new List<Vector4>(vertexCapacity);
		List<Vector4> bladeWidths = new List<Vector4>(vertexCapacity);
		List<Vector2> meadowTints = new List<Vector2>(vertexCapacity);
		List<Color32> colors = new List<Color32>(vertexCapacity);
		List<int> indices = new List<int>(indexCapacity);
		Vector2[] rootCells = new Vector2[maxBlades];
		float[] occluderWeights = new float[maxBlades];
		int[] bladeVertexStarts = new int[maxBlades + 1];
		System.Random random = new System.Random(seed);
		System.Random tipRandom = new System.Random(seed ^ 0x2C1B3C6D);
		System.Random curveRandom = new System.Random(seed ^ 0x197A4AB5);
		System.Random shapeRandom = new System.Random(seed ^ 0x734BF351);
		float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
		Vector2 spacing = tileSize / BladesPerAxis;
		Vector2 halfTile = tileSize * 0.5f;
		Vector2 occlusionSpacing = spacing / RootOcclusionRadius;
		Vector2Int occlusionReach = new Vector2Int(
			Mathf.Min(BladesPerAxis - 1, Mathf.CeilToInt(1f / occlusionSpacing.x)),
			Mathf.Min(BladesPerAxis - 1, Mathf.CeilToInt(1f / occlusionSpacing.y)));

		// Jitter one blade in each cell across the full tile, including the painted rim.
		for (int z = 0; z < BladesPerAxis; ++z)
		{
			for (int x = 0; x < BladesPerAxis; ++x)
			{
				int bladeIndex = z * BladesPerAxis + x;
				Vector2 cell = new Vector2(x + Range(0f, 1f), z + Range(0f, 1f));
				rootCells[bladeIndex] = cell;
				bladeVertexStarts[bladeIndex] = positions.Count;
				Vector2 root = Vector2.Scale(cell, spacing) - halfTile;
				Vector2 drift = SampleDrift((Vector2)tileCoordinates + cell / BladesPerAxis);
				float shortFraction = ShortBladeFraction + 0.50f * (0.45f - drift.x);
				float heightSample = Range(0f, 1f);
				bool tall = heightSample >= shortFraction;
				float height = tall
					? Mathf.Lerp(0.25f, 0.44f, (heightSample - shortFraction) / (1f - shortFraction))
					: Mathf.Lerp(0.11f, 0.21f, heightSample / shortFraction);
				occluderWeights[bladeIndex] = Mathf.Lerp(0.8f, 1.4f, Mathf.InverseLerp(0.11f, 0.44f, height));
				float width = tall ? Range(0.044f, 0.078f) : Range(0.054f, MaxBladeWidth);
				float tipLean = height * (tall ? Range(0.14f, 0.32f) : Range(0.10f, 0.40f));
				Vector2 curve = BladeCurveHandles[curveRandom.Next(BladeCurveHandles.Length)];
				float heading = Range(0f, 360f);
				if (tall)
				{
					heading = Mathf.LerpAngle(heading, 360f * drift.y, Mathf.Lerp(0.22f, 0.52f, drift.x));
					curve.y = Mathf.Lerp(curve.y, 2f / 3f, 0.3f);
				}

				float taper = tall ? Mathf.Lerp(0.72f, 0.90f, (float)shapeRandom.NextDouble()) : 0.7f;

				byte rootTint = (byte)random.Next(0, 256);
				byte tipTint = (byte)tipRandom.Next(0, 256);
				float edgeDistance = Mathf.Min(halfTile.x - Mathf.Abs(root.x), halfTile.y - Mathf.Abs(root.y));
				float gridExposure = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GridDarkCore, GridFadeDistance, edgeDistance));
				AddBlade(new Vector3(root.x, RootLift, root.y), height, width, tipLean, curve, heading * Mathf.Deg2Rad,
					tall, taper, drift.x,
					new Color32(rootTint, tipTint, 255, (byte)Mathf.RoundToInt(255f * gridExposure)));
			}
		}

		bladeVertexStarts[maxBlades] = positions.Count;
		for (int z = 0; z < BladesPerAxis; ++z)
		{
			for (int x = 0; x < BladesPerAxis; ++x)
			{
				int bladeIndex = z * BladesPerAxis + x;
				int start = bladeVertexStarts[bladeIndex];
				Color32 tint = colors[start];
				tint.b = GetOcclusionExposure(rootCells, occluderWeights, occlusionSpacing, occlusionReach, x, z);
				for (int vertex = start; vertex < bladeVertexStarts[bladeIndex + 1]; ++vertex)
				{
					colors[vertex] = tint;
				}
			}
		}

		Mesh mesh = new Mesh { name = "Meadow Grass Patch" };
		mesh.SetVertices(positions);
		mesh.SetNormals(normals);
		mesh.SetUVs(0, bladeRoots);
		mesh.SetUVs(1, bladeWidths);
		mesh.SetUVs(2, meadowTints);
		mesh.SetColors(colors);
		mesh.SetTriangles(indices, 0);
		Bounds bounds = mesh.bounds;
		// Width adjustment can add up to a half blade width to either side.
		float horizontalPadding = 2f * MaxBend + MaxBladeWidth;
		bounds.Expand(new Vector3(horizontalPadding, 0f, horizontalPadding));
		mesh.bounds = bounds;
		return mesh;

		void AddBlade(Vector3 root, float height, float width, float tipLean, Vector2 curve, float heading,
			bool tall, float taper, float meadowTint, Color32 tint)
		{
			Vector3 forward = new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading));
			Vector3 across = Vector3.Cross(Vector3.up, forward);
			float capHalfWidth = width * (tall ? 0.13f : 0.15f);
			float capStart = 1f - capHalfWidth / height;
			float scaledHeight = height * BladeHeightScale;
			int segments = tall ? TallBladeSegments : ShortBladeSegments;
			int capRow = segments - 1;
			int first = positions.Count;
			for (int row = 0; row <= segments; ++row)
			{
				bool capShoulder = row == capRow;
				float t = row == segments ? 1f : capShoulder ? capStart : (float)row / capRow;
				float u = 1f - t;
				float bend = tipLean * (3f * u * t * (u * curve.x + t * curve.y) + t * t * t);
				float bendRate = 3f * tipLean * (u * u * curve.x + 2f * u * t * (curve.y - curve.x) + t * t * (1f - curve.y));
				Vector3 center = root + Vector3.up * (scaledHeight * t) + forward * bend;
				Vector3 tangent = Vector3.up * scaledHeight + forward * bendRate;
				Vector3 normal = Vector3.Cross(across, tangent).normalized;
				if (row == segments)
				{
					AddVertex(center, normal, t, 0f, 0f);
					break;
				}

				float halfWidth = capShoulder ? capHalfWidth : 0.5f * width * Mathf.Pow(1f - t, taper);
				AddVertex(center - across * halfWidth, normal, t, -halfWidth, -1f);
				AddVertex(center + across * halfWidth, normal, t, halfWidth, 1f);
				int left = first + 2 * row;
				int upperLeft = left + 2;
				indices.Add(left);
				indices.Add(left + 1);
				indices.Add(upperLeft);
				if (row + 1 < segments)
				{
					indices.Add(left + 1);
					indices.Add(upperLeft + 1);
					indices.Add(upperLeft);
				}
			}

			void AddVertex(Vector3 position, Vector3 normal, float heightFraction, float signedHalfWidth, float side)
			{
				positions.Add(position);
				normals.Add(normal);
				bladeRoots.Add(new Vector4(root.x, root.y, root.z, heightFraction));
				bladeWidths.Add(new Vector4(across.x, across.z, signedHalfWidth, side));
				meadowTints.Add(new Vector2(meadowTint, 0f));
				colors.Add(tint);
			}
		}
	}

	static byte GetOcclusionExposure(Vector2[] rootCells, float[] occluderWeights, Vector2 spacing,
		Vector2Int reach, int x, int z)
	{
		Vector2 center = rootCells[z * BladesPerAxis + x];
		float occlusion = 0f;
		// Measure density in a fixed world-space radius, regardless of how many roots are sampled per tile.
		for (int offsetZ = -reach.y; offsetZ <= reach.y; ++offsetZ)
		{
			int neighborZ = z + offsetZ;
			int sampleZ = (neighborZ + BladesPerAxis) % BladesPerAxis;
			for (int offsetX = -reach.x; offsetX <= reach.x; ++offsetX)
			{
				if (offsetX == 0 && offsetZ == 0) continue;
				int neighborX = x + offsetX;
				int sampleX = (neighborX + BladesPerAxis) % BladesPerAxis;
				int neighborIndex = sampleZ * BladesPerAxis + sampleX;
				// Wrap the jittered samples so a grass tile generates the same shade density at its edges.
				Vector2 neighbor = rootCells[neighborIndex]
					+ new Vector2(neighborX - sampleX, neighborZ - sampleZ);
				float falloff = Mathf.Max(0f, 1f - Vector2.Scale(neighbor - center, spacing).sqrMagnitude);
				occlusion += falloff * falloff * occluderWeights[neighborIndex];
			}
		}

		return (byte)Mathf.RoundToInt(255f * Mathf.Exp(-0.18f * occlusion));
	}
}
