using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InventoryDisplay : MonoBehaviour
{
    public TrinketInventory inventory;

    [SerializeField] private GameObject slotPrefab;
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private TMP_Text heading;

    public bool IsVisible => inventoryPanel != null && inventoryPanel.activeSelf;

    public int StartingX;
    public int StartingY;
    public int X_Axis_Space = 100;
    public int Y_Axis_Space = 100;

    [Min(1)]
    public int columnNumber = 4;

    private readonly List<GameObject> displayedSlots = new List<GameObject>();

    private void OnEnable()
    {
        if (inventory == null || slotPrefab == null || inventoryPanel == null) return; //-- not hooked up in the inspector
        inventory.onInventoryChanged.AddListener(CreateDisplay);
        CreateDisplay();
    }

    private void OnDisable()
    {
        if (inventory != null)
        {
            inventory.onInventoryChanged.RemoveListener(CreateDisplay);
        }
    }

    //-- https://discussions.unity.com/t/hide-show-my-gui-inventory-with-input/945894
    public void Toggle() => SetVisible(!IsVisible);

    public void SetVisible(bool visible)
    {
        if (inventoryPanel != null) inventoryPanel.SetActive(visible);
    }

    public void CreateDisplay()
    {
        int displayIndex = 0;

        foreach (InventorySlot slot in inventory.playerTrinkets)
        {
            if (slot == null || slot.Trinket == null || slot.amount <= 0) continue; //-- skip empty slots
            GameObject obj;

            if (displayIndex < displayedSlots.Count)
            {
                obj = displayedSlots[displayIndex];
            } else
            {
                obj = Instantiate(slotPrefab, inventoryPanel.transform, false);
                displayedSlots.Add(obj);
            }

            RectTransform rect = obj.GetComponent<RectTransform>();

            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = GetPos(displayIndex);

            Transform iconTransform = obj.transform.Find("Icon");
            Image icon = iconTransform != null
                ? iconTransform.GetComponent<Image>() 
                : null;

            TMP_Text amountText = obj.GetComponentInChildren<TextMeshProUGUI>(true);

            if (icon != null)
            {
                icon.sprite = slot.Trinket.trinketIcon;
                icon.enabled = icon.sprite != null;
                icon.preserveAspect = true;
            }

            if (amountText != null)
            {
                amountText.text = slot.amount.ToString("N0");
            }

            obj.SetActive(true);
            displayIndex++;
        }

        for (int i = displayIndex; i < displayedSlots.Count; i++)
        {
            displayedSlots[i].SetActive(false);
        }

        if (heading != null)
            heading.text = displayIndex == 0 ? "No trinkets collected" : "Trinkets";
    }

    public Vector2 GetPos(int i)
    {
        int columns = Mathf.Max(1, columnNumber);

        return new Vector2(
            StartingX + X_Axis_Space * (i % columns),
            StartingY - Y_Axis_Space * (i / columns)
        );
    }
}
