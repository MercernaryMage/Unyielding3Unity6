using System.Collections.Generic;
using UnityEngine;
using static Tile;

public class Tile : MonoBehaviour
{
	internal const float HeightScale = 0.1f;

	public enum OverlayType
	{
		PossibleMovement,
		Selected,
		PossibleAttck,
		BlockedLOS,
		TileWarning,
		LOSOrigin,
		TileWarningFollow
	}

	public TileScriptableObject tileScriptableObject;
	public GameObject model;
	public Character character;
	public Guest guest;
	public int x;
	public int y;
	public List<GameObject> ownedChildren = new List<GameObject>();
	Overlay overlay;
	HashSet<OverlayType> activeOverlays = new HashSet<OverlayType>();
	GrassTileFoliage grassFoliage;
	public List<GameObject> decos = new List<GameObject>();
	public GameObject foundation;
	public GameObject outline;
	MeshRenderer waterRenderer;
	MaterialPropertyBlock waterPropertyBlock;
	WaterPlanarReflection waterReflection;
	MeshRenderer submergedBank;

	static readonly int waterOpenEdgesId = Shader.PropertyToID("_WaterOpenEdges");
	static readonly int foamNorthId = Shader.PropertyToID("_FoamNorth");
	static readonly int foamSouthId = Shader.PropertyToID("_FoamSouth");
	static readonly int foamEastId = Shader.PropertyToID("_FoamEast");
	static readonly int foamWestId = Shader.PropertyToID("_FoamWest");
	static readonly int foamNorthEastId = Shader.PropertyToID("_FoamNorthEast");
	static readonly int foamNorthWestId = Shader.PropertyToID("_FoamNorthWest");
	static readonly int foamSouthEastId = Shader.PropertyToID("_FoamSouthEast");
	static readonly int foamSouthWestId = Shader.PropertyToID("_FoamSouthWest");
	static readonly int foundationNorthId = Shader.PropertyToID("_North");
	static readonly int foundationSouthId = Shader.PropertyToID("_South");
	static readonly int foundationEastId = Shader.PropertyToID("_East");
	static readonly int foundationWestId = Shader.PropertyToID("_West");
	static readonly int submergedBankProjectionId = Shader.PropertyToID("_SubmergedBankProjection");

	List<Card> cardWarnings = new List<Card>();

	int warningCount;
	int followWarningCount;
	bool warningCardShown;

	public void Init(int x, int y, GameObject m, GameObject o)
	{
		this.x = x;
		this.y = y;
		model = m;
		overlay = o.GetComponent<Overlay>();
		overlay.TurnOffOverlay();
	}

	internal bool InitializeGrass(int seed, Vector2Int tileCoordinates)
	{
		if (!TryGetComponent(out grassFoliage))
		{
			return false;
		}

		grassFoliage.Initialize(seed, tileCoordinates);
		RefreshGrassVisibility();
		return true;
	}

	void RefreshGrassVisibility()
	{
		if (grassFoliage != null)
		{
			grassFoliage.SetVisible(activeOverlays.Count == 0 && warningCount <= 0 && followWarningCount <= 0);
		}
	}

	public void EnterTile(Character character)
	{
		this.character = character;
		ImposedControl.Instance.SetDirty();
	}

	public void PlaceInTile(Character character)
	{
		character.token.transform.SetParent(transform.parent);
		character.token.transform.localPosition =
			new Vector3(character.characterDefinition.size - 1,
						0,
						character.characterDefinition.size - 1);
	}

	void RefreshDisplay()
	{
		if (activeOverlays.Contains(OverlayType.BlockedLOS))
		{
			overlay.Set(OverlayType.BlockedLOS);
			return;
		}
		foreach (OverlayType type in activeOverlays)
		{
			overlay.Set(type);
			return;
		}
	}

	public void ShadeChildren(bool shade)
	{
		foreach (GameObject obj in decos)
		{
			MeshRenderer[] renderers = obj.GetComponentsInChildren<MeshRenderer>();
			foreach (MeshRenderer renderer in renderers)
			{
				MaterialPropertyBlock block = new MaterialPropertyBlock();
				renderer.GetPropertyBlock(block);
				if (shade)
				{
					block.SetFloat("_Darkened", 1);
				}
				else
				{
					block.SetFloat("_Darkened", 0);
				}
				renderer.SetPropertyBlock(block);
			}
		}
	}

	public void ShowOverlay(OverlayType overlayType)
	{
		activeOverlays.Add(overlayType);
		RefreshDisplay();
		RefreshGrassVisibility();
		foreach (GameObject child in ownedChildren)
		{
			child.GetComponent<DecoHider>()?.Hide();
		}
		BattleController.Instance.RequestRunDuckers();
	}

