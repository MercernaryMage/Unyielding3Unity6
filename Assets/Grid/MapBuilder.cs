using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using static MapParser;
using static Util;

public class MapBuilder : SceneSingleton<MapBuilder>
{
	public GameObject root;
	public GameObject tilePrefab;
	public GameObject overlayPrefab;
	public int startLevel = 0;
	public Transform props;
	public GameObject foundationPrefab;
	public GameObject outlinePrefab;
	public bool useDebugMap;
	public string lastMapFunc;
	public string DebugMap;
	public string DebugConfiguration;

	static bool needsInit = true;
	static Dictionary<string, int> enemyNameCounts = new Dictionary<string, int>();

	private void Awake()
	{
		if (Application.isEditor)
		{

			if (!needsInit)
			{
				return;
			}
			needsInit = false;
			if (!DebugStartup.init)
			{
				FlowControl.currentLevel = startLevel;
			}
		}
	}

	void PlaceCharacters()
	{
		enemyNameCounts.Clear();
		LevelConfiguration levelConfiguration = GetLevelConfiguration(FlowControl.currentLevel);

		if (levelConfiguration.players.Count <= 4)
		{
			for (int i = 0; i < levelConfiguration.players.Count; ++i)
			{
				PlaceHero(levelConfiguration.players[i].x,
					levelConfiguration.players[i].y,
					PersistenceManager.Instance.currentTeam[i],
					(Direction)levelConfiguration.players[i].facing);
			}
		}
		else
		{
			Dictionary<Tile, Direction> tiles = new Dictionary<Tile, Direction>();
			for (int i = 0; i < levelConfiguration.players.Count; ++i)
			{
				int x = levelConfiguration.players[i].x;
				int y = levelConfiguration.players[i].y;
				Tile t = TileGrid.Instance.GetTile(x, y);
				if (t == null || tiles.ContainsKey(t))
				{
					continue;
				}
				tiles[t] = (Direction)levelConfiguration.players[i].facing;
			}
			BattleController.Instance.SetPlacementTiles(tiles);
		}

		for (int i = 0; i < levelConfiguration.enemies.Count; ++i)
		{
			PlaceEnemy(
				levelConfiguration.enemies[i].positionConfiguration.x,
				levelConfiguration.enemies[i].positionConfiguration.y,
				CharacterRepository.Instance.GetCharacter(levelConfiguration.enemies[i].enemyName),
				(Direction)levelConfiguration.enemies[i].positionConfiguration.facing);
		}

		//PlaceCharacter(5, 4, CharacterRepository.Instance.GetCharacter("BigTestEnemy"), Direction.North, false);
		//PlaceCharacter(6, 4, CharacterRepository.Instance.GetCharacter("Bandit"), Direction.North, false);
		//PlaceCharacter(1, 4, CharacterRepository.Instance.GetCharacter("Guard"), Direction.North, false);



		if (levelConfiguration.players.Count <= 4)
		{
			List<Character> characters = new List<Character>();
			characters.AddRange(BattleController.Instance.heroes);
			characters.AddRange(BattleController.Instance.enemies);
			TurnControl.Instance.AddCharacters(characters);

			BattleController.playerHasControl = true;
		}
		else
		{
			BattleController.Instance.doingPlacement = true;
		}
		BattleController.Instance.RequestRunDuckers();
	}

	static void HandleTraits(Character character)
	{
		if (PersistenceManager.Instance.GetFlag("WeaponSlotsLocked"))
		{
			return;
		}

		foreach (TraitScriptableObject traitScriptableObject in character.characterDefinition.traits)
		{
			Trait t = (Trait)character.gameObject.AddComponent(Type.GetType(traitScriptableObject.className));
			t.scriptableObject = traitScriptableObject;
		}
	}

	public static Character PlaceHero(int x, int y, StorageCharacter storageCharacter, Direction facing)
	{
		foreach (Item item in storageCharacter.equipment)
		{
			item.loaded = true;
		}

		GameObject characterObj = new GameObject();
		Character character = characterObj.AddComponent<Character>();
		storageCharacter.createdCharacter = character;
		character.storageCharacter = storageCharacter;

		character.hero = true;
		character.Init(storageCharacter.characterDefintion);
		character.gameObject.name = character.displayName;
		character.SetFacing(facing);
		TileGrid.Instance.PlaceCharacter(x, y, character);

		AttackOfOpportunityTrait attackOfOpportunityTrait = characterObj.AddComponent<AttackOfOpportunityTrait>();

		bool hasLoadingWeapon = false;
		if (PersistenceManager.Instance.GetFlag("EnergyLocked"))
		{
			foreach (Item item in storageCharacter.equipment)
			{
				if (item.itemDefinition == null) continue;
				foreach (ActionPattern action in item.itemDefinition.actions)
				{
					if (action.keywords != null && action.keywords.ContainsIgnoreCase("Loading"))
					{
						hasLoadingWeapon = true;
						break;
					}
				}
				if (hasLoadingWeapon) break;
			}
		}

		if (hasLoadingWeapon || !PersistenceManager.Instance.GetFlag("EnergyLocked"))
		{
			character.temporaryItems.Add(Item.CreateItem(ItemRepository.Instance.GetExactItem("Ready")));
		}
		if (!PersistenceManager.Instance.GetFlag("EnergyLocked"))
		{
			character.temporaryItems.Add(Item.CreateItem(ItemRepository.Instance.GetExactItem("Surge")));
			character.temporaryItems.Add(Item.CreateItem(ItemRepository.Instance.GetExactItem("Dash")));
		}
		HandleTraits(character);
		return character;
	}

