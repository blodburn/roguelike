using UnityEngine;
using InputSystem;

namespace UI
{
    public class RunButton : MonoBehaviour
    {
        public static RunButton Instance;

        [Header("Visual Settings")]
        public Sprite buttonSprite;
        // Position slightly to the left of the attack button (which was at 100, 100)
        public Vector2 position = new Vector2(250, 100); 
        public float size = 80f; // Slightly smaller than attack button
        
        [Header("Input Settings")]
        public bool isPressed = false;

        private Texture2D buttonTexture;
        private Rect buttonRect;

        private void Awake()
        {
            Instance = this;
            if (buttonSprite != null)
            {
                buttonTexture = SpriteToTexture(buttonSprite);
            }
        }

        private void Update()
        {
            float screenScale = Screen.height / 1080f;
            float scaledSize = size * screenScale;
            
            // Anchor to Bottom-Right
            float paddingX = position.x * screenScale;
            float paddingY = position.y * screenScale;

            buttonRect = new Rect(
                Screen.width - paddingX - scaledSize / 2,
                Screen.height - paddingY - scaledSize / 2,
                scaledSize,
                scaledSize
            );

            HandleInput();
        }

        private void HandleInput()
        {
            bool touchOccurred = false;

            // Mouse click check
            if (Input.GetMouseButton(0))
            {
                Vector2 mousePos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                if (buttonRect.Contains(mousePos))
                {
                    touchOccurred = true;
                }
            }

            // Mobile touch check
            if (Input.touchCount > 0)
            {
                foreach (Touch touch in Input.touches)
                {
                    Vector2 touchPos = new Vector2(touch.position.x, Screen.height - touch.position.y);
                    if (buttonRect.Contains(touchPos))
                    {
                        touchOccurred = true;
                        break;
                    }
                }
            }

            isPressed = touchOccurred;
        }

        private void OnGUI()
        {
            GUI.depth = -101; 

            if (buttonTexture == null) return;

            // Simple button draw
            Color originalColor = GUI.color;
            if (isPressed) GUI.color = Color.gray; 
            
            GUI.DrawTexture(buttonRect, buttonTexture);
            
            GUI.color = originalColor;
        }

        private Texture2D SpriteToTexture(Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return null;
            
            Texture2D texture = new Texture2D((int)sprite.rect.width, (int)sprite.rect.height);
            Color[] pixels = sprite.texture.GetPixels(
                (int)sprite.textureRect.x,
                (int)sprite.textureRect.y,
                (int)sprite.textureRect.width,
                (int)sprite.textureRect.height
            );
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