	public void HideOverlay(OverlayType overlayType)
	{
		activeOverlays.Remove(overlayType);
		RefreshGrassVisibility();
		if (activeOverlays.Count > 0)
		{
			RefreshDisplay();
		}
		else
		{
			overlay.TurnOffOverlay();
			foreach (GameObject child in ownedChildren)
			{
				child.GetComponent<DecoHider>()?.Show();
			}
		}
		BattleController.Instance.RequestRunDuckers();
	}

	public void HideAllOverlays()
	{
		activeOverlays.Clear();
		RefreshGrassVisibility();
		overlay.TurnOffOverlay();
		foreach (GameObject child in ownedChildren)
		{
			child.GetComponent<DecoHider>()?.Show();
		}
		BattleController.Instance.RequestRunDuckers();
	}

	public void MouseEnterTile()
	{
		SelectionManager.Instance.MouseEnterTile(this);
		if (character != null)
		{
			character.selectionVisual.SetActive(true);
		}
		if (cardWarnings.Count > 0 && !warningCardShown)
		{
			warningCardShown = true;
			AICardDisplay.Instance.ShowCard(cardWarnings[0].cardScriptableObject, CardDisplay.CardType.Card, cardWarnings[0].owningCharacter);
		}
	}

	public void MouseExitTile()
	{
		SelectionManager.Instance.MouseExitTile(this);
		if (character != null)
		{
			character.selectionVisual.SetActive(false);
		}
		if (warningCardShown)
		{
			warningCardShown = false;
			AICardDisplay.Instance.SoftDismiss(.3f);
		}
	}

	public void PerformDuckCheck()
	{
		if (character == null && activeOverlays.Count == 0)
		{
			return;
		}
		float c = .95f;
		Vector3[] offsets = new Vector3[]
							{
								new Vector3(c, 0, c),
								new Vector3(-c, 0, c),
								new Vector3(c, 0, -c),
								new Vector3(-c, 0, -c),
							};
		for (int i = 0; i < 4; ++i)
		{
			Vector3 pos = transform.position + offsets[i];
			RaycastHit[] hits = Physics.RaycastAll(pos, Camera.main.transform.position - pos);
			foreach (RaycastHit hit in hits)
			{
				PropDucker[] duckers = hit.collider.gameObject.GetComponents<PropDucker>();
				foreach (PropDucker ducker in duckers)
				{
					ducker.Duck();
				}
			}
		}
	}

	static void SetFoundationFaces(MeshRenderer renderer, MaterialPropertyBlock block, Vector4 faces, bool submerged = false)
	{
		renderer.GetPropertyBlock(block);
		block.SetFloat(foundationNorthId, faces.x);
		block.SetFloat(foundationSouthId, faces.y);
		block.SetFloat(foundationWestId, faces.z);
		block.SetFloat(foundationEastId, faces.w);
		block.SetFloat(submergedBankProjectionId, submerged ? 1f : 0f);
		renderer.SetPropertyBlock(block);
		if (faces == Vector4.zero)
		{
			renderer.renderingLayerMask &= ~WaterFoundationCaptureFeature.FoundationRenderingLayer;
		}
		else
		{
			renderer.renderingLayerMask |= WaterFoundationCaptureFeature.FoundationRenderingLayer;
		}
	}

	internal static bool IsLand(Tile tile) => tile != null && !tile.tileScriptableObject.empty;

	internal static bool IsWater(Tile tile) => tile != null && tile.tileScriptableObject.empty;

	internal static Vector4 FaceMask(bool north, bool south, bool west, bool east)
	{
		return new Vector4(north ? 1 : 0, south ? 1 : 0, west ? 1 : 0, east ? 1 : 0);
	}

	public void SetSkirt(bool north, bool south, bool west, bool east, Vector4 bankFaces = default)
	{
		SetSkirt(FaceMask(north, south, west, east), bankFaces);
	}

	internal void SetSkirt(Vector4 exterior, Vector4 bankFaces)
	{
		MaterialPropertyBlock block = new MaterialPropertyBlock();
		foreach (MeshRenderer renderer in foundation.GetComponentsInChildren<MeshRenderer>())
		{
			if (renderer != submergedBank) SetFoundationFaces(renderer, block, exterior);
		}

		if (bankFaces == Vector4.zero)
		{
			if (submergedBank != null) submergedBank.enabled = false;
			return;
		}
		if (submergedBank == null)
		{
			// URP skips this layer in its ordinary transparent pass. Only the water
			// capture sees these walls, so they never darken the board's fading sides.
			GameObject bank = new GameObject("Submerged bank", typeof(MeshFilter), typeof(MeshRenderer));
			bank.layer = LayerMask.NameToLayer("Submerged Bank");
			bank.transform.SetParent(foundation.transform, false);
			submergedBank = bank.GetComponent<MeshRenderer>();
			submergedBank.sharedMaterials = foundation.GetComponent<MeshRenderer>().sharedMaterials;
			submergedBank.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		}
		submergedBank.GetComponent<MeshFilter>().sharedMesh = foundation.GetComponent<MeshFilter>().sharedMesh;
		submergedBank.enabled = true;
		SetFoundationFaces(submergedBank, block, bankFaces, submerged: true);
	}

