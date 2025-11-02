using System;
using System.Collections.Generic;          // New!

public static class PerkRegistry           // New!
{
    private static readonly Dictionary<string, Type> map = new() // New!
    {
        { "grenadeToss", typeof(Perk_GrenadeToss) },{ "driveByShooting", typeof(Perk_DriveByShooting) },
        //{ "medic",       typeof(Perk_Medic) }                  // Commented out for now
        // add more here
            { "tankentrenched", typeof(Perk_TankEntrenched) }, // New!
};

    public static Type GetType(string id) =>                     // New!
        map.TryGetValue(id, out var t) ? t : null;

    public static void Register(PerkDefinition def)              // New!
    {
        if (!map.ContainsKey(def.perkId))
        {
            var logic = def.GetComponent<PerkLogic>();
            if (logic != null)
                map[def.perkId] = logic.GetType();
        }
    }
}
