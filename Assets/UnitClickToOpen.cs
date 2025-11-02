using UnityEngine;
using UnityEngine.EventSystems;

public class UnitClickToOpen : MonoBehaviour
{
    private NetworkUnit unit;

    private void Awake() => unit = GetComponent<NetworkUnit>();

    private void OnMouseUpAsButton()
    {
        Debug.Log("Clicked on " + unit.name);
        if (SelectedUnitPanel.Instance)
        {
            SelectedUnitPanel.Instance.OnUnitClicked(unit);
        }
    }
}
