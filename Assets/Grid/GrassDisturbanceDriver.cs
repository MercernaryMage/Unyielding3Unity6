using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class GrassDisturbanceDriver : MonoBehaviour
{
	const int MaxDisturbers = 16;
	const float CharacterRadius = 0.65f;
	const float MaxWakeLength = 0.95f;
	const float WakeLag = 0.11f;
	const float WakeRecovery = 0.2f;
	const float MinimumWakeSpeed = 0.15f;
	const float TeleportDistance = 1.25f;

	static readonly int CountId = Shader.PropertyToID("_GrassDisturberCount");
	static readonly int PositionRadiusId = Shader.PropertyToID("_GrassDisturberPositionRadius");
	static readonly int TrailStrengthId = Shader.PropertyToID("_GrassDisturberTrailStrength");
	static readonly HashSet<GrassDisturber> additionalDisturbers = new();
	static GrassDisturbanceDriver activeDriver;

	readonly Candidate[] candidates = new Candidate[MaxDisturbers];
	readonly Vector4[] positionRadius = new Vector4[MaxDisturbers];
	readonly Vector4[] trailStrength = new Vector4[MaxDisturbers];
	MotionSample[] previousSamples = new MotionSample[MaxDisturbers];
	MotionSample[] nextSamples = new MotionSample[MaxDisturbers];
	int previousCount;
	int candidateCount;
	BattleController battle;

	struct Candidate
	{
		public Transform Source;
		public Vector3 Position;
		public float Radius;
		public float ViewDistance;
	}

	struct MotionSample
	{
		public Transform Source;
		public Vector3 Position;
		public Vector3 Trail;
		public float Strength;
	}

	public void Initialize(BattleController battleController)
	{
		battle = battleController;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	static void ResetShaderState()
	{
		activeDriver = null;
		additionalDisturbers.Clear();
		Shader.SetGlobalInteger(CountId, 0);
	}

	void OnEnable()
	{
		activeDriver = this;
		Shader.SetGlobalInteger(CountId, 0);
	}

	void OnDisable()
	{
		Array.Clear(previousSamples, 0, previousCount);
		previousCount = 0;
		if (activeDriver == this)
		{
			activeDriver = null;
			Shader.SetGlobalInteger(CountId, 0);
		}
	}

	internal static void Register(GrassDisturber disturber)
	{
		additionalDisturbers.Add(disturber);
	}

	internal static void Unregister(GrassDisturber disturber)
	{
		additionalDisturbers.Remove(disturber);
		ResetHistory(disturber.Footprint);
	}

	internal static void ResetHistory(Transform source)
	{
		if (activeDriver == null)
		{
			return;
		}

		int index = activeDriver.FindPreviousSample(source);
		if (index >= 0)
		{
			activeDriver.previousSamples[index] = default;
		}
	}

	void LateUpdate()
	{
		if (activeDriver != this)
		{
			return;
		}

		Camera camera = Camera.main;
		if (battle != null)
		{
			CollectCharacters(battle.heroes, camera);
			CollectCharacters(battle.enemies, camera);
		}

		foreach (GrassDisturber disturber in additionalDisturbers)
		{
			if (disturber != null && disturber.gameObject.scene == gameObject.scene)
			{
				Collect(disturber.Footprint, disturber.Radius, camera);
			}
		}

		float deltaTime = Time.deltaTime;
		float wakeBlend = 1f - Mathf.Exp(-deltaTime / WakeLag);
		for (int i = 0; i < candidateCount; i++)
		{
			Candidate candidate = candidates[i];
			MotionSample sample = UpdateWake(candidate, deltaTime, wakeBlend);
			nextSamples[i] = sample;
			positionRadius[i] = new Vector4(sample.Position.x, sample.Position.y, sample.Position.z, candidate.Radius);
			trailStrength[i] = new Vector4(sample.Trail.x, sample.Trail.y, sample.Trail.z, sample.Strength);
		}

		if (candidateCount > 0)
		{
			Shader.SetGlobalVectorArray(PositionRadiusId, positionRadius);
			Shader.SetGlobalVectorArray(TrailStrengthId, trailStrength);
		}
		Shader.SetGlobalInteger(CountId, candidateCount);

		Array.Clear(previousSamples, 0, previousCount);
		(previousSamples, nextSamples) = (nextSamples, previousSamples);
		previousCount = candidateCount;
		Array.Clear(candidates, 0, candidateCount);
		candidateCount = 0;
	}

	void CollectCharacters(List<Character> characters, Camera camera)
	{
		if (characters == null)
		{
			return;
		}

		foreach (Character character in characters)
		{
			if (character == null || !character.alive || character.token == null || !character.token.isActiveAndEnabled)
			{
				continue;
			}

			int size = character.characterDefinition != null ? character.characterDefinition.size : 1;
			Collect(character.token.transform, CharacterRadius * Mathf.Max(1, size), camera);
		}
	}

	void Collect(Transform source, float radius, Camera camera)
	{
		Vector3 position = source.position;
		float viewDistance = 0f;
		if (camera != null)
		{
			Vector3 view = camera.WorldToViewportPoint(position);
			viewDistance = view.z < 0f ? float.PositiveInfinity : new Vector2(view.x - 0.5f, view.y - 0.5f).sqrMagnitude;
		}

		int farthest = 0;
		for (int i = 0; i < candidateCount; i++)
		{
			if (candidates[i].Source == source)
			{
				return;
			}
			if (candidates[i].ViewDistance > candidates[farthest].ViewDistance)
			{
				farthest = i;
			}
		}

		Candidate candidate = new Candidate { Source = source, Position = position, Radius = radius, ViewDistance = viewDistance };
		if (candidateCount < MaxDisturbers)
		{
			candidates[candidateCount++] = candidate;
		}
		else if (viewDistance < candidates[farthest].ViewDistance)
		{
			candidates[farthest] = candidate;
		}
	}

	MotionSample UpdateWake(Candidate candidate, float deltaTime, float wakeBlend)
	{
		Vector3 position = candidate.Position;
		MotionSample sample = new MotionSample { Source = candidate.Source, Position = position, Trail = position };
		int index = FindPreviousSample(candidate.Source);
		if (index < 0)
		{
			return sample;
		}

		MotionSample previous = previousSamples[index];
		Vector3 step = position - previous.Position;
		if (step.sqrMagnitude > TeleportDistance * TeleportDistance)
		{
			return sample;
		}

		Vector3 wakeOffset = (previous.Trail - position) * (1f - wakeBlend);
		sample.Trail += Vector3.ClampMagnitude(wakeOffset, MaxWakeLength);
		float horizontalStep = new Vector2(step.x, step.z).magnitude;
		float targetStrength = horizontalStep > MinimumWakeSpeed * deltaTime ? 1f : 0f;
		float strengthRate = targetStrength > 0f ? 2f / WakeRecovery : 1f / WakeRecovery;
		sample.Strength = Mathf.MoveTowards(previous.Strength, targetStrength, deltaTime * strengthRate);
		return sample;
	}

	int FindPreviousSample(Transform source)
	{
		for (int i = 0; i < previousCount; i++)
		{
			if (previousSamples[i].Source == source)
			{
				return i;
			}
		}
		return -1;
	}
}
