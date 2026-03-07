#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace SAMSARA.EditorTools
{
    /// <summary>
    /// Forces MCP For Unity EditorPrefs to stable local-HTTP values so that
    /// transport/endpoint drift does not repeatedly break sessions.
    /// </summary>
    [InitializeOnLoad]
    internal static class McpConnectionStabilityBootstrap
    {
        private const string UseHttpTransportKey = "MCPForUnity.UseHttpTransport";
        private const string HttpTransportScopeKey = "MCPForUnity.HttpTransportScope";
        private const string HttpBaseUrlKey = "MCPForUnity.HttpUrl";
        private const string HttpRemoteBaseUrlKey = "MCPForUnity.HttpRemoteUrl";
        private const string ResumeHttpAfterReloadKey = "MCPForUnity.ResumeHttpAfterReload";
        private const string ResumeStdioAfterReloadKey = "MCPForUnity.ResumeStdioAfterReload";
        private const string WebSocketUrlOverrideKey = "MCPForUnity.WebSocketUrl";
        private const string ProjectScopedToolsLocalHttpKey = "MCPForUnity.ProjectScopedTools.LocalHttp";

        private const string StableHttpBaseUrl = "http://127.0.0.1:8080";

        static McpConnectionStabilityBootstrap()
        {
            ApplyStableSettings(false);
        }

        [MenuItem("Tools/SAMSARA/MCP/Apply Stable Session Settings")]
        private static void ApplyStableSettingsMenu()
        {
            ApplyStableSettings(true);
        }

        private static void ApplyStableSettings(bool forceLog)
        {
            bool changed = false;
            changed |= SetBool(UseHttpTransportKey, true);
            changed |= SetString(HttpTransportScopeKey, "local");
            changed |= SetString(HttpBaseUrlKey, StableHttpBaseUrl);
            changed |= SetString(HttpRemoteBaseUrlKey, string.Empty);
            changed |= SetBool(ResumeHttpAfterReloadKey, true);
            changed |= SetBool(ResumeStdioAfterReloadKey, false);
            changed |= SetString(WebSocketUrlOverrideKey, string.Empty);
            changed |= SetBool(ProjectScopedToolsLocalHttpKey, true);

            if (forceLog || changed)
            {
                Debug.Log(
                    "[MCP] Applied stable session settings: HTTP(local) + 127.0.0.1:8080 + resume-after-reload.",
                    null);
            }
        }

        private static bool SetBool(string key, bool value)
        {
            bool current = EditorPrefs.GetBool(key, !value);
            if (current == value)
                return false;

            EditorPrefs.SetBool(key, value);
            return true;
        }

        private static bool SetString(string key, string value)
        {
            string current = EditorPrefs.GetString(key, string.Empty);
            if (string.Equals(current, value, System.StringComparison.Ordinal))
                return false;

            EditorPrefs.SetString(key, value);
            return true;
        }
    }
}
#endif
