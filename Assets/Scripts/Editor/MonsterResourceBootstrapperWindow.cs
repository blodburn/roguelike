using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Enemy;
using UnityEditor;
using UnityEngine;

public class MonsterResourceBootstrapperWindow : EditorWindow
{
    private const string DefaultCatalogPath = "Assets/Data/Monsters/MonsterCatalog_Main.asset";
    private const string DefaultReportPath = "Assets/Data/Monsters/MonsterResourceBootstrapReport.md";

    private enum ProxyFamily
    {
        MonkeyMelee,
        MonkeyRanged,
        BeastLarge,
        BeastSmall
    }

    private sealed class PlanRow
    {
        public MonsterCatalogEntry Entry;
        public ProxyFamily Family;
        public MonsterCatalogEntry Proxy;
        public string Reason;
    }

    private MonsterCatalog _catalog;
    private Vector2 _scroll;
    private int _applyLimit = 30;
    private bool _markProxyEntriesReady = true;
    private bool _onlyIncomplete = true;
    private List<PlanRow> _plan = new List<PlanRow>();

    [MenuItem("Tools/SAMSARA/Monster Resource Bootstrapper")]
    public static void Open()
    {
        GetWindow<MonsterResourceBootstrapperWindow>("Monster Bootstrapper");
    }

    [MenuItem("Tools/SAMSARA/Export Monster Bootstrap Report")]
    public static void ExportReportMenu()
    {
        MonsterResourceBootstrapperWindow worker = CreateInstance<MonsterResourceBootstrapperWindow>();
        try
        {
            worker.LoadDefaultCatalog();
            worker.RebuildPlan();
            worker.ExportMarkdownReport(DefaultReportPath);
            EditorUtility.DisplayDialog("Monster Bootstrapper", $"리포트 생성 완료:\n{DefaultReportPath}", "확인");
        }
        finally
        {
            DestroyImmediate(worker);
        }
    }

    private void OnEnable()
    {
        LoadDefaultCatalog();
        RebuildPlan();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Monster Resource Bootstrapper", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "280개 몬스터를 한 번에 최종 리소스로 만들기 전에, 기존 Ready 몬스터 4종을 프록시 아키타입으로 재사용해서 먼저 스폰/이동/공격이 되는 상태로 만드는 툴입니다.",
            MessageType.Info);

        EditorGUI.BeginChangeCheck();
        _catalog = (MonsterCatalog)EditorGUILayout.ObjectField("Monster Catalog", _catalog, typeof(MonsterCatalog), false);
        _onlyIncomplete = EditorGUILayout.Toggle("Only Incomplete/None", _onlyIncomplete);
        _applyLimit = EditorGUILayout.IntField("Apply Limit", Mathf.Max(1, _applyLimit));
        _markProxyEntriesReady = EditorGUILayout.Toggle("Mark Proxy Entries Ready", _markProxyEntriesReady);
        if (EditorGUI.EndChangeCheck())
            RebuildPlan();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Reload / Preview"))
            RebuildPlan();
        if (GUILayout.Button("Export Markdown Checklist"))
            ExportMarkdownReport(DefaultReportPath);
        EditorGUILayout.EndHorizontal();

        using (new EditorGUI.DisabledScope(_catalog == null || _plan.Count == 0))
        {
            if (GUILayout.Button($"Apply Proxy Plan To First {Mathf.Min(_applyLimit, _plan.Count)}"))
            {
                bool ok = EditorUtility.DisplayDialog(
                    "Monster Bootstrapper",
                    "선택된 몬스터들에 프록시 모델/클립/컨트롤러 참조를 복사합니다.\n" +
                    "기존 카탈로그 에셋을 변경하므로 Git/백업 상태를 확인하세요.\n\n계속할까요?",
                    "적용",
                    "취소");
                if (ok)
                    ApplyProxyPlan(Mathf.Min(_applyLimit, _plan.Count));
            }
        }

