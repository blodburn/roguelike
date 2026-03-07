using UnityEngine;

// Mecanim(Animator)용: WASD/방향키 입력이 있으면 isWalking=true
// Animator Controller에 bool 파라미터 "isWalking"을 만들어서 전이에 사용하세요.
[RequireComponent(typeof(Animator))]
public class MecanimWalkInput : MonoBehaviour
{
    [SerializeField] private string walkingBool = "isWalking";

    private Animator anim;
    private int walkingHash;

    private void Awake()
    {
        anim = GetComponent<Animator>();
        walkingHash = Animator.StringToHash(walkingBool);
    }

    private void Update()
    {
        bool walkingKey =
            Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) ||
            Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D) ||
            Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.LeftArrow) ||
            Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.RightArrow);

        anim.SetBool(walkingHash, walkingKey);
    }
}
