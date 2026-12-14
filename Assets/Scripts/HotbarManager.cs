using UnityEngine;
using UnityEngine.InputSystem;

public class HotbarManager : MonoBehaviour
{
    [SerializeField] private HotbarSlot[] slots;
    [SerializeField] private InventoryCatalog catalog;

    private int selectedSlot = 0;

    public int SelectedSlotIndex => selectedSlot;
    public InventoryCatalog Catalog => catalog;
    public int SlotCount => slots != null ? slots.Length : 0;
    public HotbarSlot GetSlot(int index) => slots != null && index >= 0 && index < slots.Length ? slots[index] : null;
    public InventoryItem SelectedItem => GetSlot(selectedSlot)?.Item;
    public bool IsPackagingWandSelected => SelectedItem?.ItemType == InventoryItemType.PackagingWand;

    public bool AssignItem(int index, InventoryItem item)
    {
        var slot = GetSlot(index);
        if (slot == null || item == null ||
            (item.Prefab == null && item.ItemType != InventoryItemType.PackagingWand)) return false;
        slot.SetItem(item);
        return true;
    }

    public Block SelectedBlock => GetSlot(selectedSlot)?.BlockPrefab;

    private void Start()
    {
        foreach (var slot in slots ?? System.Array.Empty<HotbarSlot>())
            if (slot != null) slot.RefreshIcon(catalog);
        if (slots != null && slots.Length > 0)
            SelectSlot(0);
    }

    private void Update()
    {
        if (PauseManager.IsPaused || InventoryGrid.IsOpen || InventoryGrid.ClosedThisFrame ||
            Player.IsTypingSignalLabel || PackagingWandController.IsConfirmationOpen) return;
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame)
        {
            SelectSlot(0);
        }
        else if (Keyboard.current.digit2Key.wasPressedThisFrame)
        {
            SelectSlot(1);
        }
        else if (Keyboard.current.digit3Key.wasPressedThisFrame)
        {
            SelectSlot(2);
        }
        else if (Keyboard.current.digit4Key.wasPressedThisFrame)
        {
            SelectSlot(3);
        }
        else if (Keyboard.current.digit5Key.wasPressedThisFrame)
        {
            SelectSlot(4);
        }
        else if (Keyboard.current.digit6Key.wasPressedThisFrame)
        {
            SelectSlot(5);
        }
        else if (Keyboard.current.digit7Key.wasPressedThisFrame)
        {
            SelectSlot(6);
        }
        else if (Keyboard.current.digit8Key.wasPressedThisFrame)
        {
            SelectSlot(7);
        }
        else if (Keyboard.current.digit9Key.wasPressedThisFrame)
        {
            SelectSlot(8);
        }
        else
        {
            ScrollSelection(KeybindSettings.ReadHotbarScroll());
        }
    }

    /// <summary>Moves the selection one slot per scroll event: up selects the previous slot.</summary>
    public void ScrollSelection(float scroll)
    {
        if (slots == null || slots.Length == 0 || scroll == 0) return;
        SelectSlot(scroll > 0
            ? (selectedSlot - 1 + slots.Length) % slots.Length
            : (selectedSlot + 1) % slots.Length);
    }

    /// <summary>The leftmost slot without an item, or -1 when every slot is filled.</summary>
    public int FirstEmptySlot()
    {
        for (int i = 0; i < SlotCount; i++)
            if (GetSlot(i) != null && GetSlot(i).Item == null && GetSlot(i).BlockPrefab == null) return i;
        return -1;
    }

    public void SelectSlot(int index)
    {
        if (slots == null || index < 0 || index >= slots.Length)
            return;

        selectedSlot = index;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
                slots[i].SetSelected(i == selectedSlot);
        }
    }
}
