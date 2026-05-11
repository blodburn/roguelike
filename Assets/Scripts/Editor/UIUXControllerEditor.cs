using UI;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(UIUXController)), CanEditMultipleObjects]
public class UIUXControllerEditor : Editor
{
    private SerializedProperty _trackedRoot;
    private SerializedProperty _health;
    private SerializedProperty _stamina;
    private SerializedProperty _trackedRenderers;
    private SerializedProperty _autoResolveReferences;

    private SerializedProperty _showHealthBar;
    private SerializedProperty _showStaminaBar;
    private SerializedProperty _barLocalOffset;
    private SerializedProperty _barTopMargin;
    private SerializedProperty _barWidth;
    private SerializedProperty _barHeight;
    private SerializedProperty _barGap;
    private SerializedProperty _barMaxWidth;
    private SerializedProperty _healthBarFillColor;
    private SerializedProperty _healthBarBackgroundColor;
    private SerializedProperty _staminaBarFullColor;
    private SerializedProperty _staminaBarLowColor;
    private SerializedProperty _staminaBarBackgroundColor;

    private SerializedProperty _statMenu;
    private SerializedProperty _skillMenu;
    private SerializedProperty _serverMenu;
    private SerializedProperty _miniMap;
    private SerializedProperty _playerHudHealthBar;

    private SerializedProperty _applyQuarterViewCameraSettings;
    private SerializedProperty _quarterViewDistance;
    private SerializedProperty _quarterViewTargetOffset;
    private SerializedProperty _quarterViewAngle;
    private SerializedProperty _gameplayFieldOfView;

