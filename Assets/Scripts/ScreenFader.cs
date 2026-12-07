using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// A black image covering the whole screen whose transparency can be animated (fade to/from black).
// It builds its own Canvas in code, so there's nothing to set up in the scene: GameManager just
// calls ScreenFader.Create().
public class ScreenFader : MonoBehaviour
{
    private Image image;

    // Makes a new fader on top of everything else on screen, starting fully transparent
    public static ScreenFader Create()
    {
        GameObject faderObject = new GameObject("ScreenFader");

        Canvas canvas = faderObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;     // Drawn over the camera view
        canvas.sortingOrder = 1000;                             // Above every other canvas (the HUD)

        GameObject imageObject = new GameObject("Black");
        imageObject.transform.SetParent(faderObject.transform, false);

        // Stretch the image over the whole canvas: anchors at both corners, no offsets
        RectTransform rect = imageObject.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        ScreenFader fader = faderObject.AddComponent<ScreenFader>();
        fader.image = imageObject.AddComponent<Image>();
        fader.image.color = new Color(0f, 0f, 0f, 0f);
        fader.image.raycastTarget = false;      // Never block clicks on buttons underneath
        return fader;
    }

    // Animate the black from its current opacity to 'targetAlpha' (0 = clear, 1 = black).
    // Use it with StartCoroutine or "yield return" inside another coroutine.
    public IEnumerator FadeTo(float targetAlpha, float duration)
    {
        float startAlpha = image.color.a;
        float time = 0f;

        while (time < duration)
        {
            // unscaledDeltaTime keeps counting even when the game is paused (Time.timeScale = 0),
            // which the win screen does
            time += Time.unscaledDeltaTime;
            SetAlpha(Mathf.Lerp(startAlpha, targetAlpha, time / duration));
            yield return null;      // Wait one frame
        }

        SetAlpha(targetAlpha);
    }

    private void SetAlpha(float alpha)
    {
        Color color = image.color;
        color.a = alpha;
        image.color = color;
    }
}
