using UnityEngine;
using InputSystem;

public class AttackButton : MonoBehaviour
{
    public static AttackButton Instance;

    [Header("Visual Settings")]
    public Sprite buttonSprite;
    public Vector2 position = new Vector2(100, 100); // Distance from bottom-right
    public float size = 100f;
    
    [Header("Input Settings")]
    public bool isPressed = false;

    private Texture2D buttonTexture;
    private Rect buttonRect;

    private void Awake()
    {
        Instance = this;
        Debug.Log("[AttackButton] Awake called.");
        if (buttonSprite != null)
        {
            buttonTexture = SpriteToTexture(buttonSprite);
            Debug.Log($"[AttackButton] Texture created: {buttonTexture != null}");
        }
    }

    private void Update()
    {
        float screenScale = Screen.height / 1080f;
        float scaledSize = size * screenScale;
        float padding = 200f * screenScale;
        
        // Anchor to Bottom-Right (Screen is Bottom-Left 0,0; OnGUI is Top-Left 0,0)
        buttonRect = new Rect(
            Screen.width - padding - scaledSize / 2,
            Screen.height - padding - scaledSize / 2,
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

        // Feedback to InputReader
        if (InputReader.Instance != null && isPressed)
        {
            // We use a custom method or handle direct flag if needed
            // For now, InputReader's IsAttacking is updated in its own Update usually
        }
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
