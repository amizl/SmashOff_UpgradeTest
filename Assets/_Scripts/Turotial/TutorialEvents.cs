// Assets/_Scripts/Tutorial/TutorialEvents.cs  // New!
using System;
using UnityEngine;

public static class TutorialEvents 
{
    public static event Action<string> UnitSpawned;              
    public static event Action<Vector2Int, Vector2Int> UnitMoved;
    public static event Action EndTurnPressed;                   
    public static event Action<string> PerkUsed;                 
    public static event Action TurnBegan;                       
    public static void RaiseTurnBegan() => TurnBegan?.Invoke(); 

    public static event Action<Vector2Int> CellSelected;                      
    public static void RaiseCellSelected(Vector2Int cell) => CellSelected?.Invoke(cell); 
    public static void RaiseUnitSpawned(string unitType) => UnitSpawned?.Invoke(unitType);           
    public static void RaiseUnitMoved(Vector2Int from, Vector2Int to) => UnitMoved?.Invoke(from, to); 
    public static void RaiseEndTurnPressed() => EndTurnPressed?.Invoke();                             
    public static void RaisePerkUsed(string perkId) => PerkUsed?.Invoke(perkId);                      
}
