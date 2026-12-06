using UnityEngine;
using TMPro;
using UnityEngine.UI;
public class HealthBar : MonoBehaviour
{
    [HideInInspector]
    public Player character;

    public Image[] barLayers = new Image[4];

    public float moveSpeed = 4f;

    public float displayedFill = 1f;

    // Update is called once per frame
    void Update()
    {
        if (character == null && GameManager.sharedInstance != null)
        {
            character = GameManager.sharedInstance.CurrentPlayer;
        }

        if (character != null) 
        {
            float maxHp = character.startingHitPoints > 0f ? character.startingHitPoints : 100f;
            UpdateBar(character.hitPoints, maxHp);
        }
    }

    private void UpdateBar(float currentHp, float maxHp)
    {
        float safeMax = maxHp > 0f ? maxHp : 100f;
        float targetFill = Mathf.Clamp01(currentHp / safeMax);
        
        displayedFill = moveSpeed > 0f
            ? Mathf.Lerp(displayedFill, targetFill, Time.deltaTime * moveSpeed)
            : targetFill;

        ApplyFillAndColor(displayedFill);
    }

    private void ApplyFillAndColor(float fill)
    {
        if (barLayers == null || barLayers.Length == 0) return;

        float progress = (1f - fill) * (barLayers.Length - 1);

        for (int i = 0; i < barLayers.Length; i++)
        {
            if (barLayers[i] == null) continue;

            barLayers[i].fillAmount = fill;

            float alpha = (i == 0) ? 1f : Mathf.Clamp01(progress - (i - 1));
            Color c = barLayers[i].color;
            c.a = alpha;
            barLayers[i].color = c;
        }
    }
}
