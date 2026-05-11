using Enemy;
using Player;
using UI;
using UnityEditor;
using UnityEngine;

public class PlayerUIUXControllerWindow : EditorWindow
{
    private const string EnemyControllerScriptPath = "Assets/Scripts/Enemy/EnemyController.cs";
    private const string WindowTitle = "UI UX Controller";

    private Vector2 _mainScroll;
    private Vector2 _enemyListScroll;
    private UIUXController _playerUiuxController;
    private Editor _playerUiuxEditor;
    private bool _showGlobalHealthBarEditor = true;

    private bool _globalShowHealthBar = true;
    private Vector3 _globalHealthBarOffset = Vector3.zero;
    private float _globalHealthBarTopMargin = 0.22f;
    private float _globalHealthBarWidth = 1.1f;
    private float _globalHealthBarHeight = 0.055f;
    private float _globalHealthBarMaxWidth = 1.9f;

    [MenuItem("Tools/SAMSARA/UI UX Controller")]
    public static void OpenFromToolsMenu()
    {
        GetWindow<PlayerUIUXControllerWindow>(WindowTitle);
    }

    private void OnGUI()
    {
        ResolvePlayerUiuxController();

        _mainScroll = EditorGUILayout.BeginScrollView(_mainScroll, false, true);
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField(WindowTitle, EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("플레이어 UI와 글로벌 enemy 체력바를 한 곳에서 조절하는 통합 창입니다.", MessageType.Info);

        DrawGlobalSpeedSection();
        EditorGUILayout.Space(6f);
        DrawPlayerUiSection();
        EditorGUILayout.Space(6f);
        DrawEnemyScriptSection();
        EditorGUILayout.Space(6f);
        DrawGlobalHealthBarSection();
        EditorGUILayout.Space(6f);
        DrawActiveEnemiesSection();
        EditorGUILayout.EndScrollView();
    }

    private void OnDisable()
    {
        DestroyPlayerUiEditor();
    }

    private void OnHierarchyChange()
    {
        ResolvePlayerUiuxController(forceRefresh: true);
        Repaint();
    }

    private void OnSelectionChange()
    {
        ResolvePlayerUiuxController();
        Repaint();
    }

    private const string PrefKeyGlobalSpeed = "SAMSARA_GlobalSpeedMultiplier";

    private void DrawGlobalSpeedSection()
    {
        EditorGUILayout.LabelField("Global Speed", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        float saved = EditorPrefs.GetFloat(PrefKeyGlobalSpeed, 1f);
        float next = EditorGUILayout.FloatField("Speed Multiplier (0.1 ~ 3)", saved);
        next = Mathf.Max(0.1f, next);
        if (!Mathf.Approximately(next, saved))
        {
            EditorPrefs.SetFloat(PrefKeyGlobalSpeed, next);
            Managers.GameManager.SetGlobalSpeedMultiplier(next);
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawPlayerUiSection()
    {
        EditorGUILayout.LabelField("Player UI / UX", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Player UIUXController", _playerUiuxController, typeof(UIUXController), true);

            if (GUILayout.Button("Refresh Target", GUILayout.Width(110f)))
                ResolvePlayerUiuxController(forceRefresh: true);

            using (new EditorGUI.DisabledScope(_playerUiuxController == null))
            {
                if (GUILayout.Button("Select Player", GUILayout.Width(110f)))
                {
                    Selection.activeObject = _playerUiuxController;
                    EditorGUIUtility.PingObject(_playerUiuxController);
                }
            }
        }

        if (_playerUiuxController == null)
        {
            EditorGUILayout.HelpBox("현재 열린 씬에서 Player 오브젝트의 UIUXController를 찾지 못했습니다.", MessageType.Warning);

            GameObject player = FindPlayerObject();
            using (new EditorGUI.DisabledScope(player == null))
            {
                if (GUILayout.Button("Add UIUXController To Player"))
                {
                    Undo.AddComponent<UIUXController>(player);
                    ResolvePlayerUiuxController(forceRefresh: true);
                }
            }

            EditorGUILayout.EndVertical();
            return;
        }

        EnsurePlayerUiuxEditor();
        if (_playerUiuxEditor != null)
            _playerUiuxEditor.OnInspectorGUI();

        EditorGUILayout.EndVertical();
    }

    private void DrawEnemyScriptSection()
    {
        EditorGUILayout.LabelField("Enemy UI / UX", EditorStyles.boldLabel);
        MonoScript enemyControllerScript = AssetDatabase.LoadAssetAtPath<MonoScript>(EnemyControllerScriptPath);
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.ObjectField("EnemyController Script", enemyControllerScript, typeof(MonoScript), false);

        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(enemyControllerScript == null))
        {
            if (GUILayout.Button("Open Script"))
                AssetDatabase.OpenAsset(enemyControllerScript);
            if (GUILayout.Button("Ping Script"))
                EditorGUIUtility.PingObject(enemyControllerScript);
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawGlobalHealthBarSection()
    {
        _showGlobalHealthBarEditor = EditorGUILayout.Foldout(_showGlobalHealthBarEditor, "Global Enemy Health Bar (All)", true);
        if (!_showGlobalHealthBarEditor)
            return;

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.HelpBox("여기서 입력한 체력바 값을 씬의 모든 EnemyController에 일괄 적용합니다.", MessageType.None);

        _globalShowHealthBar = EditorGUILayout.Toggle("Show Health Bar", _globalShowHealthBar);
        if (_globalShowHealthBar)
        {
            _globalHealthBarWidth = EditorGUILayout.FloatField("Bar Width", _globalHealthBarWidth);
            _globalHealthBarHeight = EditorGUILayout.FloatField("Bar Height", _globalHealthBarHeight);
            _globalHealthBarMaxWidth = EditorGUILayout.FloatField("Bar Max Width", _globalHealthBarMaxWidth);
            _globalHealthBarTopMargin = EditorGUILayout.FloatField("Top Margin", _globalHealthBarTopMargin);
            _globalHealthBarOffset = EditorGUILayout.Vector3Field("Local Offset", _globalHealthBarOffset);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Thin Small"))
            {
                _globalHealthBarWidth = 0.8f;
                _globalHealthBarHeight = 0.03f;
                _globalHealthBarMaxWidth = 1.2f;
            }
            if (GUILayout.Button("Default"))
            {
                _globalHealthBarWidth = 1.1f;
                _globalHealthBarHeight = 0.055f;
                _globalHealthBarMaxWidth = 1.9f;
            }
            if (GUILayout.Button("Large"))
            {
                _globalHealthBarWidth = 1.4f;
                _globalHealthBarHeight = 0.08f;
                _globalHealthBarMaxWidth = 2.4f;
            }
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space(2f);
        if (GUILayout.Button("Apply To All In Scene", GUILayout.Height(28f)))
            ApplyGlobalValuesToAllInScene();

        EditorGUILayout.EndVertical();
    }

    private void ApplyGlobalValuesToAllInScene()
    {
        EnemyController[] enemies = FindObjectsByType<EnemyController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (enemies == null || enemies.Length == 0)
        {
            EditorUtility.DisplayDialog(WindowTitle, "씬에 EnemyController가 없습니다.", "확인");
            return;
        }

        int changed = 0;
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyController enemy = enemies[i];
            if (enemy == null)
                continue;

            if (ApplyHealthBarValues(
                    enemy,
                    _globalShowHealthBar,
                    _globalHealthBarOffset,
                    _globalHealthBarTopMargin,
                    _globalHealthBarWidth,
                    _globalHealthBarHeight,
                    _globalHealthBarMaxWidth))
            {
                changed++;
            }
        }

        EditorUtility.DisplayDialog(WindowTitle, $"완료: {changed} / {enemies.Length}개 EnemyController에 반영했습니다.", "확인");
    }

    private static bool ApplyHealthBarValues(
        EnemyController controller,
        bool showHealthBar,
        Vector3 offset,
        float topMargin,
        float width,
        float height,
        float maxWidth)
    {
        if (controller == null)
            return false;

        SerializedObject so = new SerializedObject(controller);
        so.Update();

        SerializedProperty pShow = so.FindProperty("showHealthBar");
        SerializedProperty pOffset = so.FindProperty("healthBarLocalOffset");
        SerializedProperty pTopMargin = so.FindProperty("healthBarTopMargin");
        SerializedProperty pWidth = so.FindProperty("healthBarWidth");
        SerializedProperty pHeight = so.FindProperty("healthBarHeight");
        SerializedProperty pMaxWidth = so.FindProperty("healthBarMaxWidth");
        if (pShow == null || pOffset == null || pTopMargin == null || pWidth == null || pHeight == null || pMaxWidth == null)
            return false;

        Undo.RecordObject(controller, "Apply Enemy Health Bar");
        pShow.boolValue = showHealthBar;
        pOffset.vector3Value = offset;
        pTopMargin.floatValue = topMargin;
        pWidth.floatValue = width;
        pHeight.floatValue = height;
        pMaxWidth.floatValue = maxWidth;

        bool changed = so.ApplyModifiedProperties();
        if (!changed)
            return false;

        EditorUtility.SetDirty(controller);
        PrefabUtility.RecordPrefabInstancePropertyModifications(controller);
        return true;
    }

    private void DrawActiveEnemiesSection()
    {
        EditorGUILayout.LabelField("Active EnemyController In Scene", EditorStyles.boldLabel);
        EnemyController[] enemies = FindObjectsByType<EnemyController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        EditorGUILayout.LabelField($"Count: {enemies.Length}");

        _enemyListScroll = EditorGUILayout.BeginScrollView(_enemyListScroll, GUILayout.Height(180f));
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyController enemy = enemies[i];
            if (enemy == null)
                continue;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.ObjectField(enemy.gameObject, typeof(GameObject), true);
            if (GUILayout.Button("Select", GUILayout.Width(64f)))
            {
                Selection.activeGameObject = enemy.gameObject;
                EditorGUIUtility.PingObject(enemy.gameObject);
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    private void ResolvePlayerUiuxController(bool forceRefresh = false)
    {
        UIUXController resolved = null;

        if (!forceRefresh && _playerUiuxController != null)
            resolved = _playerUiuxController;

        if (resolved == null && Selection.activeGameObject != null)
            resolved = Selection.activeGameObject.GetComponent<UIUXController>();

        if (resolved == null)
        {
            UIUXController[] controllers = FindObjectsByType<UIUXController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < controllers.Length; i++)
            {
                UIUXController candidate = controllers[i];
                if (candidate == null)
                    continue;

                if (candidate.CompareTag("Player") ||
                    candidate.GetComponent<global::PlayerMovement>() != null ||
                    candidate.GetComponent<PlayerStatRuntime>() != null)
                {
                    resolved = candidate;
                    break;
                }
            }

            if (resolved == null && controllers.Length > 0)
                resolved = controllers[0];
        }

        if (_playerUiuxController == resolved)
            return;

        _playerUiuxController = resolved;
        DestroyPlayerUiEditor();
    }

    private void EnsurePlayerUiuxEditor()
    {
        if (_playerUiuxController == null)
        {
            DestroyPlayerUiEditor();
            return;
        }

        if (_playerUiuxEditor != null && _playerUiuxEditor.target == _playerUiuxController)
            return;

        DestroyPlayerUiEditor();
        _playerUiuxEditor = Editor.CreateEditor(_playerUiuxController);
    }

    private void DestroyPlayerUiEditor()
    {
        if (_playerUiuxEditor != null)
            DestroyImmediate(_playerUiuxEditor);
        _playerUiuxEditor = null;
    }

    private static GameObject FindPlayerObject()
    {
        GameObject taggedPlayer = GameObject.FindGameObjectWithTag("Player");
        if (taggedPlayer != null)
            return taggedPlayer;

        global::PlayerMovement[] players = FindObjectsByType<global::PlayerMovement>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        return players != null && players.Length > 0 && players[0] != null ? players[0].gameObject : null;
    }
}
