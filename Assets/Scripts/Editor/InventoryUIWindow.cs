#if UNITY_EDITOR
using Player;
using UI;
using UnityEditor;
using UnityEngine;

public class InventoryUIWindow : EditorWindow
{
    private const string WindowTitle = "Inventory UI";
    private Vector2 _scroll;

    [MenuItem("Tools/SAMSARA/Inventory UI")]
    public static void Open()
    {
        GetWindow<InventoryUIWindow>(WindowTitle);
    }

    private void OnGUI()
    {
        Canvas inventoryCanvas = SetupInventoryUI.FindInventoryCanvas();
        InventoryUI inventoryUi = SetupInventoryUI.FindInventoryUiComponent();
        GameObject player = SetupInventoryUI.FindPlayerObject();
        PlayerInventoryRuntime inventoryRuntime = player != null ? player.GetComponent<PlayerInventoryRuntime>() : null;

        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField(WindowTitle, EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "이 창은 인벤토리 UI를 처음 만들거나, 이미 있는 인벤토리 UI가 플레이어에 제대로 연결돼 있는지 확인할 때 쓰는 작업 창입니다.\n\n" +
            "이 창에서 할 일:\n" +
            "1. 인벤토리 레이아웃 생성\n" +
            "2. Player에 Inventory Runtime 연결\n" +
            "3. 연결 상태 확인 후 Play에서 I 키로 테스트",
            MessageType.Info);

        DrawGuidedSetupSection(inventoryCanvas, inventoryUi, player, inventoryRuntime);
        EditorGUILayout.Space(6f);
        DrawStatusSection(inventoryCanvas, inventoryUi, player, inventoryRuntime);
        EditorGUILayout.Space(6f);
        DrawActionSection(inventoryCanvas, inventoryUi, player, inventoryRuntime);
        EditorGUILayout.Space(6f);
        DrawReferenceSection(inventoryCanvas, inventoryUi, player, inventoryRuntime);
        EditorGUILayout.EndScrollView();
    }

    private static void DrawGuidedSetupSection(
        Canvas inventoryCanvas,
        InventoryUI inventoryUi,
        GameObject player,
        PlayerInventoryRuntime inventoryRuntime)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Guided Setup", EditorStyles.boldLabel);

        if (inventoryCanvas == null || inventoryUi == null)
        {
            EditorGUILayout.HelpBox("인벤토리 UI 레이아웃이 아직 없습니다. 먼저 레이아웃을 생성하세요.", MessageType.Warning);
            if (GUILayout.Button("Step 1. Create Inventory Layout", GUILayout.Height(30f)))
                SetupInventoryUI.Run();
        }
        else if (player == null)
        {
            EditorGUILayout.HelpBox("씬에서 Player 오브젝트를 찾지 못했습니다. Player를 먼저 준비한 뒤 다시 연결하세요.", MessageType.Warning);
            if (GUILayout.Button("Select Inventory UI", GUILayout.Height(24f)))
                SelectAndPing(inventoryUi);
        }
        else if (inventoryRuntime == null)
        {
            EditorGUILayout.HelpBox("인벤토리 UI는 준비됐지만 PlayerInventoryRuntime이 아직 Player에 붙어 있지 않습니다.", MessageType.Warning);
            if (GUILayout.Button("Step 2. Add PlayerInventoryRuntime To Player", GUILayout.Height(30f)))
                SetupInventoryUI.EnsurePlayerInventoryRuntime(player);
        }
        else
        {
            EditorGUILayout.HelpBox("설정이 준비됐습니다. 이제 Play 모드에서 I 키를 눌러 인벤토리 UI를 확인하면 됩니다.", MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select Inventory UI", GUILayout.Height(24f)))
                SelectAndPing(inventoryUi);
            if (GUILayout.Button("Select Player", GUILayout.Height(24f)))
                SelectAndPing(player);
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndVertical();
    }

    private static void DrawStatusSection(
        Canvas inventoryCanvas,
        InventoryUI inventoryUi,
        GameObject player,
        PlayerInventoryRuntime inventoryRuntime)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Scene Status", EditorStyles.boldLabel);
        DrawStatusRow("InventoryCanvas", inventoryCanvas != null, inventoryCanvas != null ? inventoryCanvas.name : "없음");
        DrawStatusRow("InventoryUI", inventoryUi != null, inventoryUi != null ? inventoryUi.name : "없음");
        DrawStatusRow("Player", player != null, player != null ? player.name : "없음");
        DrawStatusRow("PlayerInventoryRuntime", inventoryRuntime != null, inventoryRuntime != null ? "연결됨" : "없음");
        EditorGUILayout.EndVertical();
    }

