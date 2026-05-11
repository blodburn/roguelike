using Core;
using UnityEngine;
using UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Managers
{
    public class GameManager : PersistentSingleton<GameManager>
    {
        // Example game state enum
        public enum GameState
        {
            Menu,
            Gameplay,
            Paused,
            GameOver
        }

        public GameState CurrentState { get; private set; }

        public static float GlobalSpeedMultiplier { get; private set; } = 1f;

        public static void SetGlobalSpeedMultiplier(float value)
        {
            GlobalSpeedMultiplier = Mathf.Max(0.1f, value);
        }

#if UNITY_EDITOR
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EditorInitGlobalSpeed()
        {
            GlobalSpeedMultiplier = UnityEditor.EditorPrefs.GetFloat("SAMSARA_GlobalSpeedMultiplier", 1f);
        }
#endif

        protected override void Awake()
        {
            base.Awake();
            CurrentState = CharacterSlotBootstrap.ShouldBlockInitialStageLoad
                ? GameState.Menu
                : GameState.Gameplay;
#if UNITY_EDITOR
            GlobalSpeedMultiplier = EditorPrefs.GetFloat("SAMSARA_GlobalSpeedMultiplier", 1f);
#endif
        }

        public void ChangeState(GameState newState)
        {
            CurrentState = newState;
            // Dispatch events here if needed
            Debug.Log($"Game State Changed to: {newState}");
        }

        private void Update()
        {
            if (StorySceneManager.IsOverlayActive)
                return;

            // Global debug inputs or state management
            if (EscapeSystemMenuUI.HandlesEscape)
                return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (CurrentState == GameState.Gameplay)
                    ChangeState(GameState.Paused);
                else if (CurrentState == GameState.Paused)
                    ChangeState(GameState.Gameplay);
            }
        }
    }
}
