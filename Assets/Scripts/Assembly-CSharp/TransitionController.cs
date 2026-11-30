using System.Collections;
using UnityEngine;

public class TransitionController : MonoBehaviour
{
	public AudioSource music;

	public AudioSource school;

	public GameControllerScript gc;

	public bool isStarted;

	public Camera pCam;

	public AnimationCurve fovCurve;

	public Color baseTargetColor = new Color(0.5f, 0f, 0f, 1f);

	private void Update()
	{
		if (gc.spoopMode && !isStarted)
		{
			isStarted = true;
			school.Stop();
			music.Play();
			StartCoroutine(TransitionRoutine(1f));
		}
	}

	private IEnumerator TransitionRoutine(float duration)
	{
		float elapsed = 0f;
		Color startColor = RenderSettings.ambientLight;
		float startFOV = pCam.fieldOfView;
		Color targetColor = baseTargetColor;
		float targetFOV = 145f;
		while (elapsed < duration)
		{
			float num = elapsed / duration;
			float t = fovCurve.Evaluate(num);
			pCam.fieldOfView = Mathf.Lerp(startFOV, targetFOV, t);
			RenderSettings.ambientLight = Color.Lerp(startColor, targetColor, num);
			elapsed += Time.deltaTime;
			yield return null;
		}
		pCam.fieldOfView = targetFOV;
		RenderSettings.ambientLight = targetColor;
	}
}
