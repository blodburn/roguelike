using UnityEngine;

public class YachaInputAnim : MonoBehaviour
{
    Animator anim;

    void Awake()
    {
        anim = GetComponentInChildren<Animator>(); // 자식에 Animator가 있어도 잡힘
    }

    void Update()
    {
        bool walking = Input.GetKey(KeyCode.W);
        if (anim) anim.SetBool("isWalking", walking);
    }
}