        EditorGUILayout.Space(8f);
        DrawSummary();
        DrawPlanPreview();
    }

    private void LoadDefaultCatalog()
    {
        _catalog = AssetDatabase.LoadAssetAtPath<MonsterCatalog>(DefaultCatalogPath);
    }

    private void DrawSummary()
    {
        if (_catalog == null)
        {
            EditorGUILayout.HelpBox($"Catalog not found: {DefaultCatalogPath}", MessageType.Warning);
            return;
        }

        int ready = 0;
        int incomplete = 0;
        int none = 0;
        IReadOnlyList<MonsterCatalogEntry> monsters = _catalog.Monsters;
        for (int i = 0; i < monsters.Count; i++)
        {
            MonsterCatalogEntry entry = monsters[i];
            if (entry == null)
                continue;

            if (entry.readyToList == MonsterReadyListStage.Ready)
                ready++;
            else if (entry.readyToList == MonsterReadyListStage.Incomplete)
                incomplete++;
            else
                none++;
        }

        EditorGUILayout.LabelField("Catalog", AssetDatabase.GetAssetPath(_catalog));
        EditorGUILayout.LabelField("Total", monsters.Count.ToString());
        EditorGUILayout.LabelField("Ready / Incomplete / None", $"{ready} / {incomplete} / {none}");
        EditorGUILayout.LabelField("Preview Rows", _plan.Count.ToString());
    }

    private void DrawPlanPreview()
    {
        EditorGUILayout.Space(6f);
        EditorGUILayout.LabelField("Proxy Assignment Preview", EditorStyles.boldLabel);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        int max = Mathf.Min(_plan.Count, 80);
        for (int i = 0; i < max; i++)
        {
            PlanRow row = _plan[i];
            string proxyName = row.Proxy != null ? row.Proxy.displayName : "<missing proxy>";
            EditorGUILayout.LabelField(
                $"{i + 1:000}. {row.Entry.monsterId} {row.Entry.displayName}",
                $"→ {row.Family} / {proxyName}");
        }
        if (_plan.Count > max)
            EditorGUILayout.LabelField($"... and {_plan.Count - max} more");
        EditorGUILayout.EndScrollView();
    }

    private void RebuildPlan()
    {
        _plan = new List<PlanRow>();
        if (_catalog == null)
            return;

        IReadOnlyList<MonsterCatalogEntry> monsters = _catalog.Monsters;
        for (int i = 0; i < monsters.Count; i++)
        {
            MonsterCatalogEntry entry = monsters[i];
            if (entry == null)
                continue;

            if (_onlyIncomplete && entry.readyToList == MonsterReadyListStage.Ready)
                continue;

            ProxyFamily family = ClassifyProxyFamily(entry, out string reason);
            MonsterCatalogEntry proxy = FindProxyEntry(family);
            _plan.Add(new PlanRow
            {
                Entry = entry,
                Family = family,
                Proxy = proxy,
                Reason = reason
            });
        }
    }

    private void ApplyProxyPlan(int count)
    {
        if (_catalog == null || count <= 0)
            return;

        Undo.RecordObject(_catalog, "Apply Monster Proxy Resources");
        int applied = 0;
        for (int i = 0; i < count && i < _plan.Count; i++)
        {
            PlanRow row = _plan[i];
            if (row == null || row.Entry == null || row.Proxy == null)
                continue;

            CopyProxyResource(row.Entry, row.Proxy, _markProxyEntriesReady);
            applied++;
        }

        EditorUtility.SetDirty(_catalog);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        RebuildPlan();

        EditorUtility.DisplayDialog("Monster Bootstrapper", $"프록시 적용 완료: {applied}개", "확인");
    }

    private static void CopyProxyResource(MonsterCatalogEntry target, MonsterCatalogEntry proxy, bool markReady)
    {
        if (target == null || proxy == null)
            return;

        target.readyToUse = markReady;
        target.readyToList = markReady ? MonsterReadyListStage.Ready : MonsterReadyListStage.Incomplete;
        target.monsterAsset = proxy.monsterAsset;
        target.outputFolderPath = proxy.outputFolderPath;
        target.controllerFileName = proxy.controllerFileName;
        target.overwriteController = proxy.overwriteController;
        target.saveAsPrefab = proxy.saveAsPrefab;
        target.prefabFileName = proxy.prefabFileName;
        target.sourceModelNormalizationScale = proxy.sourceModelNormalizationScale == Vector3.zero ? Vector3.one : proxy.sourceModelNormalizationScale;
        if (target.defaultSpawnScale == Vector3.zero)
            target.defaultSpawnScale = proxy.defaultSpawnScale == Vector3.zero ? Vector3.one : proxy.defaultSpawnScale;

        target.idleClip = proxy.idleClip;
        target.idleSoundAsset = proxy.idleSoundAsset;
        target.walkClip = proxy.walkClip;
        target.walkSoundAsset = proxy.walkSoundAsset;
        target.runClip = proxy.runClip;
        target.runSoundAsset = proxy.runSoundAsset;
        target.attackClips = CopyList(proxy.attackClips);
        target.attackClipKinds = CopyList(proxy.attackClipKinds);
        target.attackClipSoundAssets = CopyList(proxy.attackClipSoundAssets);
        target.attackClipProjectilePrefabs = CopyList(proxy.attackClipProjectilePrefabs);
        target.attackClipProjectileRanges = CopyList(proxy.attackClipProjectileRanges);
        target.attackClipProjectileSpeeds = CopyList(proxy.attackClipProjectileSpeeds);
        target.attackClipProjectileScales = CopyList(proxy.attackClipProjectileScales);
        target.attackClipProjectileLaunchDelays = CopyList(proxy.attackClipProjectileLaunchDelays);
        target.attackClipJumpHeights = CopyList(proxy.attackClipJumpHeights);
        target.attackClipLandingDistances = CopyList(proxy.attackClipLandingDistances);
        target.attackClipSpeedMultipliers = CopyList(proxy.attackClipSpeedMultipliers);
        target.attackClipDamageMultipliers = CopyList(proxy.attackClipDamageMultipliers);
        target.attackClipStaminaCosts = CopyList(proxy.attackClipStaminaCosts);
        target.deathClip = proxy.deathClip;
        target.deathSoundAsset = proxy.deathSoundAsset;
        target.useDefaultAttackClipsWhenEmpty = proxy.useDefaultAttackClipsWhenEmpty;
        target.defaultAttackClips = CopyList(proxy.defaultAttackClips);
        target.defaultAttackSoundAssets = CopyList(proxy.defaultAttackSoundAssets);
        target.defaultAttackClipKinds = CopyList(proxy.defaultAttackClipKinds);
        target.defaultAttackClipProjectilePrefabs = CopyList(proxy.defaultAttackClipProjectilePrefabs);
        target.defaultAttackSpeedMultipliers = CopyList(proxy.defaultAttackSpeedMultipliers);
        target.defaultAttackDamageMultipliers = CopyList(proxy.defaultAttackDamageMultipliers);
        target.defaultAttackStaminaCosts = CopyList(proxy.defaultAttackStaminaCosts);
        target.useDefaultDeathClipWhenEmpty = proxy.useDefaultDeathClipWhenEmpty;
        target.defaultDeathClip = proxy.defaultDeathClip;
        target.defaultDeathSoundAsset = proxy.defaultDeathSoundAsset;
        target.rangedProjectilePrefab = proxy.rangedProjectilePrefab;
        target.rangedProjectileSpeed = proxy.rangedProjectileSpeed;
        target.rangedProjectileLifetime = proxy.rangedProjectileLifetime;
        target.rangedProjectileHitRadius = proxy.rangedProjectileHitRadius;
        target.rangedProjectileSpawnHeight = proxy.rangedProjectileSpawnHeight;
        target.rangedProjectileDamageMultiplier = proxy.rangedProjectileDamageMultiplier;
        target.rangedProjectileDamageBonus = proxy.rangedProjectileDamageBonus;
    }

    private MonsterCatalogEntry FindProxyEntry(ProxyFamily family)
    {
        switch (family)
        {
            case ProxyFamily.MonkeyRanged:
                return FindByMonsterId("r1v1_002") ?? FindByMonsterId("r1v1_001");
            case ProxyFamily.BeastSmall:
                return FindByMonsterId("r1v1_003") ?? FindByMonsterId("r1v1_004");
            case ProxyFamily.BeastLarge:
                return FindByMonsterId("r1v1_004") ?? FindByMonsterId("r1v1_003");
            default:
                return FindByMonsterId("r1v1_001") ?? FindByMonsterId("r1v1_002");
        }
    }

    private MonsterCatalogEntry FindByMonsterId(string monsterId)
    {
        if (_catalog == null || string.IsNullOrWhiteSpace(monsterId))
            return null;

        IReadOnlyList<MonsterCatalogEntry> monsters = _catalog.Monsters;
        for (int i = 0; i < monsters.Count; i++)
        {
            MonsterCatalogEntry entry = monsters[i];
            if (entry != null && string.Equals(entry.monsterId, monsterId, StringComparison.OrdinalIgnoreCase))
                return entry;
        }

        return null;
    }

    private static ProxyFamily ClassifyProxyFamily(MonsterCatalogEntry entry, out string reason)
    {
        string text = $"{entry.displayName} {entry.jsonEntryKey} {entry.jsonDataId}".ToLowerInvariant();

        if (ContainsAny(text, "돌팔매", "투척", "던지는", "궁수", "화염 투척", "원거리", "ranged", "throw", "archer"))
        {
            reason = "ranged/throw keyword";
            return ProxyFamily.MonkeyRanged;
        }

        if (ContainsAny(text, "새끼", "쥐", "거미", "벌레", "뱀", "개구리", "파리", "거머리", "슬라임", "지네", "박쥐", "닭", "모기", "누에"))
        {
            reason = "small/crawling keyword";
            return ProxyFamily.BeastSmall;
        }

        if (ContainsAny(text, "멧돼지", "들개", "개", "소", "돼지", "산양", "코끼리", "거북", "악어", "도마뱀", "늑대", "곰", "가고일", "골렘", "정령", "석상"))
        {
            reason = "large beast/construct keyword";
            return ProxyFamily.BeastLarge;
        }

        if (ContainsAny(text, "원숭이", "좀비", "농부", "병사", "승려", "암살자", "야차", "임프", "주술사", "마법사", "상인", "간수", "죄수", "전사"))
        {
            reason = "humanoid/agile keyword";
            return ProxyFamily.MonkeyMelee;
        }

        reason = "fallback humanoid proxy";
        return ProxyFamily.MonkeyMelee;
    }

    private static bool ContainsAny(string source, params string[] needles)
    {
        if (string.IsNullOrWhiteSpace(source) || needles == null)
            return false;

        for (int i = 0; i < needles.Length; i++)
        {
            string needle = needles[i];
            if (!string.IsNullOrWhiteSpace(needle) && source.Contains(needle.ToLowerInvariant()))
                return true;
        }

        return false;
    }

    private void ExportMarkdownReport(string assetPath)
    {
        RebuildPlan();
        string fullPath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("# Monster Resource Bootstrap Report");
        sb.AppendLine();
        sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Catalog: {AssetDatabase.GetAssetPath(_catalog)}");
        sb.AppendLine($"Rows: {_plan.Count}");
        sb.AppendLine();
        sb.AppendLine("| # | ID | Name | Proxy Family | Proxy | Reason |");
        sb.AppendLine("|---:|---|---|---|---|---|");
        for (int i = 0; i < _plan.Count; i++)
        {
            PlanRow row = _plan[i];
            sb.AppendLine($"| {i + 1} | {Escape(row.Entry.monsterId)} | {Escape(row.Entry.displayName)} | {row.Family} | {Escape(row.Proxy != null ? row.Proxy.displayName : "missing")} | {Escape(row.Reason)} |");
        }

        File.WriteAllText(fullPath, sb.ToString(), Encoding.UTF8);
        AssetDatabase.Refresh();
        Debug.Log($"[MonsterResourceBootstrapper] Report exported: {assetPath}");
    }

    private static string Escape(string value)
    {
        return string.IsNullOrEmpty(value) ? string.Empty : value.Replace("|", "\\|");
    }

    private static List<T> CopyList<T>(List<T> source)
    {
        return source != null ? new List<T>(source) : new List<T>();
    }
}
