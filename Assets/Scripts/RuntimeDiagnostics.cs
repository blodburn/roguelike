using UnityEngine;
using System.IO;

public class RuntimeDiagnostics : MonoBehaviour
{
    private string logPath;
    private Transform player;
    private Camera cam;
    private Animator anim;
    private float lastLogTime;

    void Start()
    {
        logPath = Path.Combine(Application.dataPath, "runtime_log.txt");
        player = GameObject.Find("Player")?.transform;
        cam = Camera.main;
        anim = player?.GetComponentInChildren<Animator>();
        
        File.WriteAllText(logPath, $"--- Game Start: {System.DateTime.Now} ---\n");
        LogState("START");
    }

    void Update()
    {
        if (Time.time - lastLogTime > 0.5f)
        {
            LogState("UPDATE");
            lastLogTime = Time.time;
        }
    }

    void LogState(string tag)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine($"[{Time.time:F2}] [{tag}]");
        
        if (player)
        {
            sb.AppendLine($"Player Pos: {player.position}");
            sb.AppendLine($"Player Rot: {player.eulerAngles}");
        }
        else
        {
            sb.AppendLine("Player: NULL");
        }

        if (cam)
        {
            sb.AppendLine($"Camera Pos: {cam.transform.position}");
            sb.AppendLine($"Camera Rot: {cam.transform.eulerAngles}");
        }
        else
        {
            sb.AppendLine("Camera: NULL");
        }

        if (anim)
        {
            AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);
            sb.AppendLine($"Anim Speed: {anim.speed}");
            sb.AppendLine($"Anim State Hash: {state.shortNameHash}");
            sb.AppendLine($"Anim NormTime: {state.normalizedTime}");
            sb.AppendLine($"Anim Loop: {state.loop}");
        }
        else
        {
            sb.AppendLine("Animator: NULL");
        }

        try {
            sb.AppendLine($"Input H: {Input.GetAxis("Horizontal")} V: {Input.GetAxis("Vertical")}");
        } catch {
            sb.AppendLine("Input: Legacy Error");
        }
        
        sb.AppendLine("----------------");
        
        File.AppendAllText(logPath, sb.ToString());
    }
}
