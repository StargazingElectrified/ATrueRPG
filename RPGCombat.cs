using System.Collections;
using System.Collections.Generic;
using UnityEngine;



[System.Serializable]
public class CombatStats
{
    public int maxHp       = 30;
    public int currentHp;
    public int attack      = 8;
    public int defense     = 3;
    public int speed       = 5;
    public int critChance  = 10;  
    public int critMultiplier = 2;

    public void Init() => currentHp = maxHp;
    public bool IsAlive => currentHp > 0;
}

public enum StatusEffect { None, Poisoned, Stunned, Shielded, Burning }

[System.Serializable]
public class ActiveStatus
{
    public StatusEffect effect;
    public int          remainingTurns;
    public int          tickDamage;
}



public static class RPGCombat
{
    public struct HitResult
    {
        public int  Damage;
        public bool IsCrit;
        public bool IsKill;
    }


    public static HitResult ResolveAttack(CombatStats attacker, CombatStats defender)
    {
        int rawDamage = Mathf.Max(1, attacker.attack - defender.defense);

        bool isCrit = Random.Range(0, 100) < attacker.critChance;
        if (isCrit) rawDamage *= attacker.critMultiplier;

        defender.currentHp = Mathf.Max(0, defender.currentHp - rawDamage);

        return new HitResult
        {
            Damage = rawDamage,
            IsCrit = isCrit,
            IsKill = !defender.IsAlive
        };
    }

    public static void ApplyStatus(List<ActiveStatus> statuses, StatusEffect effect, int turns, int tickDmg = 0)
    {
        // Refresh if already present
        foreach (var s in statuses)
        {
            if (s.effect == effect) { s.remainingTurns = turns; return; }
        }
        statuses.Add(new ActiveStatus { effect = effect, remainingTurns = turns, tickDamage = tickDmg });
    }


    public static int TickStatuses(List<ActiveStatus> statuses, CombatStats target)
    {
        int totalDmg = 0;
        for (int i = statuses.Count - 1; i >= 0; i--)
        {
            var s = statuses[i];
            if (s.effect == StatusEffect.Poisoned || s.effect == StatusEffect.Burning)
            {
                target.currentHp = Mathf.Max(0, target.currentHp - s.tickDamage);
                totalDmg += s.tickDamage;
            }
            s.remainingTurns--;
            if (s.remainingTurns <= 0) statuses.RemoveAt(i);
        }
        return totalDmg;
    }

    public static bool HasStatus(List<ActiveStatus> statuses, StatusEffect effect)
    {
        foreach (var s in statuses)
            if (s.effect == effect) return true;
        return false;
    }
}



public class RPGPlayer : MonoBehaviour, ICombatant
{
    [Header("Stats")]
    [SerializeField] public CombatStats stats = new();

    [Header("Levelling")]
    [SerializeField] private int xpToNextLevel = 100;
    [SerializeField] private int statGainPerLevel = 2;

    public string Name    => "Player";
    public int    Speed   => stats.speed;
    public bool   IsAlive => stats.IsAlive;

    public int   Level    { get; private set; } = 1;
    public int   CurrentXP{ get; private set; } = 0;

    public List<ActiveStatus> Statuses { get; } = new();


    public System.Action<RPGCombat.HitResult, ICombatant> OnAttacked;
    public System.Action<int>  OnXPGained;
    public System.Action<int>  OnLevelUp;
    public System.Action       OnDied;

    private RPGEnemy selectedTarget;

    private void Start()
    {
        stats.Init();
        TurnManager.Instance?.Register(this);
        RPGDungeonUI.Instance?.RefreshPlayerPanel(this);
    }



    public IEnumerator TakeTurnAsync()
    {

        yield return null;
    }



    public void AttackTarget(RPGEnemy target)
    {
        if (!TurnManager.Instance.IsPlayerTurn) return;


        int tickDmg = RPGCombat.TickStatuses(Statuses, stats);

        var result = RPGCombat.ResolveAttack(stats, target.Stats);
        OnAttacked?.Invoke(result, target);
        RPGDungeonUI.Instance?.ShowCombatLog($"You hit {target.Name} for {result.Damage}{(result.IsCrit?" (CRIT!)":"")} damage.");

        if (result.IsKill)
        {
            GainXP(target.XPReward);
            target.Die();
        }

        TurnManager.Instance.EndPlayerTurn();
    }

    public void UseSkill(SkillData skill, RPGEnemy target)
    {
        if (!TurnManager.Instance.IsPlayerTurn) return;
        if (!Inventory.Instance.HasItem(skill.RequiredItem)) return;

        skill.Execute(this, target);
        TurnManager.Instance.EndPlayerTurn();
    }



    public void ReceiveDamage(int damage)
    {
        stats.currentHp = Mathf.Max(0, stats.currentHp - damage);
        RPGDungeonUI.Instance?.RefreshPlayerPanel(this);

        if (!stats.IsAlive)
        {
            OnDied?.Invoke();
            RPGDungeonUI.Instance?.ShowGameOver();
        }
    }


