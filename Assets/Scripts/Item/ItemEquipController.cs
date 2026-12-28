using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Animations.Rigging;

public class ItemEquipController : MonoBehaviour
{
    [Header("아이템 장착 위치 및 오른손 IK")]
    [SerializeField] private Transform itemViewRoot; // 아이템을 들고 있는 위치
    [SerializeField] private TwoBoneIKConstraint rightHandIK; // 오른손 IK

    [Header("잠수복 착용")]
    [SerializeField] private GameObject divingSuitVisual;

    [Header("오디오")]
    [SerializeField] private AudioClip equipSound;

    public bool IsDivingSuitEquipped { get; private set; }

    private GameObject _heldItemObject; // 현재 장착된 아이템 오브젝트
    private Item _heldItemData; // 현재 장착된 아이템 데이터

    public bool HasItem => _heldItemObject != null;
    public Item HeldItemData => _heldItemData;
    public GameObject HeldItemObject => _heldItemObject;

    /// <summary>
    /// 아이템 장착
    /// </summary>
    public void EquipItem(Item item, int itemInstanceNum = 0)
    {
        UnequipItem();
        if (item == null || item.ItemPrefab == null) return;

        _heldItemData = item;
        _heldItemObject = Instantiate(item.ItemPrefab, itemViewRoot);
        StatableItemManager.Instance?.RestoreItemState(_heldItemObject, itemInstanceNum); // 해당 아이템 오브젝트(인스턴스)의 저장된 상태가 있다면, 저장된 상태로 복원

        // // 장착하는 소리 재생
        // AudioManager.Instance.PlayGlobalOneShot(equipSound);

        _heldItemObject.transform.localPosition = item.GripPositionOffset;
        _heldItemObject.transform.localRotation = Quaternion.Euler(item.GripRotationOffset);

        SetLayerRecursive(_heldItemObject, LayerMask.NameToLayer("HeldItem"));

        foreach (var col in _heldItemObject.GetComponentsInChildren<Collider>())
        {
            col.isTrigger = false;
        }

        _heldItemObject.transform.SetParent(itemViewRoot);

        // 이미 착용한 잠수복이라면 손에 표시하지 않음
        bool isWearingSelectedItem =
            item.ItemName == "DivingSuit" &&
            IsDivingSuitEquipped;

        _heldItemObject.SetActive(!isWearingSelectedItem);

        if (rightHandIK != null)
        {
            rightHandIK.weight = isWearingSelectedItem ? 0f : 1f;
        }
    }

    /// <summary>
    /// 장착할 아이템의 모든 자식들까지 레이어 변경
    /// </summary>
    private void SetLayerRecursive(GameObject obj, int newLayer)
    {
        obj.layer = newLayer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursive(child.gameObject, newLayer);
        }
    }

    /// <summary>
    /// 아이템 장착 해제
    /// </summary>
    public void UnequipItem()
    {
        if (_heldItemObject != null)
        {
            _heldItemObject.SetActive(false); // Destroy가 프레임 끝에 되기 때문에 먼저 비활성화해줌(장착 해제한 아이템이 감지되지 않도록)
            Destroy(_heldItemObject);
            _heldItemObject = null;
            _heldItemData = null;
        }

        if (rightHandIK) rightHandIK.weight = 0f;
    }

    /// <summary>
    /// 해당 오브젝트가 장착 아이템인지 확인
    /// <para> - 장착 해제 후 제거 대기 중인 아이템도 포함 </para>
    /// </summary>
    public bool IsEquippedItem(Transform itemTransform)
    {
        if (itemTransform == null || itemViewRoot == null)
            return false;

        return itemTransform.IsChildOf(itemViewRoot);
    }

    /// <summary>
    /// 잠수복 착용 및 해제
    /// </summary>
    public void ToggleDivingSuit()
    {
        SetDivingSuitEquipped(!IsDivingSuitEquipped);

        // 잠수복 착용 시 아이템 장착 및 슬롯 선택 해제
        if (IsDivingSuitEquipped)
        {
            SubmarineInGameManager.instance.InventoryManager.SelectSlot(-1);
        }
    }

    /// <summary>
    /// 잠수복 착용 상태 설정
    /// </summary>
    public void SetDivingSuitEquipped(bool isEquipped)
    {
        IsDivingSuitEquipped = isEquipped;

        if (divingSuitVisual != null)
            divingSuitVisual.SetActive(isEquipped);
        else
            Debug.LogWarning("DivingSuitVisual이 연결되지 않았습니다.");

        // 현재 잠수복을 선택하고 있다면 손에 든 모습 변경
        if (_heldItemObject != null &&
            _heldItemData != null &&
            _heldItemData.ItemName == "DivingSuit")
        {
            _heldItemObject.SetActive(!isEquipped);

            if (rightHandIK != null)
                rightHandIK.weight = isEquipped ? 0f : 1f;
        }

        Debug.Log(isEquipped ? "잠수복 착용" : "잠수복 벗음");
    }
}
