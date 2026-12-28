using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DeepSeaItemInSubmarine : MonoBehaviour
{
    private ItemEquipController _itemEquipController;

    private void Awake()
    {
        _itemEquipController = GetComponent<ItemEquipController>();
    }

    public void Use(Item item)
    {
        if (item == null || _itemEquipController == null)
            return;

        Debug.Log("잠수복 착용");

        switch (item.ItemName)
        {
            case "DivingSuit":
                _itemEquipController.ToggleDivingSuit();
                break;
        }
    }
}
