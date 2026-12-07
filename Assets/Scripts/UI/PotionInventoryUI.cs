using UnityEngine;
using TMPro;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PotionInventoryUI : MonoBehaviour
{
    public Image potionIcon;
    public TMP_Text countText;

    public Sprite healthPotionSprite;
    public int currentCount = 3;
    public int startingCount = 3;

    public UnityEvent onUsePotion;

    private void Awake()
    {
        currentCount = Mathf.Max(0, startingCount);
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        RefreshUI();
    }

    // Update is called once per frame
    void Update()
    {
        //blocks using potion while in start/win/loss screen
        if (Time.timeScale == 0f) return;

        bool pressedOne = false;

        if (Keyboard.current != null)
        {
            pressedOne = Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame;
        }
        else
        {
            pressedOne = Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
        }
        if (pressedOne)
        {
            TryUsePotion();
        }
    }

    // can be called by another script once it's been detected that a player has walked over a potion
    public void AddPotion(int amount = 1)
    {
        if (amount <= 0) return;

        currentCount += amount;
        RefreshUI();
    }

    // again can be called by another script if a specific amount needs to be set
    public void SetPotionCount(int newCount)
    {
        currentCount = Mathf.Max(0, newCount);
        RefreshUI();
    }

    public void TryUsePotion()
    {
        if (currentCount <= 0) return;

        currentCount--;
        RefreshUI();

        //calls function from potion script to use/activate it
        onUsePotion?.Invoke();
    }

    [ContextMenu("RefreshUI")]
    public void RefreshUI()
    {
        if (potionIcon != null)
        {
            if (healthPotionSprite != null)
            {
                potionIcon.sprite = healthPotionSprite;
            }

            potionIcon.enabled = true;
        }

        if (countText != null)
        {
            countText.text = currentCount.ToString();
        }
    }

    [ContextMenu("TestPickup")]
    private void TestPickup()
    {
        AddPotion(1);
    }
}
