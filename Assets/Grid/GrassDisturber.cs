using UnityEngine;

[DisallowMultipleComponent]
public sealed class GrassDisturber : MonoBehaviour
{
	[SerializeField, Tooltip("Ground contact point. Uses this object's transform when empty.")]
	Transform footprint;
	[SerializeField, Min(0.05f)] float radius = 0.65f;

	internal Transform Footprint => footprint != null ? footprint : transform;
	internal float Radius => Mathf.Max(0.05f, radius);

	void OnEnable()
	{
		GrassDisturbanceDriver.Register(this);
	}

	void OnDisable()
	{
		GrassDisturbanceDriver.Unregister(this);
	}

	public void ResetMotion()
	{
		GrassDisturbanceDriver.ResetHistory(Footprint);
	}
}
