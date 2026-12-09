using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class InventoryDisplay : MonoBehaviour
{
    public TrinketInventory inventory;

    private InputAction toggleInput;

    [SerializeField] private GameObject slotPrefab;
    [SerializeField] private GameObject inventoryPanel;
    private bool inventoryVisible = false;

    public int StartingX;
    public int StartingY;
    public int X_Axis_Space = 100;
    public int Y_Axis_Space = 100;

    [Min(1)]
    public int columnNumber = 4;

    private readonly List<GameObject> displayedSlots = new List<GameObject>();

    void Awake()
    {
        var input = inventory.gameObject.GetComponent<UnityEngine.InputSystem.PlayerInput>();
        inventoryVisible = inventoryPanel.activeSelf;
        //toggleInput = input.actions.FindAction("Player/")
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private void OnEnable()
    {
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

    private void Update()
    {
        /*if(Keyboard.current.fKey.wasPressedThisFrame)
        {
            Toggle();
        }*/
    }

    public void Toggle()
    {
        inventoryVisible = !inventoryVisible;
        RefreshPanelVisibility();
    }
    
    private void RefreshPanelVisibility()
    {
        bool hasTrinkets = inventory.playerTrinkets.Exists(
            slot => slot != null &&
                slot.Trinket != null &&
                slot.amount > 0 
            );

        inventoryPanel.SetActive(inventoryVisible && hasTrinkets);
    }

    public void CreateDisplay()
    {
        int displayIndex = 0;

        foreach (InventorySlot slot in inventory.playerTrinkets)
        {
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

        RefreshPanelVisibility();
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
