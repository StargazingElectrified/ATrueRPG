using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;


public static class SaveSystem
{
    private static string SavePath => Path.Combine(Application.persistentDataPath, "dungeon_save.json");


    [System.Serializable]
    public class SaveData
    {
        public PlayerSaveData  player;
        public InventorySaveData inventory;
        public WorldSaveData   world;
    }

    [System.Serializable]
    public class PlayerSaveData
    {
        public int level;
        public int currentXP;
        public int maxHp;
        public int currentHp;
        public int attack;
        public int defense;
        public int speed;
    }

    [System.Serializable]
    public class InventorySaveData
    {
        public List<SlotSaveData> slots = new();
        public string equippedWeapon;
        public string equippedArmour;
        public string equippedAccessory;
    }

    [System.Serializable]
    public class SlotSaveData
    {
        public string itemName;
        public int    quantity;
    }

    [System.Serializable]
    public class WorldSaveData
    {
        public int   dungeonLevel;
        public int   randomSeed;
        public float playerX;
        public float playerY;
    }


    public static void Save(RPGPlayer player, int dungeonLevel, int seed)
    {
        var data = new SaveData
        {
            player = new PlayerSaveData
            {
                level      = player.Level,
                currentXP  = player.CurrentXP,
                maxHp      = player.stats.maxHp,
                currentHp  = player.stats.currentHp,
                attack     = player.stats.attack,
                defense    = player.stats.defense,
                speed      = player.stats.speed
            },
            inventory = BuildInventoryData(),
            world = new WorldSaveData
            {
                dungeonLevel = dungeonLevel,
                randomSeed   = seed,
                playerX      = player.transform.position.x,
                playerY      = player.transform.position.y
            }
        };

        string json = JsonUtility.ToJson(data, prettyPrint: true);
        File.WriteAllText(SavePath, json);
        Debug.Log($"[SaveSystem] Game saved to {SavePath}");
    }


    public static SaveData Load()
    {
        if (!File.Exists(SavePath))
        {
            Debug.Log("[SaveSystem] No save file found.");
            return null;
        }

        string json = File.ReadAllText(SavePath);
        return JsonUtility.FromJson<SaveData>(json);
    }

    public static void ApplyToPlayer(SaveData data, RPGPlayer player)
    {
        if (data?.player == null) return;
        var p = data.player;
        player.stats.maxHp      = p.maxHp;
        player.stats.currentHp  = p.currentHp;
        player.stats.attack     = p.attack;
        player.stats.defense    = p.defense;
        player.stats.speed      = p.speed;
    }

    public static bool SaveExists() => File.Exists(SavePath);

    public static void DeleteSave()
    {
        if (File.Exists(SavePath)) File.Delete(SavePath);
    }

    private static InventorySaveData BuildInventoryData()
    {
        var inv = Inventory.Instance;
        if (inv == null) return new InventorySaveData();

        var saveData = new InventorySaveData
        {
            equippedWeapon    = inv.EquippedWeapon?.itemName    ?? "",
            equippedArmour    = inv.EquippedArmour?.itemName    ?? "",
            equippedAccessory = inv.EquippedAccessory?.itemName ?? ""
        };

        foreach (var slot in inv.Slots)
        {
            if (!slot.IsEmpty)
                saveData.slots.Add(new SlotSaveData { itemName = slot.Item.itemName, quantity = slot.Quantity });
        }

        return saveData;
    }
}


public class RPGDungeonUI : MonoBehaviour
{
    public static RPGDungeonUI Instance { get; private set; }

    [Header("Player Panel")]
    [SerializeField] private Slider     hpSlider;
    [SerializeField] private TextMeshProUGUI hpText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private Slider     xpSlider;

    [Header("Combat Log")]
    [SerializeField] private TextMeshProUGUI combatLogText;
    [SerializeField] private int             logMaxLines = 8;

    [Header("Screens")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private TextMeshProUGUI dungeonLevelText;

    [Header("Action Buttons")]
    [SerializeField] private Button attackButton;
    [SerializeField] private Button potionButton;
    [SerializeField] private Button inventoryButton;

    private Queue<string> logLines = new();
    private RPGPlayer     cachedPlayer;



    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Start()
    {
        gameOverPanel?.SetActive(false);
        inventoryPanel?.SetActive(false);

        attackButton?.onClick.AddListener(OnAttackPressed);
        potionButton?.onClick.AddListener(OnPotionPressed);
        inventoryButton?.onClick.AddListener(ToggleInventory);
    }



    public void RefreshPlayerPanel(RPGPlayer player)
    {
        cachedPlayer = player;

        if (hpSlider) hpSlider.value = (float)player.stats.currentHp / player.stats.maxHp;
        if (hpText)   hpText.text    = $"{player.stats.currentHp} / {player.stats.maxHp} HP";
        if (levelText) levelText.text = $"Lv.{player.Level}";
    }


    public void ShowCombatLog(string message)
    {
        logLines.Enqueue(message);
        while (logLines.Count > logMaxLines) logLines.Dequeue();

        if (combatLogText != null)
            combatLogText.text = string.Join("\n", logLines);
    }


    public void ShowGameOver()   => gameOverPanel?.SetActive(true);
    public void ToggleInventory()=> inventoryPanel?.SetActive(!inventoryPanel.activeSelf);

    public void SetDungeonLevel(int level)
    {
        if (dungeonLevelText) dungeonLevelText.text = $"Floor {level}";
    }


    private void OnAttackPressed()
    {
        if (cachedPlayer == null) return;
        // Find nearest enemy as target (simple approach)
        RPGEnemy nearest = FindClosestEnemy();
        if (nearest != null) cachedPlayer.AttackTarget(nearest);
    }

    private void OnPotionPressed()
    {
        if (cachedPlayer == null || Inventory.Instance == null) return;
        // Use first health potion found
        foreach (var slot in Inventory.Instance.Slots)
        {
            if (!slot.IsEmpty && slot.Item.healAmount > 0)
            {
                Inventory.Instance.UseItem(slot.Item, cachedPlayer);
                return;
            }
        }
        ShowCombatLog("No potions remaining!");
    }

    private RPGEnemy FindClosestEnemy()
    {
        RPGEnemy[] enemies = FindObjectsOfType<RPGEnemy>();
        RPGEnemy nearest = null;
        float minDist = float.MaxValue;

        foreach (var e in enemies)
        {
            if (!e.IsAlive) continue;
            float d = Vector3.Distance(cachedPlayer.transform.position, e.transform.position);
            if (d < minDist) { minDist = d; nearest = e; }
        }
        return nearest;
    }
}
