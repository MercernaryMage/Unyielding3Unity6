using UnityEngine;

public class Isolated : StatusEffect
{
	GameObject effect;

	public override void Start()
	{
		base.Start();
		effect = Instantiate(BattleController.Instance.isolatedEffect);
		effect.transform.SetParent(character.token.transform);
		effect.transform.localPosition = new Vector3(0, 1.5f, -1);
	}

	public override void EffectBeingRemoved()
	{
		base.EffectBeingRemoved();
		effect.GetComponent<EffectMinder>().Stop();
	}

	public override void OnCharacterFinishedMoving(CharacterFinishedMovingMessage characterFinishedMovingMessage)
	{
		if (!Stalk.IsIsolated(character))
		{
			Destroy(this);
		}
	}

	public override string GetStatusEffectKey()
	{
		return "Isolated";
	}
}
