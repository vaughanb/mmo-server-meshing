using UnityEngine;

namespace MultiplayerARPG
{
    /// <summary>
    /// Switches its object off in web builds. Made for Quit buttons: <c>Application.Quit</c>
    /// does nothing in a browser, so the button would do nothing there.
    /// </summary>
    public class HideInWebBuilds : MonoBehaviour
    {
        private void Awake()
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer)
                gameObject.SetActive(false);
        }
    }
}