    private static void DrawActionSection(
        Canvas inventoryCanvas,
        InventoryUI inventoryUi,
        GameObject player,
        PlayerInventoryRuntime inventoryRuntime)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Quick Actions", EditorStyles.boldLabel);

        if (GUILayout.Button(inventoryUi == null ? "Create Inventory Layout" : "Create / Refresh Inventory Layout", GUILayout.Height(28f)))
        {
            SetupInventoryUI.Run();
        }

        using (new EditorGUI.DisabledScope(player == null))
        {
            if (GUILayout.Button(inventoryRuntime == null ? "Add PlayerInventoryRuntime To Player" : "Ensure PlayerInventoryRuntime", GUILayout.Height(24f)))
                SetupInventoryUI.EnsurePlayerInventoryRuntime(player);
        }

        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(inventoryCanvas == null))
        {
            if (GUILayout.Button("Select Inventory Canvas"))
                SelectAndPing(inventoryCanvas);
        }

        using (new EditorGUI.DisabledScope(inventoryUi == null))
        {
            if (GUILayout.Button("Select Inventory UI"))
                SelectAndPing(inventoryUi);
        }

        using (new EditorGUI.DisabledScope(player == null))
        {
            if (GUILayout.Button("Select Player"))
                SelectAndPing(player);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    private static void DrawReferenceSection(
        Canvas inventoryCanvas,
        InventoryUI inventoryUi,
        GameObject player,
        PlayerInventoryRuntime inventoryRuntime)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Resolved References", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("Inventory Canvas", inventoryCanvas, typeof(Canvas), true);
            EditorGUILayout.ObjectField("Inventory UI", inventoryUi, typeof(InventoryUI), true);
            EditorGUILayout.ObjectField("Player", player, typeof(GameObject), true);
            EditorGUILayout.ObjectField("Player Inventory Runtime", inventoryRuntime, typeof(PlayerInventoryRuntime), true);
        }

        if (inventoryUi != null)
        {
            SerializedObject so = new SerializedObject(inventoryUi);
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Inventory UI Wiring", EditorStyles.miniBoldLabel);
            DrawStatusRow("Inventory Panel", so.FindProperty("inventoryPanel")?.objectReferenceValue != null, "토글 패널");
            DrawStatusRow("Inventory Grid", so.FindProperty("inventoryGrid")?.objectReferenceValue != null, "슬롯 그리드");
            DrawStatusRow("Equipment Container", so.FindProperty("equipmentContainer")?.objectReferenceValue != null, "장비 슬롯 영역");
            DrawStatusRow("Detail Panel", so.FindProperty("detailPanel")?.objectReferenceValue != null, "아이템 상세");
        }

        EditorGUILayout.EndVertical();
    }

    private static void DrawStatusRow(string label, bool ok, string detail)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(label, GUILayout.Width(170f));
            Color previous = GUI.color;
            GUI.color = ok ? new Color(0.55f, 0.9f, 0.55f) : new Color(1f, 0.75f, 0.4f);
            GUILayout.Label(ok ? "Ready" : "Missing", EditorStyles.miniBoldLabel, GUILayout.Width(60f));
            GUI.color = previous;
            GUILayout.Label(detail, EditorStyles.miniLabel);
        }
    }

    private static void SelectAndPing(Object target)
    {
        Selection.activeObject = target;
        EditorGUIUtility.PingObject(target);
    }
}
#endif