	public static Character PlaceEnemy(int x, int y, CharacterScriptableObject characterScriptableObject, Direction facing)
	{
		GameObject characterObj = new GameObject();
		Character character = characterObj.AddComponent<Character>();

		character.hero = false;
		character.Init(characterScriptableObject);
		string baseName = character.displayName;
		if (!enemyNameCounts.ContainsKey(baseName))
		{
			enemyNameCounts[baseName] = 0;
		}
		enemyNameCounts[baseName]++;
		character.displayName = $"{baseName} {enemyNameCounts[baseName]}";
		character.displayNumber = enemyNameCounts[baseName];
		character.gameObject.name = character.displayName;

		if (characterScriptableObject.allowAoO)
		{
			characterObj.AddComponent<AttackOfOpportunityTrait>();
		}
		

		character.SetFacing(facing);
		TileGrid.Instance.PlaceCharacter(x, y, character);
		HandleTraits(character);
		return character;
	}

	void Start()
	{
		Run();
	}

	void Run()
	{
		LevelConfiguration levelConfiguration = GetLevelConfiguration(FlowControl.currentLevel);
		MapParser.Map map;
		if (UsingDebugLevel())
		{
			map = MapParser.ParseMap(DebugMap);
		}
		else if (FlowControl.currentLevel >= 0)
		{
			MapSetScriptableObject mapSet = Resources.Load<MapSetScriptableObject>($"MapSets/{FlowControl.mapSetName}");
			map = MapParser.ParseMap(mapSet.maps[FlowControl.currentLevel]);
		}
		else
		{
			map = MapParser.ParseMap("Playground");
		}
		float tileScale = 1.5f;
		List<Tile> tiles = new List<Tile>();
		for (int y = 0; y < map.height; ++y)
		{
			for (int x = 0; x < map.width; ++x)
			{
				GameObject obj = new GameObject();
				obj.name = $"{x}, {y}";
				obj.transform.SetParent(root.transform);
				obj.transform.localPosition = new Vector3(x * (tileScale + .75f), 0, y * (tileScale + .75f));

				MapTile mapTile = map.mapTiles[x + y * map.width];
				SwatchScriptableObject swatch = SwatchRepository.Instance.GetExactSwatch(mapTile.swatchName);
				GameObject tileObj = Instantiate(swatch.prefab0);
				Tile t = tileObj.GetComponent<Tile>();
				t.name = $"{x}, {y} tile";

				TileScriptableObject tileScriptableObject = TileScriptableObjectRepository.Instance.GetExactTile(mapTile.tileStateScriptableObjectName);
				t.tileScriptableObject = tileScriptableObject;

				tileObj.transform.SetParent(obj.transform);
				tileObj.transform.localScale = new Vector3(tileScale, .1f, tileScale);
				tileObj.transform.localPosition = Vector3.zero;

				AddDeco(swatch.prefab1, tileObj, t);
				AddDeco(swatch.prefab2, tileObj, t);

				GameObject overlay = Instantiate(overlayPrefab);
				overlay.transform.SetParent(obj.transform);
				overlay.transform.localScale = new Vector3(tileScale + .75f, tileScale + .75f, 1);
				overlay.transform.localPosition = new Vector3(0, .03f, 0);

				GameObject foundation = Instantiate(foundationPrefab);
				foundation.transform.SetParent(tileObj.transform);
				foundation.transform.localPosition = new Vector3(0, -5.0f, 0);
				foundation.transform.localScale = new Vector3(1.5f, 10, 1.5f);
				t.foundation = foundation;

				GameObject outline = Instantiate(outlinePrefab);
				outline.transform.SetParent(tileObj.transform);
				outline.transform.localPosition = new Vector3(0, 7.5f, 0);
				outline.transform.localScale = new Vector3(1.5f, 15, 1.5f);
				t.outline = outline;

				System.Random rand = new System.Random(mapTile.seed);
				AutoDecorator[] autoDecs =  obj.GetComponentsInChildren<AutoDecorator>();
				foreach (AutoDecorator autoDec in autoDecs)
				{
					autoDec.Set(rand);
				}

				t.Init(x, y, tileObj, overlay);
				tiles.Add(t);
			}
		}

		TileGrid grid = TileGrid.Instance;
		grid.Init(map.width, map.height, tiles);
		SetTileEdges(grid);

		foreach (MapParser.Prop prop in map.props)
		{
			GameObject obj = Instantiate(PropRepository.Instance.GetProp(prop.propName));
			obj.name = prop.propName;
			obj.transform.SetParent(props);
			obj.transform.localPosition = prop.position;
			obj.transform.localEulerAngles = prop.rotation;
			obj.transform.localScale = prop.scale;
		}

		PlaceCharacters();
	}

