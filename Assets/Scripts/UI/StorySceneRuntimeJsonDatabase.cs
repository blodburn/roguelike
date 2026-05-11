using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace UI
{
    public sealed class StorySceneRuntimeJsonEntry
    {
        public string entryKey = string.Empty;
        public string title = string.Empty;
        public string speakerName = string.Empty;
        public string bodyText = string.Empty;
        public string imageSpritePath = string.Empty;
        public string imageTexturePath = string.Empty;
        public string videoClipPath = string.Empty;
        public string fontPath = string.Empty;
        public int titleFontSize;
        public int speakerFontSize;
        public int bodyFontSize;

        public bool HasDisplayableContent()
        {
            return !string.IsNullOrWhiteSpace(title) ||
                   !string.IsNullOrWhiteSpace(speakerName) ||
                   !string.IsNullOrWhiteSpace(bodyText) ||
                   !string.IsNullOrWhiteSpace(imageSpritePath) ||
                   !string.IsNullOrWhiteSpace(imageTexturePath) ||
                   !string.IsNullOrWhiteSpace(videoClipPath);
        }

        public StorySceneRuntimeJsonEntry Clone()
        {
            return new StorySceneRuntimeJsonEntry
            {
                entryKey = entryKey,
                title = title,
                speakerName = speakerName,
                bodyText = bodyText,
                imageSpritePath = imageSpritePath,
                imageTexturePath = imageTexturePath,
                videoClipPath = videoClipPath,
                fontPath = fontPath,
                titleFontSize = titleFontSize,
                speakerFontSize = speakerFontSize,
                bodyFontSize = bodyFontSize
            };
        }

        public void ApplyPatch(StorySceneRuntimeJsonEntry patch)
        {
            if (patch == null)
                return;

            if (!string.IsNullOrWhiteSpace(patch.title))
                title = patch.title;
            if (!string.IsNullOrWhiteSpace(patch.speakerName))
                speakerName = patch.speakerName;
            if (!string.IsNullOrWhiteSpace(patch.bodyText))
                bodyText = patch.bodyText;
            if (!string.IsNullOrWhiteSpace(patch.imageSpritePath))
                imageSpritePath = patch.imageSpritePath;
            if (!string.IsNullOrWhiteSpace(patch.imageTexturePath))
                imageTexturePath = patch.imageTexturePath;
            if (!string.IsNullOrWhiteSpace(patch.videoClipPath))
                videoClipPath = patch.videoClipPath;
            if (!string.IsNullOrWhiteSpace(patch.fontPath))
                fontPath = patch.fontPath;
            if (patch.titleFontSize > 0)
                titleFontSize = patch.titleFontSize;
            if (patch.speakerFontSize > 0)
                speakerFontSize = patch.speakerFontSize;
            if (patch.bodyFontSize > 0)
                bodyFontSize = patch.bodyFontSize;
        }
    }

    public static class StorySceneRuntimeJsonDatabase
    {
        public const string DefaultStorySceneJsonAssetPath = "Assets/json/story_scene.json";
        public const string DefaultStorySceneLangPackFolderPath = "Assets/json/story_scene_langpack";

        private static readonly Dictionary<string, StorySceneRuntimeJsonEntry> EntriesByKey =
            new Dictionary<string, StorySceneRuntimeJsonEntry>(StringComparer.OrdinalIgnoreCase);

        private static string _loadedSourceKey = string.Empty;

        public static bool HasEntry(string storySceneId)
        {
            return TryGetByEntryKey(storySceneId, out _);
        }

        public static bool TryGetByEntryKey(string storySceneId, out StorySceneRuntimeJsonEntry entry)
        {
            entry = null;
            if (string.IsNullOrWhiteSpace(storySceneId))
                return false;

            if (!EnsureLoaded(out _))
                return false;

            return EntriesByKey.TryGetValue(storySceneId.Trim(), out entry);
        }

        private static bool EnsureLoaded(out string error)
        {
            error = string.Empty;
            string languageCode = ResolveLanguageCode();
            if (!TryReadJsonText(DefaultStorySceneJsonAssetPath, out string baseJsonText, out string baseSourceKey, out error))
                return false;

            TryReadLanguagePatch(languageCode, out string langJsonText, out string langSourceKey);
            string combinedSourceKey = baseSourceKey + "|" + langSourceKey;
            if (string.Equals(_loadedSourceKey, combinedSourceKey, StringComparison.Ordinal) && EntriesByKey.Count > 0)
                return true;

            EntriesByKey.Clear();

            try
            {
                JObject baseRoot = JObject.Parse(baseJsonText);
                foreach (JProperty property in baseRoot.Properties())
                {
                    JObject entryObject = property.Value as JObject;
                    if (entryObject == null)
                        continue;

                    StorySceneRuntimeJsonEntry entry = ParseEntry(property.Name, entryObject);
                    if (entry == null)
                        continue;

                    EntriesByKey[property.Name] = entry;
                }

                if (!string.IsNullOrWhiteSpace(langJsonText))
                {
                    JObject langRoot = JObject.Parse(langJsonText);
                    foreach (JProperty property in langRoot.Properties())
                    {
                        JObject entryObject = property.Value as JObject;
                        if (entryObject == null)
                            continue;

                        StorySceneRuntimeJsonEntry patch = ParseEntry(property.Name, entryObject);
                        if (patch == null)
                            continue;

                        if (EntriesByKey.TryGetValue(property.Name, out StorySceneRuntimeJsonEntry existing))
                        {
                            existing.ApplyPatch(patch);
                        }
                        else
                        {
                            EntriesByKey[property.Name] = patch;
                        }
                    }
                }

                _loadedSourceKey = combinedSourceKey;
                return true;
            }
            catch (Exception ex)
            {
                EntriesByKey.Clear();
                _loadedSourceKey = string.Empty;
                error = ex.Message;
                return false;
            }
        }

        private static StorySceneRuntimeJsonEntry ParseEntry(string entryKey, JObject entryObject)
        {
            if (entryObject == null)
                return null;

            return new StorySceneRuntimeJsonEntry
            {
                entryKey = string.IsNullOrWhiteSpace(entryKey) ? string.Empty : entryKey.Trim(),
                title = GetString(entryObject, "title"),
                speakerName = GetString(entryObject, "speakerName"),
                bodyText = GetString(entryObject, "bodyText"),
                imageSpritePath = GetString(entryObject, "imageSpritePath"),
                imageTexturePath = GetString(entryObject, "imageTexturePath"),
                videoClipPath = GetString(entryObject, "videoClipPath"),
                fontPath = GetString(entryObject, "fontPath"),
                titleFontSize = GetInt(entryObject, "titleFontSize", 0),
                speakerFontSize = GetInt(entryObject, "speakerFontSize", 0),
                bodyFontSize = GetInt(entryObject, "bodyFontSize", 0)
            };
        }

        private static string GetString(JObject node, string key)
        {
            if (node == null)
                return string.Empty;

            JToken token = node[key];
            return token == null ? string.Empty : (token.ToString() ?? string.Empty).Trim();
        }

        private static int GetInt(JObject node, string key, int fallback)
        {
            if (node == null)
                return fallback;

            JToken token = node[key];
            return token != null && token.Type != JTokenType.Null ? token.Value<int>() : fallback;
        }

        private static bool TryReadJsonText(string assetPath, out string jsonText, out string sourceKey, out string error)
        {
            jsonText = string.Empty;
            sourceKey = string.Empty;
            error = string.Empty;

#if UNITY_EDITOR
            string editorFilePath = Path.Combine(Directory.GetCurrentDirectory(), assetPath);
            if (File.Exists(editorFilePath))
            {
                jsonText = File.ReadAllText(editorFilePath);
                sourceKey = "file:" + editorFilePath + ":" + File.GetLastWriteTimeUtc(editorFilePath).Ticks;
                if (!string.IsNullOrWhiteSpace(jsonText))
                    return true;
            }

            TextAsset editorAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(assetPath);
            if (editorAsset != null)
            {
                jsonText = editorAsset.text ?? string.Empty;
                sourceKey = "asset:" + editorAsset.GetInstanceID() + ":" + jsonText.GetHashCode();
                if (!string.IsNullOrWhiteSpace(jsonText))
                    return true;
            }
#endif

            string runtimeFilePath = Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length));
            if (File.Exists(runtimeFilePath))
            {
                jsonText = File.ReadAllText(runtimeFilePath);
                sourceKey = "file:" + runtimeFilePath + ":" + File.GetLastWriteTimeUtc(runtimeFilePath).Ticks;
                return !string.IsNullOrWhiteSpace(jsonText);
            }

            error = Path.GetFileName(assetPath) + "을 읽지 못했습니다.";
            return false;
        }

        private static bool TryReadLanguagePatch(string languageCode, out string jsonText, out string sourceKey)
        {
            jsonText = string.Empty;
            sourceKey = string.Empty;
            if (string.IsNullOrWhiteSpace(languageCode))
                return false;

            string assetPath = DefaultStorySceneLangPackFolderPath + "/" + languageCode + ".json";
            return TryReadJsonText(assetPath, out jsonText, out sourceKey, out _);
        }

        private static string ResolveLanguageCode()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Korean:
                    return "ko";
                case SystemLanguage.Japanese:
                    return "ja";
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.ChineseTraditional:
                    return "zh";
                case SystemLanguage.Spanish:
                    return "es";
                case SystemLanguage.Thai:
                    return "th";
                default:
                    return "en";
            }
        }
    }
}
