using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class MutationEndingChoices : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private HelicopterRescueCutscene rescueCutscene;

    [Header("UI")]
    [SerializeField] private Button[] choiceBtns;

    [Header("Sprites")]
    [SerializeField] private Sprite normalSprite;
    [SerializeField] private Sprite selectedSprite;

    private int _currentSelectedIdx = -1;
    private bool _isChoiceConfirmed;

    private void Awake()
    {
        for (int i = 0; i < choiceBtns.Length; i++)
        {
            int index = i;

            choiceBtns[i].onClick.AddListener(() => SelectChoice(index));
        }
    }

    private void OnEnable()
    {
        _currentSelectedIdx = -1;
        _isChoiceConfirmed = false;

        for (int i = 0; i < choiceBtns.Length; i++)
        {
            choiceBtns[i].gameObject.SetActive(true);
            choiceBtns[i].interactable = true;
            choiceBtns[i].image.sprite = normalSprite;
        }
    }

    /// <summary>
    /// 슬롯 키(1~2) 입력 시 선택지 선택
    /// </summary>
    /// <param name="context"></param>
    public void HandleSlotKeyPress(InputAction.CallbackContext context)
    {
        if (!context.performed || _isChoiceConfirmed) return;

        int slotIdx = context.control.name[0] - '1';

        if (slotIdx >= 0 && slotIdx < choiceBtns.Length)
        {
            SelectChoice(slotIdx);
        }
    }

    /// <summary>
    /// 선택지 선택 처리
    /// </summary>
    /// <param name="index"></param>
    private void SelectChoice(int index)
    {
        if (_isChoiceConfirmed) return;
        if (index < 0 || index >= choiceBtns.Length) return;

        _isChoiceConfirmed = true;
        _currentSelectedIdx = index;

        RefreshChoiceVisuals();

        StartCoroutine(ExecuteEndingSequence(index));
    }

    private void RefreshChoiceVisuals()
    {
        for (int i = 0; i < choiceBtns.Length; i++)
        {
            choiceBtns[i].image.sprite = (i == _currentSelectedIdx) ? selectedSprite : normalSprite;

            choiceBtns[i].interactable = false;
        }
    }

    private IEnumerator ExecuteEndingSequence(int index)
    {
        yield return new WaitForSeconds(0.4f);

        // 버튼만 비활성화
        foreach (Button btn in choiceBtns)
        {
            btn.gameObject.SetActive(false);
        }

        GameManager.instance.SetCursorVisible(false);

        switch (index)
        {
            case 0:
                Debug.Log("선택지 - 자신의 흔적을 지운다");

                yield return StartCoroutine(
                    rescueCutscene.PlayKillAndVanishEnding()
                );
                break;

            case 1:
                Debug.Log("선택지 - 본부로 향한다");

                yield return StartCoroutine(
                    rescueCutscene.PlayRevengeAtHQEnding()
                );
                break;
        }
    }
}