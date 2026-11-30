using System.Collections.Generic;
using UnityEngine;

public class MusicPlayer : MonoBehaviour
{
    public List<SoundScriptableObject> musicList;
	int index;

	void Start()
	{
		SoundManager.Instance.PlaySong(musicList[0].name);
	}

	private void Update()
	{
		if (SoundManager.Instance.SongIsReadyToSwitch())
		{
			index = (index + 1) % musicList.Count;
			SoundManager.Instance.PlaySong(musicList[index].name);
		}
	}
}