    public void GainXP(int amount)
    {
        CurrentXP += amount;
        OnXPGained?.Invoke(amount);
        RPGDungeonUI.Instance?.ShowCombatLog($"+{amount} XP");

        if (CurrentXP >= xpToNextLevel) LevelUp();
    }

    private void LevelUp()
    {
        Level++;
        CurrentXP -= xpToNextLevel;
        xpToNextLevel = Mathf.RoundToInt(xpToNextLevel * 1.5f);

        stats.maxHp    += statGainPerLevel;
        stats.currentHp = stats.maxHp;
        stats.attack   += statGainPerLevel;
        stats.defense  += 1;
        stats.speed    += 1;

        OnLevelUp?.Invoke(Level);
        RPGDungeonUI.Instance?.ShowCombatLog($"★ Level Up! Now level {Level}!");
        RPGDungeonUI.Instance?.RefreshPlayerPanel(this);
    }
}



public class RPGEnemy : MonoBehaviour, ICombatant
{
    [Header("Config")]
    [SerializeField] private string enemyName = "Goblin";
    [SerializeField] public  CombatStats stats = new();
    [SerializeField] private int xpReward = 25;
    [SerializeField] private EnemyAIType aiType = EnemyAIType.Aggressive;

    public string Name    => enemyName;
    public int    Speed   => stats.speed;
    public bool   IsAlive => stats.IsAlive;
    public int    XPReward => xpReward;
    public CombatStats Stats => stats;

    public List<ActiveStatus> Statuses { get; } = new();

    public enum EnemyAIType { Aggressive, Defensive, Random }

    private RPGPlayer player;

    private void Start()
    {
        stats.Init();
        player = FindObjectOfType<RPGPlayer>();
        TurnManager.Instance?.Register(this);
    }



    public IEnumerator TakeTurnAsync()
    {
        if (!IsAlive || player == null) yield break;


        int tickDmg = RPGCombat.TickStatuses(Statuses, stats);
        if (tickDmg > 0)
            RPGDungeonUI.Instance?.ShowCombatLog($"{Name} takes {tickDmg} tick damage.");

        if (RPGCombat.HasStatus(Statuses, StatusEffect.Stunned))
        {
            RPGDungeonUI.Instance?.ShowCombatLog($"{Name} is stunned and skips their turn.");
            yield return new WaitForSeconds(0.5f);
            yield break;
        }

        yield return new WaitForSeconds(0.6f); 

        switch (aiType)
        {
            case EnemyAIType.Aggressive: DoAggressiveAI(); break;
            case EnemyAIType.Defensive:  DoDefensiveAI();  break;
            default:                     DoRandomAI();     break;
        }

        yield return new WaitForSeconds(0.4f);
    }

    private void DoAggressiveAI()
    {
        var result = RPGCombat.ResolveAttack(stats, player.stats);
        RPGDungeonUI.Instance?.ShowCombatLog(
            $"{Name} attacks you for {result.Damage}{(result.IsCrit?" (CRIT!)":"")} damage.");
        player.ReceiveDamage(result.Damage);
    }

    private void DoDefensiveAI()
    {

        if (stats.currentHp < stats.maxHp * 0.4f)
        {
            int heal = Mathf.RoundToInt(stats.maxHp * 0.2f);
            stats.currentHp = Mathf.Min(stats.maxHp, stats.currentHp + heal);
            RPGDungeonUI.Instance?.ShowCombatLog($"{Name} regenerates {heal} HP.");
        }
        else DoAggressiveAI();
    }

    private void DoRandomAI()
    {
        if (Random.value > 0.3f) DoAggressiveAI();
        else DoDefensiveAI();
    }

    public void Die()
    {
        TurnManager.Instance?.Unregister(this);
        Destroy(gameObject, 0.5f);
    }
}



[CreateAssetMenu(fileName = "NewSkill", menuName = "RPG/Skill")]
public class SkillData : ScriptableObject
{
    public string skillName   = "Fireball";
    public string description = "Deal 2x attack damage and apply Burning.";
    public int    mpCost      = 5;
    public string RequiredItem = ""; 

    public void Execute(RPGPlayer caster, RPGEnemy target)
    {

        int dmg = caster.stats.attack * 2;
        target.Stats.currentHp = Mathf.Max(0, target.Stats.currentHp - dmg);
        RPGCombat.ApplyStatus(target.Statuses, StatusEffect.Burning, 3, tickDmg: 3);
        RPGDungeonUI.Instance?.ShowCombatLog($"You cast {skillName} for {dmg} damage + Burning!");

        if (!target.Stats.IsAlive)
        {
            caster.GainXP(target.XPReward);
            target.Die();
        }
    }
}