	internal MeshRenderer GetWaterRenderer()
	{
		if (waterRenderer == null)
		{
			foreach (MeshRenderer meshRenderer in GetComponentsInChildren<MeshRenderer>())
			{
				Material material = meshRenderer.sharedMaterial;
				if (material != null && material.shader != null && material.shader.name == "Custom/Water")
				{
					waterRenderer = meshRenderer;
					break;
				}
			}
		}
		return waterRenderer;
	}

	internal void SetWaterFoam(int x, int y, System.Func<int, int, bool> isLand, Vector4 openEdges = default)
	{
		bool north = isLand(x, y + 1);
		bool south = isLand(x, y - 1);
		bool west = isLand(x - 1, y);
		bool east = isLand(x + 1, y);
		SetWaterFoam(north, south, west, east,
			!north && !east && isLand(x + 1, y + 1),
			!north && !west && isLand(x - 1, y + 1),
			!south && !east && isLand(x + 1, y - 1),
			!south && !west && isLand(x - 1, y - 1),
			openEdges);
	}

	public void SetWaterFoam(
		bool north,
		bool south,
		bool west,
		bool east,
		bool northEast,
		bool northWest,
		bool southEast,
		bool southWest,
		Vector4 openEdges = default)
	{
		if (GetWaterRenderer() == null)
		{
			return;
		}

		int waterLayer = LayerMask.NameToLayer("Water");
		if (waterLayer >= 0)
		{
			waterRenderer.gameObject.layer = waterLayer;
		}
		if (waterReflection == null)
		{
			waterReflection = WaterPlanarReflection.RegisterSurface(waterRenderer);
		}

		if (waterPropertyBlock == null)
		{
			waterPropertyBlock = new MaterialPropertyBlock();
		}

		waterRenderer.GetPropertyBlock(waterPropertyBlock);
		waterPropertyBlock.SetVector(waterOpenEdgesId, openEdges);
		waterPropertyBlock.SetFloat(foamNorthId, north ? 1 : 0);
		waterPropertyBlock.SetFloat(foamSouthId, south ? 1 : 0);
		waterPropertyBlock.SetFloat(foamWestId, west ? 1 : 0);
		waterPropertyBlock.SetFloat(foamEastId, east ? 1 : 0);
		waterPropertyBlock.SetFloat(foamNorthEastId, northEast ? 1 : 0);
		waterPropertyBlock.SetFloat(foamNorthWestId, northWest ? 1 : 0);
		waterPropertyBlock.SetFloat(foamSouthEastId, southEast ? 1 : 0);
		waterPropertyBlock.SetFloat(foamSouthWestId, southWest ? 1 : 0);
		waterRenderer.SetPropertyBlock(waterPropertyBlock);
	}

	void OnDestroy()
	{
		if (waterReflection != null)
		{
			waterReflection.UnregisterSurface();
		}
	}

	public void ClearOutline()
	{
		MeshRenderer meshRenderer = outline.GetComponent<MeshRenderer>();
		meshRenderer.material.SetFloat("_FrontFace", 0);
		meshRenderer.material.SetFloat("_BackFace", 0);
		meshRenderer.material.SetFloat("_LeftFace", 0);
		meshRenderer.material.SetFloat("_RightFace", 0);
	}

	public void SetOutline(bool north, bool south, bool west, bool east, Color color)
	{
		MeshRenderer meshRenderer = outline.GetComponent<MeshRenderer>();
		meshRenderer.material.SetFloat("_FrontFace", north ? 1 : 0);
		meshRenderer.material.SetFloat("_BackFace", south ? 1 : 0);
		meshRenderer.material.SetFloat("_LeftFace", west ? 1 : 0);
		meshRenderer.material.SetFloat("_RightFace", east ? 1 : 0);
		meshRenderer.material.SetColor("_BaseColor", color);
	}

	public void AddWarning(OverlayType type, Card c)
	{
		cardWarnings.Add(c);
		if (type == OverlayType.TileWarningFollow)
		{
			++followWarningCount;
			if (followWarningCount == 1)
			{
				overlay.Set(type);
			}
		}
		else
		{
			++warningCount;
			if (warningCount == 1)
			{
				overlay.Set(type);
			}
		}
		UpdateFlicker();
	}

	void UpdateFlicker()
	{
		RefreshGrassVisibility();
		overlay.SetFlicker(warningCount + followWarningCount >= 2);
	}

	public void RemoveWarning(OverlayType type, Card c)
	{
		cardWarnings.Remove(c);
		if (type == OverlayType.TileWarningFollow)
		{
			--followWarningCount;
			if (followWarningCount == 0)
			{
				overlay.TurnOffWarning(type);
			}
		}
		else
		{
			--warningCount;
			if (warningCount == 0)
			{
				overlay.TurnOffWarning(type);
			}
		}
		UpdateFlicker();
	}
}
