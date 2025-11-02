// PerkUITest.cs  (attach to any scene object)
using UnityEngine;

public class PerkUITest : MonoBehaviour
{
    [SerializeField] Transform soldierPerkHolder;

    void Start()
    {
        var prefab = Resources.Load<PerkUI>("Perks/Perk_GrenadeToss");
        if (prefab != null)
            Instantiate(prefab, soldierPerkHolder, false);
    }
}
