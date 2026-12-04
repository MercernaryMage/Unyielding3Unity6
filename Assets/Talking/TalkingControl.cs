using System.Collections.Generic;
using System.Security.Cryptography.X509Certificates;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class TalkingControl : SceneSingleton<TalkingControl>
{
	public string storyName;

	public TextMeshProUGUI characterNameText;
	public TextMeshProUGUI mainText;
	public List<Image> characters;
	int currentCharacterIndex;
	public bool cameFromCombat;
	public AssetBundle bundle;

	Color speakingColor = Color.white;
	Color silentColor = new Color(.7f, .7f, .7f);

	TalkingScene currentScene;

	Dictionary<string, int> speakers = new Dictionary<string, int>
	{
		{ "Lenette", 0 },
		{ "Dane", 2 },
		{ "David", 1 },
		{ "Cotton", 3 }
	};

	private void Start()
	{
		string className = storyName;
		System.Type sceneType = typeof(TalkingScene).Assembly.GetType("TalkingScenes." + className);
		currentScene = (TalkingScene)System.Activator.CreateInstance(sceneType);
 		currentScene.RunCodePrep();
 		Pump();
	}

	public void SetSpeaker(string characterName)
	{
		int index = speakers[characterName];
		FadeCharacterOut(currentCharacterIndex);
		currentCharacterIndex = index;
		FadeCharacterIn(currentCharacterIndex);
		characterNameText.text = characterName;
	}

	public void SetText(string text)
	{
		mainText.text = text;
	}

	public void HideCharacter(string characterName)
	{
		int index = speakers[characterName];
		characters[index].enabled = false;
	}

	public void FadeCharacterOut(int index)
	{
		ColorLerp colorLerp = characters[index].AddComponent<ColorLerp>();
		colorLerp.runTime = .3f;
		colorLerp.c0 = speakingColor;
		colorLerp.c1 = silentColor;
		colorLerp.image = characters[index];
		colorLerp.Init();
	}

	public void FadeCharacterIn(int index)
	{
		ColorLerp colorLerp = characters[index].AddComponent<ColorLerp>();
		colorLerp.runTime = .3f;
		colorLerp.c0 = silentColor;
		colorLerp.c1 = speakingColor;
		colorLerp.image = characters[index];
		colorLerp.Init();
	}

	void Pump()
	{
		if (currentScene != null)
		{
			bool more = currentScene.Pump();
			if (!more)
			{
				Destroy(gameObject);
				if (cameFromCombat)
				{
					BattleController.Instance.StartFightAfterStory();
				}
				bundle.UnloadAsync(false);
			}
		}
	}

	public void Update()
	{
		if (Input.GetMouseButtonDown(0))
		{
			Pump();
		}
	}
}
