using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Unity.VisualScripting.Member;

public class SoundManager : Singleton<SoundManager>
{
	class PlayingSource
	{
		public float clipVolume;
		public AudioSource audioSource;
	}

	Dictionary<string, AudioSource> effectSources = new Dictionary<string, AudioSource>();

	PlayingSource track1 = new PlayingSource();
	PlayingSource track2 = new PlayingSource();
	bool track1IsPlaying = false;

	float masterVolume = 1;
	float soundEffectVolume = 1;
	float musicVolume = 1;

	private void Awake()
	{
		track1.audioSource = gameObject.AddComponent<AudioSource>();
		track2.audioSource = gameObject.AddComponent<AudioSource>();

		masterVolume = SettingDefinitions.GetSettingValueFloat("Master Volume");
		musicVolume = SettingDefinitions.GetSettingValueFloat("Music Volume");
		soundEffectVolume = SettingDefinitions.GetSettingValueFloat("Sound Effect Volume");
	}

	public void PlaySong(string songName)
	{
		if (track1IsPlaying)
		{
			track1IsPlaying = false;
			SoundScriptableObject soundScriptableObject = SoundRepository.Instance.GetClip(songName);
			track2.audioSource.clip = soundScriptableObject.clip;
			track2.clipVolume = soundScriptableObject.volume;
			track2.audioSource.volume = soundScriptableObject.volume * masterVolume * musicVolume;
			FadeIn(track2.audioSource);
			FadeOut(track1.audioSource);
			track2.audioSource.Play();
		}
		else
		{
			track1IsPlaying = true;
			SoundScriptableObject soundScriptableObject = SoundRepository.Instance.GetClip(songName);
			track1.audioSource.clip = soundScriptableObject.clip;
			track1.audioSource.volume = soundScriptableObject.volume * masterVolume * musicVolume;
			track1.clipVolume = soundScriptableObject.volume;
			FadeOut(track2.audioSource);
			FadeIn(track1.audioSource);
			track1.audioSource.Play();
		}
	}

	void FadeIn(AudioSource a)
	{
		SoundLerp soundLerp = a.gameObject.AddComponent<SoundLerp>();
		soundLerp.v0 = 0;
		soundLerp.v1 = 1 * a.volume;
		soundLerp.runTime = 2;
		soundLerp.source = a;
		soundLerp.Init();
	}

	void FadeOut(AudioSource a)
	{
		SoundLerp soundLerp = a.gameObject.AddComponent<SoundLerp>();
		soundLerp.v0 = 1 * a.volume;
		soundLerp.v1 = 0;
		soundLerp.runTime = 2;
		soundLerp.source = a;
		soundLerp.Init();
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
		source.volume = soundScriptableObject.volume * masterVolume * soundEffectVolume;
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

	public void UpdateMasterVolume(float newMasterVolume)
	{
		masterVolume = newMasterVolume;
		UpdateVolume();
	}

	public void UpdateMusicVolume(float newMusicVolume)
	{
		soundEffectVolume = newMusicVolume;
		UpdateVolume();
	}

	public void UpdateSoundEffectVolume(float newSoundVolume)
	{
		soundEffectVolume = newSoundVolume;
		UpdateVolume();
	}


	public void UpdateVolume()
	{
		if (track1IsPlaying)
		{
			track1.audioSource.volume = track1.clipVolume * masterVolume * musicVolume;
			track2.audioSource.volume = 0;
		}
		else
		{
			track1.audioSource.volume = 0;
			track2.audioSource.volume = track2.clipVolume * masterVolume * musicVolume;
		}
		//Hey, we aren't updating the sound effects here.  In theory we should but
		//why we do have a sound effect that would be playing right now when we are
		//changing this?
	}

	public bool SongIsReadyToSwitch()
	{
		if (track1IsPlaying)
		{
			if (track1.audioSource.time + 1 > track1.audioSource.clip.length)
			{
				return true;
			}
		}
		else
		{
			if (track2.audioSource.time + 1 > track2.audioSource.clip.length)
			{
				return true;
			}
		}
		return false;
	}
}
