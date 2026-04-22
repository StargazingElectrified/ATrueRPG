using System.Collections;
using System.Collections.Generic;
using UnityEngine;


public class TurnManager : MonoBehaviour
{

    public static TurnManager Instance { get; private set; }


    private List<ICombatant> initiative = new();
    private int currentIndex = 0;
    private bool processingTurn = false;

    public bool IsPlayerTurn => CurrentActor is RPGPlayer;
    public ICombatant CurrentActor => initiative.Count > 0 ? initiative[currentIndex] : null;


    public System.Action<ICombatant> OnTurnStart;
    public System.Action<ICombatant> OnTurnEnd;
    public System.Action             OnCombatStart;
    public System.Action             OnCombatEnd;


    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }



    public void Register(ICombatant combatant)
    {
        if (!initiative.Contains(combatant))
            initiative.Add(combatant);
    }

    public void Unregister(ICombatant combatant)
    {
        int idx = initiative.IndexOf(combatant);
        if (idx < 0) return;

        initiative.RemoveAt(idx);


        if (idx < currentIndex) currentIndex--;
        if (currentIndex >= initiative.Count) currentIndex = 0;


        if (AllEnemiesDead()) EndCombat();
    }


    public void StartCombat()
    {

        initiative.Sort((a, b) => b.Speed.CompareTo(a.Speed));
        currentIndex = 0;
        OnCombatStart?.Invoke();
        StartCoroutine(TurnLoop());
    }

    private IEnumerator TurnLoop()
    {
        while (true)
        {
            if (initiative.Count == 0) yield break;

            ICombatant actor = initiative[currentIndex];

            if (actor == null || !actor.IsAlive)
            {
                AdvanceTurn();
                continue;
            }

            processingTurn = true;
            OnTurnStart?.Invoke(actor);


            if (actor is RPGPlayer)
            {
                yield return new WaitUntil(() => !processingTurn);
            }
            else
            {
                yield return StartCoroutine(actor.TakeTurnAsync());
                processingTurn = false;
            }

            OnTurnEnd?.Invoke(actor);

            yield return new WaitForSeconds(0.15f); 

            AdvanceTurn();
        }
    }


    public void EndPlayerTurn()
    {
        if (IsPlayerTurn && processingTurn)
            processingTurn = false;
    }

    private void AdvanceTurn()
    {
        currentIndex = (currentIndex + 1) % Mathf.Max(1, initiative.Count);
    }

    private bool AllEnemiesDead()
    {
        foreach (var c in initiative)
            if (c is RPGEnemy && c.IsAlive) return false;
        return true;
    }

    private void EndCombat()
    {
        StopAllCoroutines();
        OnCombatEnd?.Invoke();
    }
}



public interface ICombatant
{
    string Name    { get; }
    int    Speed   { get; }
    bool   IsAlive { get; }

    System.Collections.IEnumerator TakeTurnAsync();
}
