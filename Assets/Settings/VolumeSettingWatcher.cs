using UnityEngine;

public class VolumeSettingWatcher : MonoBehaviour
{
	public void VolumeChanged()
	{
		SoundManager.Instance.UpdateMasterVolume(SettingDefinitions.GetSettingValueFloat("Master Volume"));
		SoundManager.Instance.UpdateMusicVolume(SettingDefinitions.GetSettingValueFloat("Music Volume"));
		SoundManager.Instance.UpdateSoundEffectVolume(SettingDefinitions.GetSettingValueFloat("Sound Effect Volume"));
	}
}
