using System.Collections.Generic;
using UnityEngine;



[CreateAssetMenu(fileName = "NewItem", menuName = "RPG/Item")]
public class ItemData : ScriptableObject
{
    public string     itemName    = "Health Potion";
    public string     description = "Restores 20 HP.";
    public Sprite     icon;
    public ItemType   type        = ItemType.Consumable;
    public EquipSlot  equipSlot   = EquipSlot.None;
    public int        stackLimit  = 10;

    [Header("Consumable Stats")]
    public int healAmount   = 0;
    public int attackBonus  = 0;
    public int defenseBonus = 0;

    [Header("Equipment Stats")]
    public int equipAttack  = 0;
    public int equipDefense = 0;
    public int equipSpeed   = 0;
}

public enum ItemType  { Consumable, Weapon, Armour, KeyItem }
public enum EquipSlot { None, Weapon, Armour, Accessory }



[System.Serializable]
public class InventorySlot
{
    public ItemData Item;
    public int      Quantity;
    public bool     IsEmpty => Item == null;

    public InventorySlot() { }
    public InventorySlot(ItemData item, int qty) { Item = item; Quantity = qty; }
}


public class Inventory : MonoBehaviour
{

    public static Inventory Instance { get; private set; }

    [Header("Bag")]
    [SerializeField] private int bagSize = 20;

    [Header("Starting Items")]
    [SerializeField] private List<ItemData> startingItems = new();


    public InventorySlot[] Slots { get; private set; }

    public ItemData EquippedWeapon    { get; private set; }
    public ItemData EquippedArmour    { get; private set; }
    public ItemData EquippedAccessory { get; private set; }


    public System.Action OnInventoryChanged;


    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        Slots = new InventorySlot[bagSize];
        for (int i = 0; i < bagSize; i++) Slots[i] = new InventorySlot();

        foreach (var item in startingItems) AddItem(item, 1);
    }

    public bool AddItem(ItemData item, int qty = 1)
    {
        if (item.stackLimit > 1)
        {
            foreach (var slot in Slots)
            {
                if (slot.Item == item && slot.Quantity < item.stackLimit)
                {
                    int canAdd = Mathf.Min(qty, item.stackLimit - slot.Quantity);
                    slot.Quantity += canAdd;
                    qty -= canAdd;
                    if (qty <= 0) { OnInventoryChanged?.Invoke(); return true; }
                }
            }
        }

        foreach (var slot in Slots)
        {
            if (slot.IsEmpty)
            {
                slot.Item     = item;
                slot.Quantity = qty;
                OnInventoryChanged?.Invoke();
                return true;
            }
        }

        Debug.LogWarning("Inventory full!");
        return false;
    }

    public bool RemoveItem(ItemData item, int qty = 1)
    {
        for (int i = 0; i < Slots.Length; i++)
        {
            if (Slots[i].Item == item)
            {
                Slots[i].Quantity -= qty;
                if (Slots[i].Quantity <= 0)
                {
                    Slots[i].Item     = null;
                    Slots[i].Quantity = 0;
                }
                OnInventoryChanged?.Invoke();
                return true;
            }
        }
        return false;
    }

    public bool HasItem(string itemName)
    {
        foreach (var slot in Slots)
            if (!slot.IsEmpty && slot.Item.itemName == itemName && slot.Quantity > 0)
                return true;
        return false;
    }

    public int CountItem(ItemData item)
    {
        int total = 0;
        foreach (var slot in Slots)
            if (slot.Item == item) total += slot.Quantity;
        return total;
    }


    public void UseItem(ItemData item, RPGPlayer player)
    {
        if (item.type != ItemType.Consumable) return;

        if (item.healAmount > 0)
        {
            int heal = Mathf.Min(item.healAmount, player.stats.maxHp - player.stats.currentHp);
            player.stats.currentHp += heal;
            RPGDungeonUI.Instance?.ShowCombatLog($"Used {item.itemName}: restored {heal} HP.");
        }

        RemoveItem(item, 1);
        RPGDungeonUI.Instance?.RefreshPlayerPanel(player);
    }

    public void EquipItem(ItemData item, RPGPlayer player)
    {
        if (item.type != ItemType.Weapon && item.type != ItemType.Armour) return;


        ItemData previous = item.equipSlot switch
        {
            EquipSlot.Weapon    => EquippedWeapon,
            EquipSlot.Armour    => EquippedArmour,
            EquipSlot.Accessory => EquippedAccessory,
            _                   => null
        };

        if (previous != null)
        {
            player.stats.attack  -= previous.equipAttack;
            player.stats.defense -= previous.equipDefense;
            player.stats.speed   -= previous.equipSpeed;
            AddItem(previous, 1);
        }

        switch (item.equipSlot)
        {
            case EquipSlot.Weapon:    EquippedWeapon    = item; break;
            case EquipSlot.Armour:    EquippedArmour    = item; break;
            case EquipSlot.Accessory: EquippedAccessory = item; break;
        }

        player.stats.attack  += item.equipAttack;
        player.stats.defense += item.equipDefense;
        player.stats.speed   += item.equipSpeed;

        RemoveItem(item, 1);
        OnInventoryChanged?.Invoke();
        RPGDungeonUI.Instance?.ShowCombatLog($"Equipped {item.itemName}.");
    }
}
