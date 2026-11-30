using UnityEngine;
using UnityEngine.SceneManagement;

public class WarningScreenScript : MonoBehaviour
{
	public string LoadScene;

	private void Update()
	{
		if (Input.anyKeyDown || MobileInput.AnyTouchDown || Input.touchCount > 0)
		{
			SceneManager.LoadScene(LoadScene);
		}
	}
}
