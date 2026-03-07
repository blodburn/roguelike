using UnityEngine;

public class RedBoxVerifier : MonoBehaviour
{
    private void OnGUI()
    {
        GUI.color = Color.red;
        GUI.Box(new Rect(Screen.width / 2 - 100, Screen.height / 2 - 100, 200, 200), "RED BOX VISIBLE?");
    }
}
