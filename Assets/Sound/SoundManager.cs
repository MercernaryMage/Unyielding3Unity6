using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Unity.VisualScripting.Member;

public class SoundManager : Singleton<SoundManager>
{
	Dictionary<string, AudioSource> effectSources = new Dictionary<string, AudioSource>();

	AudioSource track1;
	AudioSource track2;
	bool track1IsPlaying = false;

	private void Awake()
	{
		track1 = gameObject.AddComponent<AudioSource>();
		track2 = gameObject.AddComponent<AudioSource>();
	}

	public void PlaySong(string songName)
	{
		if (track1IsPlaying)
		{
			track1IsPlaying = false;
			SoundScriptableObject soundScriptableObject = SoundRepository.Instance.GetClip(songName);
			track2.clip = soundScriptableObject.clip;
			track2.volume = soundScriptableObject.volume;
			FadeIn(track2);
			FadeOut(track1);
			track2.Play();
		}
		else
		{
			track1IsPlaying = true;
			SoundScriptableObject soundScriptableObject = SoundRepository.Instance.GetClip(songName);
			track1.clip = soundScriptableObject.clip;
			track1.volume = soundScriptableObject.volume;
			FadeOut(track2);
			FadeIn(track1);
			track1.Play();
		}
	}

	void FadeIn(AudioSource a)
	{
		SoundLerp soundLerp = a.gameObject.AddComponent<SoundLerp>();
		soundLerp.v0 = 0;
		soundLerp.v1 = 1 * a.volume;
		soundLerp.runTime = 2;
		soundLerp.Init();
		soundLerp.source = a;
	}

	void FadeOut(AudioSource a)
	{
		SoundLerp soundLerp = a.gameObject.AddComponent<SoundLerp>();
		soundLerp.v0 = 1 * a.volume;
		soundLerp.v1 = 0;
		soundLerp.runTime = 2;
		soundLerp.Init();
		soundLerp.source = a;
	}

	public void PlaySound(string soundName)
	{
		if (effectSources.ContainsKey(soundName))
		{
			return;
		}
		AudioSource source = gameObject.AddComponent<AudioSource>();
		SoundScriptableObject soundScriptableObject = SoundRepository.Instance.GetClip(soundName);
		source.clip = soundScriptableObject.clip;
		source.volume = soundScriptableObject.volume;
		source.Play();
		effectSources.Add(soundName, source);
	}

	public void Update()
	{
		List<string> keys = effectSources.Keys.ToList();
		for (int i = 0; i < keys.Count; ++i)
		{
			if (effectSources.ContainsKey(keys[i]) && !effectSources[keys[i]].isPlaying)
			{
				Destroy(effectSources[keys[i]]);
				effectSources.Remove(keys[i]);
				--i;
			}
		}
	}

	public bool SongIsReadyToSwitch()
	{
		if (track1IsPlaying)
		{
			if (track1.time + 1 > track1.clip.length)
			{
				return true;
			}
		}
		else
		{
			if (track2.time + 1 > track2.clip.length)
			{
				return true;
			}
		}
		return false;
	}
}
