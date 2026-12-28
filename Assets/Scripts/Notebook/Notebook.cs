using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Notebook : InteractableBase
{
    [SerializeField] private Item usbItem;
    private NotebookController notebookController;
    private void Start()
    {
        notebookController = GetComponent<NotebookController>();
    }

    public override string GetInteractText()
    {
        // USB를 들고 있는 경우
        if (!notebookController.IsUSBInserted && IsRequiredItemSelected())
        {
            return LocalizationHelper.GetLocalizedText("Interact/InsertUSB", "E");
        }

        // 일반 노트북 상호작용
        return LocalizationHelper.GetLocalizedText("Interact/Notebook", "E");
    }

    public override void Interact()
    {
        if (!notebookController.IsUSBInserted && IsRequiredItemSelected())
        {
            // USB 삽입
            notebookController.InsertUSB(usbItem);
        }
        else
        {
            // 노트북 보기
            notebookController.ActivatePuzzle();
        }
    }

    public override bool CanInteractwithSelectedItem(Item item)
    {
        return item == usbItem;
    }
}
