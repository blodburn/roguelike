using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static class MonsterLanguagePackUtility
{
    private const string NamePrefix = "name_";
    private const string DescriptionPrefix = "desc_";

    public static bool TryLoadLanguagePacks(string folderAssetPath, out Dictionary<string, Dictionary<string, string>> packs, out List<string> codes, out string error)
    {
        packs = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        codes = new List<string>();
        error = string.Empty;

        string resolvedFolderPath = ResolveFolderPath(folderAssetPath);
        if (string.IsNullOrWhiteSpace(resolvedFolderPath))
        {
            error = "언어팩 폴더 경로가 비어 있습니다.";
            return false;
        }

        if (!Directory.Exists(resolvedFolderPath))
        {
            error = $"언어팩 폴더를 찾을 수 없습니다.\n{resolvedFolderPath}";
            return false;
        }

        string[] files = Directory.GetFiles(resolvedFolderPath, "*.json", SearchOption.TopDirectoryOnly);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < files.Length; i++)
        {
            string filePath = files[i];
            string code = Path.GetFileNameWithoutExtension(filePath)?.Trim();
            if (string.IsNullOrWhiteSpace(code))
                continue;

            JObject root = JObject.Parse(File.ReadAllText(filePath));
            Dictionary<string, string> table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (JProperty property in root.Properties())
                table[property.Name] = property.Value?.Value<string>() ?? string.Empty;

            packs[code] = table;
            codes.Add(code);
        }

        return true;
    }

    public static string NormalizeNameToken(string value)
    {
        return NormalizeToken(value, NamePrefix);
    }

    public static string NormalizeDescriptionToken(string value)
    {
        return NormalizeToken(value, DescriptionPrefix);
    }

    public static string BuildNameLookupKey(string token)
    {
        string normalized = NormalizeNameToken(token);
        return string.IsNullOrWhiteSpace(normalized) ? string.Empty : $"{NamePrefix}{normalized}";
    }

    public static string BuildDescriptionLookupKey(string token)
    {
        string normalized = NormalizeDescriptionToken(token);
        return string.IsNullOrWhiteSpace(normalized) ? string.Empty : $"{DescriptionPrefix}{normalized}";
    }

    public static string ResolveName(Dictionary<string, Dictionary<string, string>> packs, string code, string token)
    {
        return ResolveValue(packs, code, BuildNameLookupKey(token));
    }

    public static string ResolveDescription(Dictionary<string, Dictionary<string, string>> packs, string code, string token)
    {
        return ResolveValue(packs, code, BuildDescriptionLookupKey(token));
    }

    public static bool HasNameKey(Dictionary<string, Dictionary<string, string>> packs, string code, string token)
    {
        return HasLookupKey(packs, code, BuildNameLookupKey(token));
    }

    public static bool HasDescriptionKey(Dictionary<string, Dictionary<string, string>> packs, string code, string token)
    {
        return HasLookupKey(packs, code, BuildDescriptionLookupKey(token));
    }

    private static string ResolveValue(Dictionary<string, Dictionary<string, string>> packs, string code, string lookupKey)
    {
        if (packs == null || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(lookupKey))
            return string.Empty;

        if (!packs.TryGetValue(code.Trim(), out Dictionary<string, string> table) || table == null)
            return string.Empty;

        return table.TryGetValue(lookupKey.Trim(), out string value) ? value ?? string.Empty : string.Empty;
    }

    private static bool HasLookupKey(Dictionary<string, Dictionary<string, string>> packs, string code, string lookupKey)
    {
        if (packs == null || string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(lookupKey))
            return false;

        return packs.TryGetValue(code.Trim(), out Dictionary<string, string> table) &&
               table != null &&
               table.ContainsKey(lookupKey.Trim());
    }

    private static string NormalizeToken(string value, string prefix)
    {
        string trimmed = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return trimmed.Substring(prefix.Length).Trim();
        return trimmed;
    }

    private static string ResolveFolderPath(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return string.Empty;

        string trimmed = assetPath.Trim();
        if (Path.IsPathRooted(trimmed))
            return trimmed;

        if (trimmed.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || string.Equals(trimmed, "Assets", StringComparison.OrdinalIgnoreCase))
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
            if (!string.IsNullOrWhiteSpace(projectRoot))
                return Path.GetFullPath(Path.Combine(projectRoot, trimmed));
        }

        return Path.GetFullPath(trimmed);
    }
}