    private void OnEnable()
    {
        _trackedRoot = serializedObject.FindProperty("trackedRoot");
        _health = serializedObject.FindProperty("health");
        _stamina = serializedObject.FindProperty("stamina");
        _trackedRenderers = serializedObject.FindProperty("trackedRenderers");
        _autoResolveReferences = serializedObject.FindProperty("autoResolveReferences");

        _showHealthBar = serializedObject.FindProperty("showHealthBar");
        _showStaminaBar = serializedObject.FindProperty("showStaminaBar");
        _barLocalOffset = serializedObject.FindProperty("barLocalOffset");
        _barTopMargin = serializedObject.FindProperty("barTopMargin");
        _barWidth = serializedObject.FindProperty("barWidth");
        _barHeight = serializedObject.FindProperty("barHeight");
        _barGap = serializedObject.FindProperty("barGap");
        _barMaxWidth = serializedObject.FindProperty("barMaxWidth");
        _healthBarFillColor = serializedObject.FindProperty("healthBarFillColor");
        _healthBarBackgroundColor = serializedObject.FindProperty("healthBarBackgroundColor");
        _staminaBarFullColor = serializedObject.FindProperty("staminaBarFullColor");
        _staminaBarLowColor = serializedObject.FindProperty("staminaBarLowColor");
        _staminaBarBackgroundColor = serializedObject.FindProperty("staminaBarBackgroundColor");

        _statMenu = serializedObject.FindProperty("statMenu");
        _skillMenu = serializedObject.FindProperty("skillMenu");
        _serverMenu = serializedObject.FindProperty("serverMenu");
        _miniMap = serializedObject.FindProperty("miniMap");
        _playerHudHealthBar = serializedObject.FindProperty("playerHudHealthBar");

        _applyQuarterViewCameraSettings = serializedObject.FindProperty("applyQuarterViewCameraSettings");
        _quarterViewDistance = serializedObject.FindProperty("quarterViewDistance");
        _quarterViewTargetOffset = serializedObject.FindProperty("quarterViewTargetOffset");
        _quarterViewAngle = serializedObject.FindProperty("quarterViewAngle");
        _gameplayFieldOfView = serializedObject.FindProperty("gameplayFieldOfView");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawBindingsSection();
        EditorGUILayout.Space(6f);
        DrawBarsSection();
        EditorGUILayout.Space(6f);
        DrawCameraSection();
        EditorGUILayout.Space(6f);
        DrawMenuSection("STAT Menu", _statMenu);
        EditorGUILayout.Space(4f);
        DrawMenuSection("SKILL Menu", _skillMenu);
        EditorGUILayout.Space(4f);
        DrawMenuSection("SERVER Menu", _serverMenu);
        EditorGUILayout.Space(4f);
        DrawMiniMapSection();
        EditorGUILayout.Space(8f);
        DrawPlayerHudHealthBarSection();
        EditorGUILayout.Space(8f);
        DrawActions();

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawBindingsSection()
    {
        EditorGUILayout.LabelField("Bindings", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_trackedRoot);
        EditorGUILayout.PropertyField(_health);
        EditorGUILayout.PropertyField(_stamina);
        EditorGUILayout.PropertyField(_trackedRenderers, true);
        EditorGUILayout.PropertyField(_autoResolveReferences);
    }

    private void DrawBarsSection()
    {
        EditorGUILayout.LabelField("Bars", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_showHealthBar);
        EditorGUILayout.PropertyField(_showStaminaBar);
        EditorGUILayout.PropertyField(_barLocalOffset);
        EditorGUILayout.PropertyField(_barTopMargin);
        EditorGUILayout.PropertyField(_barWidth);
        EditorGUILayout.PropertyField(_barHeight);
        EditorGUILayout.PropertyField(_barGap);
        EditorGUILayout.PropertyField(_barMaxWidth);
        EditorGUILayout.PropertyField(_healthBarFillColor);
        EditorGUILayout.PropertyField(_healthBarBackgroundColor);
        EditorGUILayout.PropertyField(_staminaBarFullColor);
        EditorGUILayout.PropertyField(_staminaBarLowColor);
        EditorGUILayout.PropertyField(_staminaBarBackgroundColor);
    }

    private void DrawCameraSection()
    {
        EditorGUILayout.LabelField("Optional Camera Overrides", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("일반 UI 크기/위치 조정은 카메라를 바꾸지 않습니다. 게임 시점을 의도적으로 조절할 때만 아래 옵션을 켜세요.", MessageType.None);
        EditorGUILayout.PropertyField(_applyQuarterViewCameraSettings, new GUIContent("Apply Gameplay Camera Overrides"));
        using (new EditorGUI.DisabledScope(!_applyQuarterViewCameraSettings.boolValue))
        {
            EditorGUILayout.PropertyField(_quarterViewDistance, new GUIContent("Zoom Distance"));
            EditorGUILayout.PropertyField(_quarterViewTargetOffset, new GUIContent("Target Offset"));
            EditorGUILayout.PropertyField(_quarterViewAngle, new GUIContent("View Angle"));
            EditorGUILayout.PropertyField(_gameplayFieldOfView, new GUIContent("Gameplay FOV"));
        }
    }

    private static void DrawMenuSection(string label, SerializedProperty property)
    {
        if (property == null)
            return;

        EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(property, includeChildren: true);
    }

    private void DrawMiniMapSection()
    {
        EditorGUILayout.LabelField("Mini Map", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_miniMap, includeChildren: true);
    }

    private void DrawPlayerHudHealthBarSection()
    {
        EditorGUILayout.LabelField("Player HUD Health Bar", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(_playerHudHealthBar, includeChildren: true);
    }

    private void DrawActions()
    {
        EditorGUILayout.HelpBox("미니맵, HUD, STAT/SKILL/SERVER 버튼 위치를 바꾼 뒤 Refresh를 누르면 현재 씬에 바로 반영됩니다.", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Refresh Selected"))
            {
                serializedObject.ApplyModifiedProperties();
                for (int i = 0; i < targets.Length; i++)
                {
                    if (targets[i] is UIUXController controller)
                    {
                        controller.RefreshImmediate();
                        EditorUtility.SetDirty(controller);
                    }
                }

                SceneView.RepaintAll();
            }

            if (GUILayout.Button("Ping Main Camera"))
            {
                Camera mainCamera = Camera.main;
                if (mainCamera != null)
                    EditorGUIUtility.PingObject(mainCamera.gameObject);
            }
        }
    }
}
