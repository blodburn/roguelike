using UnityEngine;

// Legacy Animation (Animation 컴포넌트) 전용: 키를 누르는 동안 기본 클립 재생,
// 키를 떼면 0프레임 포즈로 되감아 고정.
[RequireComponent(typeof(Animation))]
public class LegacyWalkAuto : MonoBehaviour
{
    private Animation anim;
    private AnimationState clip;

    private void Awake()
    {
        anim = GetComponent<Animation>();

        // Animation 컴포넌트에 등록된 첫 번째 클립을 기본으로 사용
        foreach (AnimationState st in anim)
        {
            clip = st;
            break;
        }

        if (clip == null)
        {
            Debug.LogError("[LegacyWalkAuto] Animation 컴포넌트에 클립이 없습니다. Inspector의 Animation 슬롯/Animations 리스트를 확인하세요.");
            return;
        }

        // 걷기 클립은 보통 루프가 자연스러움
        clip.wrapMode = WrapMode.Loop;

        // 시작 포즈로 고정 (플레이 전 미리 샘플)
        ResetPose();
    }

    private void Update()
    {
        if (clip == null) return;

        bool walkingKey =
            Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) ||
            Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D) ||
            Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.LeftArrow) ||
            Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.RightArrow);

        if (walkingKey)
        {
            if (!anim.IsPlaying(clip.name))
                anim.Play(clip.name);
        }
        else
        {
            // 멈추고 시작 포즈로 되감아 고정
            anim.Stop();
            ResetPose();
        }
    }

    private void ResetPose()
    {
        if (clip == null) return;

        clip.normalizedTime = 0f;
        anim.Play(clip.name);
        anim.Sample();
        anim.Stop();
    }
}
