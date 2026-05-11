#if UNITY_EDITOR
using Combat;
using Items;
using Player;
using UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor utility: builds the InventoryUI scene hierarchy under the existing Canvas
/// (or creates a new one) and wires all Inspector references on the InventoryUI component.
///
/// Menu: Tools / SAMSARA / Internal / Rebuild Inventory UI Layout
/// </summary>
public static class SetupInventoryUI
{
    // ─────────────────────────────────────────────────────────────────────────
    // Entry point
    // ─────────────────────────────────────────────────────────────────────────

    [MenuItem("Tools/SAMSARA/Internal/Rebuild Inventory UI Layout")]
    public static void Run()
    {
        // ── 1. Find or create Canvas ─────────────────────────────────────────
        Canvas canvas = FindOrCreateCanvas();

        // ── 2. Build hierarchy ───────────────────────────────────────────────

        // Root: InventoryUI (holds InventoryUI component)
        GameObject inventoryUIGO = GetOrCreateChild(canvas.transform, "InventoryUI");
        SetupRectTransform(inventoryUIGO, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // InventoryPanel (the outer toggleable panel)
        GameObject inventoryPanel = GetOrCreateChild(inventoryUIGO.transform, "InventoryPanel");
        SetupRectTransform(inventoryPanel, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero);
        EnsureImage(inventoryPanel, new Color(0.05f, 0.05f, 0.1f, 0.92f));

        // ── InventoryGrid (inside InventoryPanel, left area) ─────────────────
        GameObject inventoryGrid = GetOrCreateChild(inventoryPanel.transform, "InventoryGrid");
        SetupRectTransform(inventoryGrid, new Vector2(0f, 0.35f), new Vector2(0.55f, 1f), Vector2.zero, Vector2.zero);
        {
            GridLayoutGroup glg = inventoryGrid.GetComponent<GridLayoutGroup>()
                                  ?? inventoryGrid.AddComponent<GridLayoutGroup>();
            glg.cellSize        = new Vector2(64f, 64f);
            glg.spacing         = new Vector2(4f, 4f);
            glg.padding         = new RectOffset(8, 8, 8, 8);
            glg.startCorner     = GridLayoutGroup.Corner.UpperLeft;
            glg.startAxis       = GridLayoutGroup.Axis.Horizontal;
            glg.childAlignment  = TextAnchor.UpperLeft;
            glg.constraint      = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 5;
        }

        // ── EquipmentPanel (inside InventoryPanel, right area) ───────────────
        GameObject equipmentPanel = GetOrCreateChild(inventoryPanel.transform, "EquipmentPanel");
        SetupRectTransform(equipmentPanel, new Vector2(0.57f, 0.35f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
        EnsureImage(equipmentPanel, new Color(0.07f, 0.07f, 0.14f, 0.85f));

        // EquipmentContainer (vertical stack inside EquipmentPanel)
        GameObject equipmentContainer = GetOrCreateChild(equipmentPanel.transform, "EquipmentContainer");
        SetupRectTransform(equipmentContainer, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        {
            VerticalLayoutGroup vlg = equipmentContainer.GetComponent<VerticalLayoutGroup>()
                                      ?? equipmentContainer.AddComponent<VerticalLayoutGroup>();
            vlg.childAlignment           = TextAnchor.UpperCenter;
            vlg.childControlWidth        = true;
            vlg.childControlHeight       = false;
            vlg.childForceExpandWidth    = true;
            vlg.childForceExpandHeight   = false;
            vlg.spacing                  = 6f;
            vlg.padding                  = new RectOffset(8, 8, 8, 8);
        }

        // ── DetailPanel (bottom strip inside InventoryPanel) ─────────────────
        GameObject detailPanel = GetOrCreateChild(inventoryPanel.transform, "DetailPanel");
        SetupRectTransform(detailPanel, new Vector2(0f, 0f), new Vector2(1f, 0.33f), Vector2.zero, Vector2.zero);
        EnsureImage(detailPanel, new Color(0.04f, 0.04f, 0.08f, 0.95f));

        // DetailIcon
        GameObject detailIcon = GetOrCreateChild(detailPanel.transform, "DetailIcon");
        SetupRectTransform(detailIcon, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(72f, 72f));
        {
            RectTransform rt = detailIcon.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot     = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(12f, 0f);
            rt.sizeDelta = new Vector2(72f, 72f);
        }
        Image iconImg = detailIcon.GetComponent<Image>() ?? detailIcon.AddComponent<Image>();
        iconImg.color = Color.white;

        // DetailName
        GameObject detailName = GetOrCreateChild(detailPanel.transform, "DetailName");
        {
            RectTransform rt = detailName.GetComponent<RectTransform>();
            if (rt == null) rt = detailName.AddComponent<RectTransform>();
            rt.anchorMin        = new Vector2(0.13f, 0.65f);
            rt.anchorMax        = new Vector2(0.65f, 0.95f);
            rt.offsetMin        = Vector2.zero;
            rt.offsetMax        = Vector2.zero;
        }
        Text nameText = detailName.GetComponent<Text>() ?? detailName.AddComponent<Text>();
        nameText.font      = GetDefaultFont();
        nameText.text      = "아이템 이름";
        nameText.fontSize  = 18;
        nameText.fontStyle = FontStyle.Bold;
        nameText.color     = Color.white;
        nameText.alignment = TextAnchor.MiddleLeft;

        // DetailDesc
        GameObject detailDesc = GetOrCreateChild(detailPanel.transform, "DetailDesc");
        {
            RectTransform rt = detailDesc.GetComponent<RectTransform>();
            if (rt == null) rt = detailDesc.AddComponent<RectTransform>();
            rt.anchorMin  = new Vector2(0.13f, 0.35f);
            rt.anchorMax  = new Vector2(0.65f, 0.65f);
            rt.offsetMin  = Vector2.zero;
            rt.offsetMax  = Vector2.zero;
        }
        Text descText = detailDesc.GetComponent<Text>() ?? detailDesc.AddComponent<Text>();
        descText.font      = GetDefaultFont();
        descText.text      = "아이템 설명";
        descText.fontSize  = 13;
        descText.color     = new Color(0.8f, 0.8f, 0.8f, 1f);
        descText.alignment = TextAnchor.UpperLeft;

        // DetailStats
        GameObject detailStats = GetOrCreateChild(detailPanel.transform, "DetailStats");
        {
            RectTransform rt = detailStats.GetComponent<RectTransform>();
            if (rt == null) rt = detailStats.AddComponent<RectTransform>();
            rt.anchorMin  = new Vector2(0.13f, 0.05f);
            rt.anchorMax  = new Vector2(0.65f, 0.35f);
            rt.offsetMin  = Vector2.zero;
            rt.offsetMax  = Vector2.zero;
        }
        Text statsText = detailStats.GetComponent<Text>() ?? detailStats.AddComponent<Text>();
        statsText.font      = GetDefaultFont();
        statsText.text      = string.Empty;
        statsText.fontSize  = 12;
        statsText.color     = new Color(0.7f, 0.9f, 0.7f, 1f);
        statsText.alignment = TextAnchor.UpperLeft;

        // Buttons (right side of DetailPanel)
        GameObject useButton     = CreateButton(detailPanel.transform, "UseButton",     "사용",
            new Vector2(0.67f, 0.76f), new Vector2(1f, 1f));
        GameObject equipButton   = CreateButton(detailPanel.transform, "EquipButton",   "장착",
            new Vector2(0.67f, 0.51f), new Vector2(1f, 0.75f));
        GameObject unequipButton = CreateButton(detailPanel.transform, "UnequipButton", "해제",
            new Vector2(0.67f, 0.26f), new Vector2(1f, 0.50f));
        GameObject dropButton    = CreateButton(detailPanel.transform, "DropButton",    "버리기",
            new Vector2(0.67f, 0.01f), new Vector2(1f, 0.25f));

        // ── 3. Add InventoryUI component and wire references ──────────────────
        InventoryUI inventoryUI = inventoryUIGO.GetComponent<InventoryUI>()
                                  ?? inventoryUIGO.AddComponent<InventoryUI>();

        SerializedObject so = new SerializedObject(inventoryUI);

        so.FindProperty("inventoryPanel").objectReferenceValue       = inventoryPanel;
        so.FindProperty("inventoryGrid").objectReferenceValue        = inventoryGrid.transform;
        so.FindProperty("equipmentContainer").objectReferenceValue   = equipmentContainer.transform;
        so.FindProperty("detailPanel").objectReferenceValue          = detailPanel;
        so.FindProperty("detailIcon").objectReferenceValue           = detailIcon.GetComponent<Image>();
        so.FindProperty("detailName").objectReferenceValue           = detailName.GetComponent<Text>();
        so.FindProperty("detailDescription").objectReferenceValue    = detailDesc.GetComponent<Text>();
        so.FindProperty("detailStats").objectReferenceValue          = detailStats.GetComponent<Text>();
        so.FindProperty("useButton").objectReferenceValue            = useButton.GetComponent<Button>();
        so.FindProperty("useButtonLabel").objectReferenceValue       = useButton.GetComponentInChildren<Text>(true);
        so.FindProperty("equipButton").objectReferenceValue          = equipButton.GetComponent<Button>();
        so.FindProperty("equipButtonLabel").objectReferenceValue     = equipButton.GetComponentInChildren<Text>(true);
        so.FindProperty("unequipButton").objectReferenceValue        = unequipButton.GetComponent<Button>();
        so.FindProperty("dropButton").objectReferenceValue           = dropButton.GetComponent<Button>();

        so.ApplyModifiedProperties();

        inventoryPanel.SetActive(false);
        detailPanel.SetActive(false);

        // ── 4. Add PlayerInventoryRuntime to Player (if not already present) ──
        EnsurePlayerInventoryRuntime(FindPlayerObject());

        // ── 5. Mark scene dirty and save ─────────────────────────────────────
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        Debug.Log("[SetupInventoryUI] Done. InventoryUI hierarchy built and wired successfully.");
        EditorGUIUtility.PingObject(inventoryUIGO);
        Selection.activeGameObject = inventoryUIGO;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers
    // ─────────────────────────────────────────────────────────────────────────

    public static Canvas FindInventoryCanvas()
    {
        GameObject existing = GameObject.Find("InventoryCanvas");
        if (existing == null)
            return null;

        return existing.GetComponent<Canvas>();
    }

    public static InventoryUI FindInventoryUiComponent()
    {
        Canvas canvas = FindInventoryCanvas();
        if (canvas == null)
            return Object.FindAnyObjectByType<InventoryUI>();

        Transform child = canvas.transform.Find("InventoryUI");
        if (child != null)
        {
            InventoryUI inventoryUi = child.GetComponent<InventoryUI>();
            if (inventoryUi != null)
                return inventoryUi;
        }

        return Object.FindAnyObjectByType<InventoryUI>();
    }

    public static GameObject FindPlayerObject()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
            player = GameObject.Find("Player");
        return player;
    }

    public static PlayerInventoryRuntime EnsurePlayerInventoryRuntime(GameObject player)
    {
        if (player == null)
        {
            Debug.LogWarning("[SetupInventoryUI] Could not find a Player GameObject " +
                             "(tag='Player' or name='Player'). " +
                             "PlayerInventoryRuntime was NOT added. " +
                             "Please add it manually to your Player GameObject.");
            return null;
        }

        PlayerInventoryRuntime runtime = player.GetComponent<PlayerInventoryRuntime>();
        if (runtime != null)
        {
            WirePlayerInventoryRuntime(player, runtime);
            Debug.Log($"[SetupInventoryUI] Player '{player.name}' already has PlayerInventoryRuntime — skipped.");
            return runtime;
        }

        runtime = Undo.AddComponent<PlayerInventoryRuntime>(player);
        WirePlayerInventoryRuntime(player, runtime);
        EditorUtility.SetDirty(player);
        Debug.Log($"[SetupInventoryUI] Added PlayerInventoryRuntime to '{player.name}'.");
        return runtime;
    }

    private static void WirePlayerInventoryRuntime(GameObject player, PlayerInventoryRuntime runtime)
    {
        if (player == null || runtime == null)
            return;

        SerializedObject so = new SerializedObject(runtime);
        Health health = player.GetComponent<Health>();
        if (health == null)
        {
            health = Undo.AddComponent<Health>(player);
            EditorUtility.SetDirty(player);
        }

        if (so.FindProperty("equipmentLoadout")?.objectReferenceValue == null)
            so.FindProperty("equipmentLoadout").objectReferenceValue = player.GetComponent<PlayerEquipmentLoadout>();
        if (so.FindProperty("equipmentStatRuntime")?.objectReferenceValue == null)
            so.FindProperty("equipmentStatRuntime").objectReferenceValue = player.GetComponent<PlayerEquipmentStatRuntime>();
        if (so.FindProperty("weaponRuntime")?.objectReferenceValue == null)
            so.FindProperty("weaponRuntime").objectReferenceValue = player.GetComponent<PlayerWeaponRuntime>();
        if (so.FindProperty("health")?.objectReferenceValue == null)
            so.FindProperty("health").objectReferenceValue = health;
        if (so.FindProperty("itemCatalog")?.objectReferenceValue == null)
            so.FindProperty("itemCatalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemCatalog>("Assets/Data/Items/ItemCatalog_Main.asset");
        so.ApplyModifiedPropertiesWithoutUndo();

        InventoryUI inventoryUi = FindInventoryUiComponent();
        if (inventoryUi != null)
        {
            SerializedObject uiSo = new SerializedObject(inventoryUi);
            SerializedProperty runtimeProp = uiSo.FindProperty("inventoryRuntime");
            if (runtimeProp != null && runtimeProp.objectReferenceValue == null)
            {
                runtimeProp.objectReferenceValue = runtime;
                uiSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(inventoryUi);
            }
        }
    }

    private static Canvas FindOrCreateCanvas()
    {
        // 인벤토리 전용 Canvas를 이름으로 먼저 찾는다
        Canvas existingCanvas = FindInventoryCanvas();
        if (existingCanvas != null)
        {
            existingCanvas.enabled = true;

            GraphicRaycaster raycaster = existingCanvas.GetComponent<GraphicRaycaster>();
            if (raycaster == null)
                raycaster = existingCanvas.gameObject.AddComponent<GraphicRaycaster>();
            raycaster.enabled = true;

            CanvasScaler existingScaler = existingCanvas.GetComponent<CanvasScaler>();
            if (existingScaler == null)
                existingScaler = existingCanvas.gameObject.AddComponent<CanvasScaler>();
            existingScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            existingScaler.referenceResolution = new Vector2(1280f, 720f);
            existingScaler.matchWidthOrHeight = 0.3f;

            return existingCanvas;
        }

        // 전용 Canvas 새로 생성
        GameObject canvasGO = new GameObject("InventoryCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode   = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10; // 다른 UI 위에 표시

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode         = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight  = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>();

        // EventSystem이 없으면 생성
        if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
        }

        Undo.RegisterCreatedObjectUndo(canvasGO, "Create InventoryCanvas");
        Debug.Log("[SetupInventoryUI] Created dedicated InventoryCanvas (Screen Space Overlay, sortingOrder=10).");
        return canvas;
    }

    private static GameObject GetOrCreateChild(Transform parent, string name)
    {
        // Look for an existing child with this name
        Transform existing = parent.Find(name);
        if (existing != null)
            return existing.gameObject;

        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
        return go;
    }

    /// Stretch to fill parent by default (anchorMin/Max).
    private static void SetupRectTransform(
        GameObject go,
        Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 sizeDelta)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        if (rt == null) rt = go.AddComponent<RectTransform>();
        rt.anchorMin  = anchorMin;
        rt.anchorMax  = anchorMax;
        rt.pivot      = pivot == Vector2.zero ? new Vector2(0.5f, 0.5f) : pivot;
        rt.offsetMin  = Vector2.zero;
        rt.offsetMax  = Vector2.zero;
        rt.sizeDelta  = sizeDelta;
    }

    private static void EnsureImage(GameObject go, Color color)
    {
        Image img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
        img.color = color;
    }

    private static GameObject CreateButton(
        Transform parent, string name, string label,
        Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = GetOrCreateChild(parent, name);
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = new Vector2(4f, 2f);
            rt.offsetMax = new Vector2(-4f, -2f);
        }

        Image img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
        img.color = new Color(0.25f, 0.25f, 0.35f, 1f);

        Button btn = go.GetComponent<Button>() ?? go.AddComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor      = new Color(0.25f, 0.25f, 0.35f, 1f);
        cb.highlightedColor = new Color(0.35f, 0.35f, 0.55f, 1f);
        cb.pressedColor     = new Color(0.15f, 0.15f, 0.25f, 1f);
        btn.colors = cb;

        // Label child
        GameObject labelGO = GetOrCreateChild(go.transform, "Text");
        {
            RectTransform rt = labelGO.GetComponent<RectTransform>();
            if (rt == null) rt = labelGO.AddComponent<RectTransform>();
            rt.anchorMin  = Vector2.zero;
            rt.anchorMax  = Vector2.one;
            rt.offsetMin  = Vector2.zero;
            rt.offsetMax  = Vector2.zero;
        }

        Text txt = labelGO.GetComponent<Text>() ?? labelGO.AddComponent<Text>();
        txt.font      = GetDefaultFont();
        txt.text      = label;
        txt.fontSize  = 14;
        txt.fontStyle = FontStyle.Bold;
        txt.color     = Color.white;
        txt.alignment = TextAnchor.MiddleCenter;

        btn.targetGraphic = img;

        return go;
    }

    private static Font GetDefaultFont()
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }

}
#endif