	void AddDeco(GameObject prefab, GameObject tileObj, Tile t)
	{
		if (prefab == null)
		{
			return;
		}

		GameObject deco = Instantiate(prefab);
		deco.transform.SetParent(tileObj.transform);
		deco.transform.localPosition = Vector3.zero;
		t.decos.Add(deco);
	}

	bool UsingDebugLevel()
	{
#if UNITY_EDITOR
		return useDebugMap;
#else
		return false;
#endif
	}

	LevelConfiguration GetLevelConfiguration(int i)
	{
		LevelConfiguration levelConfiguration = new LevelConfiguration();

		if (UsingDebugLevel())
		{
			return BuildLevelConfiguration(levelConfiguration, DebugConfiguration);
		}

		MapSetScriptableObject mapSet = Resources.Load<MapSetScriptableObject>($"MapSets/{FlowControl.mapSetName}");

		if (i == -1)
		{
			return BuildLevelConfiguration(levelConfiguration, "TestConfiguration");
		}

		return BuildLevelConfiguration(levelConfiguration, mapSet.configurations[i]);
	}

	LevelConfiguration BuildLevelConfiguration(LevelConfiguration levelConfiguration, string path)
	{
		string data = Resources.Load<TextAsset>($"Mapsets/Configurations/{path}").text;
		MapConfiguration mapConfiguration = JSONSerializer.Deserialize<MapConfiguration>(data);
		foreach (MapLocation playerLocation in mapConfiguration.player)
		{
			levelConfiguration.players.Add(
				new PositionConfiguration((Direction)playerLocation.direction, playerLocation.x, playerLocation.y));
		}
		foreach (NPCLocation enemy in mapConfiguration.enemies)
		{
			levelConfiguration.enemies.Add(
				new EnemyConfiguration(enemy.name, (Direction)enemy.location.direction,
				enemy.location.x, enemy.location.y));
		}
		if (!string.IsNullOrEmpty(mapConfiguration.mapMessageBody))
		{
			CombatSystemMessage.Instance.Show(mapConfiguration.mapMessageTitle, mapConfiguration.mapMessageBody);
		}
		lastMapFunc = mapConfiguration.preFightFunc;
		return levelConfiguration;
	}

	static bool IsLand(Tile tile) {
		return tile != null && !tile.tileScriptableObject.empty;
	}

	static bool IsWater(Tile tile) {
		return tile != null && tile.tileScriptableObject.empty;
	}

	static void SetTileEdges(TileGrid grid) {
		foreach (Tile tile in grid.tiles) {
			int x = tile.x;
			int y = tile.y;
			Tile north = grid.GetTile(x, y + 1);
			Tile south = grid.GetTile(x, y - 1);
			Tile west = grid.GetTile(x - 1, y);
			Tile east = grid.GetTile(x + 1, y);
			Vector4 exterior = Tile.FaceMask(north == null, south == null, west == null, east == null);

			if (IsWater(tile)) {
				bool landNorth = IsLand(north);
				bool landSouth = IsLand(south);
				bool landWest = IsLand(west);
				bool landEast = IsLand(east);
				tile.SetWaterFoam(
					landNorth, landSouth, landWest, landEast,
					!landNorth && !landEast && IsLand(grid.GetTile(x + 1, y + 1)),
					!landNorth && !landWest && IsLand(grid.GetTile(x - 1, y + 1)),
					!landSouth && !landEast && IsLand(grid.GetTile(x + 1, y - 1)),
					!landSouth && !landWest && IsLand(grid.GetTile(x - 1, y - 1)),
					exterior);
				tile.SetSkirt(exterior, Vector4.zero);
				WaterTileEdges.Apply(tile, exterior);
			} else {
				Vector4 banks = Tile.FaceMask(IsWater(north), IsWater(south), IsWater(west), IsWater(east));
				WaterTileEdges.Apply(tile, banks);
				tile.SetSkirt(exterior, banks);
			}
		}
	}
}

public class MapLocation
{
	public MapLocation(int x1, int y1, int d1)
	{
		x = x1;
		y = y1;
		direction = d1;
	}
	public int x;
	public int y;
	public int direction;
}

public class NPCLocation
{
	public NPCLocation(string n, int x1, int y1, int d1)
	{
		name = n;
		location = new MapLocation(x1, y1, d1);
	}
	public MapLocation location;
	public string name;
}

public class MapConfiguration
{
	public List<MapLocation> player = new List<MapLocation>();
	public List<NPCLocation> enemies = new List<NPCLocation>();
	public string mapMessageTitle;
	public string mapMessageBody;
	public string preFightFunc;
}
