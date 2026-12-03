using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

public class DestructibleObject : MonoBehaviour, IAbilityInteractable
{
    public bool CanDestroy => true;
    public string OBJECT_KEY => "";

    [SerializeField] private LocalizedString objName;

    public bool CanInteractwithSelectedItem(Item item)
    {
        return false;
    }

    public string GetInteractText()
    {
        if (PlayerManager.Instance.CheckMonsterTransformation())
        {
            // 현재 언어에 맞는 오브젝트 이름을 가져옴
            string localizedObjName = objName.GetLocalizedString();

            return LocalizationHelper.GetLocalizedTextWithParameter("Interact/Destructible", localizedObjName);
        }
        return "";
    }

    public void Interact()
    {

    }

    public void InteractWithAbility()
    {
        PlayerManager.Instance.playerAbility.TryDestroy(gameObject, objName.GetLocalizedString());
    }
}
