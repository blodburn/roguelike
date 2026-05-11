using Items;
using UnityEngine;

namespace Player
{
    [DisallowMultipleComponent]
    public class PlayerItemStorageRuntime : MonoBehaviour
    {
        [SerializeField] private PlayerItemStorage storage;
        [SerializeField] private bool autoCreateRuntimeStorageIfMissing = true;
        [SerializeField] private bool autoSaveOnChange = true;

        private PlayerItemStorage _subscribedStorage;
        private bool _loaded;

        public PlayerItemStorage Storage => storage;

        public static PlayerItemStorageRuntime GetOrCreate()
        {
            PlayerItemStorageRuntime runtime = FindFirstObjectByType<PlayerItemStorageRuntime>();
            if (runtime != null)
            {
                runtime.EnsureReady();
                return runtime;
            }

            GameObject go = new GameObject("PlayerItemStorageRuntime");
            DontDestroyOnLoad(go);
            runtime = go.AddComponent<PlayerItemStorageRuntime>();
            runtime.EnsureReady();
            return runtime;
        }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            EnsureReady();
        }

        private void OnDestroy()
        {
            if (_subscribedStorage != null)
                _subscribedStorage.OnStorageChanged -= HandleStorageChanged;
            _subscribedStorage = null;
        }

        private void OnApplicationQuit()
        {
            Save();
        }

        public void EnsureReady()
        {
            if (storage == null && autoCreateRuntimeStorageIfMissing)
            {
                storage = ScriptableObject.CreateInstance<PlayerItemStorage>();
                storage.name = "RuntimePlayerItemStorage";
            }

            if (storage == null)
                return;

            if (!_loaded)
            {
                storage.Load();
                _loaded = true;
            }

            EnsureStorageChangeSubscription();
        }

        public void Save()
        {
            storage?.Save();
        }

        private void EnsureStorageChangeSubscription()
        {
            if (_subscribedStorage == storage)
                return;

            if (_subscribedStorage != null)
                _subscribedStorage.OnStorageChanged -= HandleStorageChanged;

            _subscribedStorage = storage;
            if (_subscribedStorage != null)
                _subscribedStorage.OnStorageChanged += HandleStorageChanged;
        }

        private void HandleStorageChanged()
        {
            if (autoSaveOnChange)
                Save();
        }
    }
}
