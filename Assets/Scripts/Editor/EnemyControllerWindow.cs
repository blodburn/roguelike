using Enemy;
using UnityEditor;
using UnityEngine;

public class EnemyControllerWindow : EditorWindow
{
    private const string EnemyControllerScriptPath = "Assets/Scripts/Enemy/EnemyController.cs";

    private Vector2 _enemyListScroll;
    private bool _showGlobalHealthBarEditor = true;

    private bool _globalShowHealthBar = true;
    private Vector3 _globalHealthBarOffset = Vector3.zero;
    private float _globalHealthBarTopMargin = 0.22f;
    private float _globalHealthBarWidth = 1.1f;
    private float _globalHealthBarHeight = 0.055f;
    private float _globalHealthBarMaxWidth = 1.9f;

    [MenuItem("Tools/SAMSARA/Enemy Runtime Debug")]
    public static void OpenFromToolsMenu()
    {
        GetWindow<EnemyControllerWindow>("Enemy Runtime Debug");
    }

    [MenuItem("Tools/SAMSARA/Enemy Controller")]
    public static void OpenLegacyToolsMenuAlias()
    {
        OpenFromToolsMenu();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Enemy Runtime Debug", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Enemy 전체(씬) 체력바 값을 일괄 적용하는 창입니다.", MessageType.Info);

        DrawScriptSection();
        EditorGUILayout.Space(6f);
        DrawGlobalHealthBarSection();
        EditorGUILayout.Space(6f);
        DrawActiveEnemiesSection();
    }

    private void DrawScriptSection()
    {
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
            EditorUtility.DisplayDialog("Enemy Runtime Debug", "씬에 EnemyController가 없습니다.", "확인");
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

        EditorUtility.DisplayDialog("Enemy Runtime Debug", $"완료: {changed} / {enemies.Length}개 EnemyController에 반영했습니다.", "확인");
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
}
