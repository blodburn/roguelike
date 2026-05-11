using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class NpcCreatorWindow : EditorWindow
{
    private const string DefaultCatalogPath = "Assets/Data/NPCs/NpcCatalog_Main.asset";
    private const string DefaultNpcFolder = "Assets/Data/NPCs";

    private readonly List<NpcDefinition> _availableNpcs = new List<NpcDefinition>();
    private readonly List<string> _availableLabels = new List<string>();

    private NpcCatalog _catalog;
    private NpcDefinition _npc;
    private Vector2 _scroll;
    private string _newNpcId = "npc_01";
    private string _newDisplayName = "NPC 01";
    private string _newNpcFolder = DefaultNpcFolder;

    [MenuItem("Tools/SAMSARA/NPC Creator")]
    public static void Open()
    {
        GetWindow<NpcCreatorWindow>("NPC Creator");
    }

    private void OnEnable()
    {
        if (_catalog == null)
            _catalog = AssetDatabase.LoadAssetAtPath<NpcCatalog>(DefaultCatalogPath);

        RefreshNpcList();
        EnsureNpcSelection();
    }

    private void OnProjectChange()
    {
        RefreshNpcList();
        EnsureNpcSelection();
        Repaint();
    }

    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("NPC Creator", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("스토리 씬에서 사용할 NPC 초상화와 표시 이름을 관리합니다. Stage Creator의 Story Scene은 여기서 만든 NPC를 {이름} 태그로 참조할 수 있습니다.", MessageType.Info);

        DrawCatalogSection();
        DrawCreateNpcSection();
        DrawNpcSelector();

        if (_npc == null)
        {
            EditorGUILayout.HelpBox("NPC Definition을 선택하거나 새 NPC를 생성하세요.", MessageType.None);
            EditorGUILayout.EndScrollView();
            return;
        }

        DrawIdentitySection();
        DrawPortraitSection();
        DrawAliasSection();
        DrawAssetActions();

        if (GUI.changed)
        {
            EditorUtility.SetDirty(_npc);
            if (_catalog != null)
                EditorUtility.SetDirty(_catalog);
            AssetDatabase.SaveAssets();
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawCatalogSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Catalog", EditorStyles.boldLabel);
        _catalog = (NpcCatalog)EditorGUILayout.ObjectField("NPC Catalog", _catalog, typeof(NpcCatalog), false);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use NpcCatalog_Main.asset"))
            _catalog = AssetDatabase.LoadAssetAtPath<NpcCatalog>(DefaultCatalogPath);
        if (_catalog == null && GUILayout.Button("Create NpcCatalog_Main.asset"))
            _catalog = CreateMainCatalog();
        if (_catalog != null && GUILayout.Button("Open Catalog Asset"))
        {
            Selection.activeObject = _catalog;
            EditorGUIUtility.PingObject(_catalog);
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void DrawCreateNpcSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Create NPC", EditorStyles.boldLabel);
        _newNpcId = EditorGUILayout.DelayedTextField("NPC ID", _newNpcId);
        _newDisplayName = EditorGUILayout.DelayedTextField("Display Name", _newDisplayName);
        _newNpcFolder = EditorGUILayout.TextField("Asset Folder", _newNpcFolder);

        using (new EditorGUI.DisabledScope(_catalog == null))
        {
            if (GUILayout.Button("Create NPC Definition"))
                _npc = CreateNpcDefinition();
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawNpcSelector()
    {
        RefreshNpcList();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("NPC File", EditorStyles.boldLabel);

        if (_availableNpcs.Count > 0)
        {
            int currentIndex = Mathf.Max(0, _availableNpcs.IndexOf(_npc));
            int nextIndex = EditorGUILayout.Popup("NPC", currentIndex, _availableLabels.ToArray());
            if (nextIndex >= 0 && nextIndex < _availableNpcs.Count && nextIndex != currentIndex)
                _npc = _availableNpcs[nextIndex];
        }
        else
        {
            EditorGUILayout.HelpBox("현재 Catalog에 등록된 NPC가 없습니다.", MessageType.Info);
        }

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("Loaded NPC", _npc, typeof(NpcDefinition), false);
            if (_npc != null)
                EditorGUILayout.TextField("Asset Path", AssetDatabase.GetAssetPath(_npc));
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawIdentitySection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Identity", EditorStyles.boldLabel);

        string nextNpcId = EditorGUILayout.TextField("NPC ID", _npc.NpcId);
        string nextDisplayName = EditorGUILayout.TextField("Display Name", _npc.DisplayName);
        if (!string.Equals(nextNpcId, _npc.NpcId, StringComparison.Ordinal) ||
            !string.Equals(nextDisplayName, _npc.DisplayName, StringComparison.Ordinal))
        {
            _npc.SetIdentity(nextNpcId, nextDisplayName);
        }

        EditorGUILayout.HelpBox("Stage Creator에서 {Display Name} 또는 {NPC ID} 형태로 참조할 수 있습니다.", MessageType.None);
        EditorGUILayout.EndVertical();
    }

    private void DrawPortraitSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Portrait", EditorStyles.boldLabel);

        Sprite nextSprite = (Sprite)EditorGUILayout.ObjectField("Portrait Sprite", _npc.PortraitSprite, typeof(Sprite), false);
        Texture2D nextTexture = (Texture2D)EditorGUILayout.ObjectField("Portrait Texture", _npc.PortraitTexture, typeof(Texture2D), false);
        if (nextSprite != _npc.PortraitSprite || nextTexture != _npc.PortraitTexture)
            _npc.SetPortrait(nextSprite, nextTexture);

        string nextNotes = EditorGUILayout.TextField("Notes", _npc.Notes);
        if (!string.Equals(nextNotes, _npc.Notes, StringComparison.Ordinal))
            _npc.SetNotes(nextNotes);

        EditorGUILayout.EndVertical();
    }

    private void DrawAliasSection()
    {
        SerializedObject so = new SerializedObject(_npc);
        so.Update();

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Aliases", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(so.FindProperty("aliases"), includeChildren: true);
        if (so.ApplyModifiedProperties())
            EditorUtility.SetDirty(_npc);
        EditorGUILayout.EndVertical();
    }

    private void DrawAssetActions()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Open NPC Asset"))
        {
            Selection.activeObject = _npc;
            EditorGUIUtility.PingObject(_npc);
        }

        if (_catalog != null && GUILayout.Button("Add Current NPC -> Catalog"))
        {
            TryAddNpcToCatalog(_catalog, _npc);
            RefreshNpcList();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
    }

    private void RefreshNpcList()
    {
        _availableNpcs.Clear();
        _availableLabels.Clear();

        if (_catalog == null)
            return;

        for (int i = 0; i < _catalog.Count; i++)
        {
            NpcDefinition npc = _catalog.GetAt(i);
            if (npc == null)
                continue;

            _availableNpcs.Add(npc);
            _availableLabels.Add(string.Format("{0:00}. {1} ({2})", _availableNpcs.Count, npc.DisplayName, npc.NpcId));
        }
    }

    private void EnsureNpcSelection()
    {
        if (_availableNpcs.Count == 0)
        {
            _npc = null;
            return;
        }

        if (_npc != null && _availableNpcs.Contains(_npc))
            return;

        _npc = _availableNpcs[0];
    }

    private NpcCatalog CreateMainCatalog()
    {
        EnsureFolderExists(DefaultNpcFolder);
        NpcCatalog created = CreateInstance<NpcCatalog>();
        AssetDatabase.CreateAsset(created, DefaultCatalogPath);
        AssetDatabase.SaveAssets();
        Selection.activeObject = created;
        EditorGUIUtility.PingObject(created);
        return created;
    }

    private NpcDefinition CreateNpcDefinition()
    {
        if (_catalog == null)
            return null;

        string npcId = string.IsNullOrWhiteSpace(_newNpcId) ? "npc_new" : _newNpcId.Trim();
        string displayName = string.IsNullOrWhiteSpace(_newDisplayName) ? npcId : _newDisplayName.Trim();
        string folder = string.IsNullOrWhiteSpace(_newNpcFolder) ? DefaultNpcFolder : _newNpcFolder.Trim();
        if (!folder.StartsWith("Assets", StringComparison.Ordinal))
            folder = DefaultNpcFolder;

        EnsureFolderExists(folder);

        string safeName = SanitizeAssetName(npcId);
        if (string.IsNullOrWhiteSpace(safeName))
            safeName = "npc_new";

        string assetPath = AssetDatabase.GenerateUniqueAssetPath(string.Format("{0}/NpcDefinition_{1}.asset", folder, safeName));
        NpcDefinition created = CreateInstance<NpcDefinition>();
        created.SetIdentity(npcId, displayName);

        AssetDatabase.CreateAsset(created, assetPath);
        AssetDatabase.SaveAssets();

        TryAddNpcToCatalog(_catalog, created);
        RefreshNpcList();
        _npc = created;

        Selection.activeObject = created;
        EditorGUIUtility.PingObject(created);
        ShowNotification(new GUIContent(string.Format("Created: {0}", Path.GetFileName(assetPath))));
        return created;
    }

    private static void TryAddNpcToCatalog(NpcCatalog catalog, NpcDefinition npc)
    {
        if (catalog == null || npc == null)
            return;

        SerializedObject so = new SerializedObject(catalog);
        so.Update();
        SerializedProperty npcsProp = so.FindProperty("npcs");
        if (npcsProp == null)
            return;

        for (int i = 0; i < npcsProp.arraySize; i++)
        {
            SerializedProperty item = npcsProp.GetArrayElementAtIndex(i);
            if (item.objectReferenceValue == npc)
                return;
        }

        int insertAt = npcsProp.arraySize;
        npcsProp.InsertArrayElementAtIndex(insertAt);
        npcsProp.GetArrayElementAtIndex(insertAt).objectReferenceValue = npc;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
    }

    private static void EnsureFolderExists(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        string[] parts = folderPath.Split('/');
        if (parts.Length == 0 || !string.Equals(parts[0], "Assets", StringComparison.Ordinal))
            return;

        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = parts[i];
            if (string.IsNullOrWhiteSpace(next))
                continue;

            string candidate = string.Format("{0}/{1}", current, next);
            if (!AssetDatabase.IsValidFolder(candidate))
                AssetDatabase.CreateFolder(current, next);
            current = candidate;
        }
    }

    private static string SanitizeAssetName(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        char[] chars = input.Trim().ToCharArray();
        char[] invalid = Path.GetInvalidFileNameChars();
        for (int i = 0; i < chars.Length; i++)
        {
            bool bad = false;
            for (int j = 0; j < invalid.Length; j++)
            {
                if (chars[i] != invalid[j])
                    continue;
                bad = true;
                break;
            }

            if (bad || chars[i] == '/')
                chars[i] = '_';
        }

        return new string(chars);
    }
}
