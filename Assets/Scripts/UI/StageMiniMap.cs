using UnityEngine;
using World;

namespace UI
{
    /// <summary>
    /// Top-right minimap that visualizes walkable/non-walkable cells from AdaptiveMapGenerator.
    /// </summary>
    public class StageMiniMap : MonoBehaviour
    {
        [Header("Layout")]
        [SerializeField, Min(120f)] private float mapPixelSize = 220f;
        [SerializeField, Min(4f)] private float margin = 16f;
        [SerializeField, Min(0.05f)] private float refreshInterval = 0.25f;

        [Header("Colors")]
        [SerializeField] private Color panelColor = new Color(0f, 0f, 0f, 0.55f);
        [SerializeField] private Color borderColor = new Color(0.9f, 0.9f, 0.9f, 0.95f);
        [SerializeField] private Color roadColor = new Color(0.22f, 0.78f, 0.35f, 0.95f);
        [SerializeField] private Color wallColor = new Color(0.2f, 0.2f, 0.2f, 0.95f);
        [SerializeField] private Color playerColor = new Color(1f, 0.25f, 0.25f, 1f);
        [SerializeField] private Color entryColor = new Color(0.35f, 0.95f, 1f, 1f);
        [SerializeField] private Color exitColor = new Color(1f, 0.85f, 0.25f, 1f);

        private AdaptiveMapGenerator _generator;
        private Transform _player;
        private StageDefinition _lastStage;
        private Texture2D _mapTexture;
        private Texture2D _pixel;
        private RectInt _mapBounds;
        private float _nextRefreshTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<StageMiniMap>() != null)
                return;

            GameObject go = new GameObject("StageMiniMap");
            go.AddComponent<StageMiniMap>();
            DontDestroyOnLoad(go);
        }

        private void Awake()
        {
            EnsurePixelTexture();
            TryResolveReferences();
            _nextRefreshTime = 0f;
            RebuildMapTexture();
        }

        private void OnEnable()
        {
            TryResolveReferences();
            _nextRefreshTime = 0f;
            RebuildMapTexture();
        }

        private void Update()
        {
            TryResolveReferences();

            StageDefinition stage = _generator != null ? _generator.CurrentStage : null;
            if (stage != _lastStage)
            {
                _lastStage = stage;
                RebuildMapTexture();
            }

            if (Time.unscaledTime >= _nextRefreshTime)
            {
                _nextRefreshTime = Time.unscaledTime + refreshInterval;
                RebuildMapTexture();
            }
        }

        private void OnGUI()
        {
            if (_generator == null)
                return;

            StageDefinition stage = _generator.CurrentStage;
            if (stage != null && stage != _lastStage)
            {
                _lastStage = stage;
                RebuildMapTexture();
            }

            if (_mapTexture == null || stage == null)
            {
                RebuildMapTexture();
                if (_mapTexture == null)
                    return;
            }

            float scale = Mathf.Clamp(Screen.height / 1080f, 0.65f, 1.25f);
            float size = mapPixelSize * scale;
            float pad = margin * scale;
            Rect mapRect = new Rect(Screen.width - size - pad, pad, size, size);

            DrawSolidRect(new Rect(mapRect.x - 3f, mapRect.y - 3f, mapRect.width + 6f, mapRect.height + 6f), borderColor);
            DrawSolidRect(mapRect, panelColor);
            GUI.DrawTexture(mapRect, _mapTexture, ScaleMode.StretchToFill, false);

            DrawCellMarker(stage.EntranceCell, mapRect, entryColor, 4f * scale);
            DrawCellMarker(stage.ExitCell, mapRect, exitColor, 4f * scale);

            if (_player != null)
            {
                Vector2Int playerCell = _generator.GetCellFromWorldPosition(_player.position);
                DrawCellMarker(playerCell, mapRect, playerColor, 6f * scale);
            }
        }

        private void TryResolveReferences()
        {
            if (_generator == null)
                _generator = FindFirstObjectByType<AdaptiveMapGenerator>();

            if (_player == null)
            {
                GameObject playerGo = GameObject.FindGameObjectWithTag("Player");
                if (playerGo != null)
                    _player = playerGo.transform;
            }
        }

        private void RebuildMapTexture()
        {
            if (_generator == null || _generator.CurrentStage == null)
                return;

            StageDefinition stage = _generator.CurrentStage;
            RectInt bounds = stage.GetMapBounds();
            int width = Mathf.Max(4, bounds.width);
            int height = Mathf.Max(4, bounds.height);

            if (_mapTexture == null || _mapTexture.width != width || _mapTexture.height != height)
            {
                if (_mapTexture != null)
                    Destroy(_mapTexture);

                _mapTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                _mapTexture.filterMode = FilterMode.Point;
                _mapTexture.wrapMode = TextureWrapMode.Clamp;
            }

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector2Int cell = new Vector2Int(bounds.xMin + x, bounds.yMin + y);
                    bool road = _generator.IsRoadCell(cell);
                    pixels[y * width + x] = road ? roadColor : wallColor;
                }
            }

            _mapTexture.SetPixels(pixels);
            _mapTexture.Apply(false, false);
            _mapBounds = bounds;
        }

        private void DrawCellMarker(Vector2Int cell, Rect mapRect, Color color, float markerSize)
        {
            if (_mapBounds.width <= 0 || _mapBounds.height <= 0)
                return;

            float nx = (cell.x - _mapBounds.xMin + 0.5f) / _mapBounds.width;
            float ny = 1f - ((cell.y - _mapBounds.yMin + 0.5f) / _mapBounds.height);

            float px = mapRect.x + nx * mapRect.width;
            float py = mapRect.y + ny * mapRect.height;
            Rect markerRect = new Rect(px - markerSize * 0.5f, py - markerSize * 0.5f, markerSize, markerSize);
            DrawSolidRect(markerRect, color);
        }

        private void DrawSolidRect(Rect rect, Color color)
        {
            EnsurePixelTexture();
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _pixel, ScaleMode.StretchToFill, false);
            GUI.color = prev;
        }

        private void EnsurePixelTexture()
        {
            if (_pixel != null)
                return;

            _pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _pixel.SetPixel(0, 0, Color.white);
            _pixel.Apply(false, true);
        }

        private void OnDestroy()
        {
            if (_mapTexture != null)
            {
                if (Application.isPlaying) Destroy(_mapTexture);
                else DestroyImmediate(_mapTexture);
            }
            if (_pixel != null)
            {
                if (Application.isPlaying) Destroy(_pixel);
                else DestroyImmediate(_pixel);
            }
        }
    }
}
