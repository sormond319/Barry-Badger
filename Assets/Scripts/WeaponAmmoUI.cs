using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class WeaponAmmoUI : MonoBehaviour
{
    public Image weaponIcon;
    public TMP_Text weaponNameTxt;
    public TMP_Text ammoTxt;

    public string weaponName;
    public Sprite weaponSprite;
    public int currentAmmo;
    public int maxAmmo;



    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        RefreshUI();
    }

    // can be used elsewhere to update ammo counts. just give the current amount of ammo and the max ammo for the current weapon being updated
    public void SetAmmo(int current, int max)
    {
        maxAmmo = Mathf.Max(0, max);
        currentAmmo = Mathf.Clamp(current, 0, maxAmmo);
        RefreshUI();
    }

    //can be used elsewhere to change the current weapon in use by giving the new weapon name, new weapon icon, and then the current and max ammo for it as well
    public void SetWeapon(string newName, Sprite newIcon, int currentA, int maxA)
    {
        weaponName = newName;
        weaponSprite = newIcon;
        maxAmmo = Mathf.Max(0, maxA);
        currentAmmo = Mathf.Clamp(currentA, 0, maxAmmo);
        RefreshUI();
    }

    //can be used elsewhere to just add ammo
    public void AddAmmo(int amount)
    {
        currentAmmo = Mathf.Clamp(currentAmmo + amount, 0, maxAmmo);
        RefreshUI();
    }

    [ContextMenu("RefreshUI")]
    public void RefreshUI()
    {
        if (weaponNameTxt != null) 
        {
            weaponNameTxt.text = weaponName;
        }

        if (weaponIcon != null)
        {
            weaponIcon.sprite = weaponSprite;
            weaponIcon.enabled = true;
        }

        if (ammoTxt != null)
        {
            ammoTxt.text = currentAmmo.ToString();
        }
    }
}
