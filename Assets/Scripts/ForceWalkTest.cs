using UnityEngine;

public class ForceWalkTest : MonoBehaviour
{
    private void Update()
    {
        // W 키를 누르면 강제로 Walk 활성화
        if (Input.GetKeyDown(KeyCode.W))
        {
            Transform modelIdle = transform.Find("Model_Idle");
            Transform modelWalk = transform.Find("Model_Walk");
            
            if (modelIdle) modelIdle.gameObject.SetActive(false);
            if (modelWalk) modelWalk.gameObject.SetActive(true);
            
            Debug.Log("[ForceWalk] Walk activated! Idle deactivated!");
        }
        
        // Q 키를 누르면 다시 Idle로
        if (Input.GetKeyDown(KeyCode.Q))
        {
            Transform modelIdle = transform.Find("Model_Idle");
            Transform modelWalk = transform.Find("Model_Walk");
            
            if (modelIdle) modelIdle.gameObject.SetActive(true);
            if (modelWalk) modelWalk.gameObject.SetActive(false);
            
            Debug.Log("[ForceWalk] Idle activated! Walk deactivated!");
        }
    }
}
