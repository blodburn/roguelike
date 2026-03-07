using Core;
using UnityEngine;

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

        protected override void Awake()
        {
            base.Awake();
            CurrentState = GameState.Gameplay; // Default for now
        }

        public void ChangeState(GameState newState)
        {
            CurrentState = newState;
            // Dispatch events here if needed
            Debug.Log($"Game State Changed to: {newState}");
        }

        private void Update()
        {
            // Global debug inputs or state management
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
