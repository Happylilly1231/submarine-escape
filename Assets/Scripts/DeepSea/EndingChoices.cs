using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class EndingChoices : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private HelicopterRescueCutscene rescueCutscene;
    [SerializeField] private AudioSource rotorAudioSource;

    [Header("UI")]
    [SerializeField] private Button[] choiceBtns;
    [SerializeField] private GameObject[] choiceTexts;
    [SerializeField] private GameObject[] choiceNumbers;
    [SerializeField] private GameObject hiddenChoiceText;
    [SerializeField] private TextMeshProUGUI HQBaseText;

    [Header("Sprites")]
    [SerializeField] private Sprite normalSprite;   // 기본 이미지
    [SerializeField] private Sprite selectedSprite; // 선택된 이미지
    [SerializeField] private Sprite lockedSprite;   // 잠금 상태 이미지

    [Header("Unlock States")]
    [SerializeField] private bool[] isChoiceUnlocked = new bool[4] { true, false, false, false }; // 선택지 잠금 상태

    private int _currentSelectedIdx = -1;
    private bool _isChoiceConfirmed = false; // 중복 선택 방지 플래그

    private void Awake()
    {
        for (int i = 0; i < choiceBtns.Length; i++)
        {
            int index = i;
            choiceBtns[i]?.onClick.AddListener(() => SelectChoice(index));
        }
    }

    private void OnEnable()
    {
        _currentSelectedIdx = -1;
        _isChoiceConfirmed = false;

        UpdateChoiceUnlockStates();
        RefreshAllSlotVisuals();
    }

    /// <summary>
    /// 슬롯 키(1~4) 입력 시 선택지 선택
    /// </summary>
    /// <param name="context"></param>
    public void HandleSlotKeyPress(InputAction.CallbackContext context)
    {
        if (_isChoiceConfirmed) return;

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
        if (!isChoiceUnlocked[index]) return;

        _isChoiceConfirmed = true;
        _currentSelectedIdx = index;
        RefreshAllSlotVisuals();

        StartCoroutine(ExecuteEndingSequence(index));
    }

    /// <summary>
    /// 선택지 잠금 상태 설정
    /// </summary>
    private void UpdateChoiceUnlockStates()
    {
        // 능력 플레이일 때는 4번 선택지만 활성화
        if (GameManager.instance.IsAbilityActive)
        {
            isChoiceUnlocked[0] = false;
            isChoiceUnlocked[1] = false;
            isChoiceUnlocked[2] = false;
            isChoiceUnlocked[3] = true;

            return;
        }

        // 일반 플레이일 때는
        // 1번은 항상 활성화
        // 2, 3번은 아이템 보유 여부에 따라 활성화
        // 4번은 잠금
        if (DeepSeaBridge.Instance?.PlayerItemStates != null)
        {
            var itemStates = DeepSeaBridge.Instance.PlayerItemStates;

            isChoiceUnlocked[0] = true; // 무조건 활성화
            isChoiceUnlocked[1] = itemStates?.HasMonsterGasBomb ?? false; // 괴물화 가스 폭탄 보유 여부에 따라
            isChoiceUnlocked[2] = itemStates?.HasSleepingGas ?? false;    // 수면 가스 보유 여부에 따라
            isChoiceUnlocked[3] = false; // 능력 게임일 때
        }
    }

    /// <summary>
    /// 선택지 버튼 상태 및 텍스트 표시 여부 업데이트
    /// </summary>
    private void RefreshAllSlotVisuals()
    {
        bool isAbilityActive = GameManager.instance.IsAbilityActive;

        for (int i = 0; i < choiceBtns.Length; i++)
        {
            Button btn = choiceBtns[i];
            if (btn == null) continue;

            bool isUnlocked = isChoiceUnlocked[i];

            // 해금된 선택지만 선택 가능
            btn.interactable = isUnlocked && !_isChoiceConfirmed;

            // 일반 플레이일 때만 4번 선택지 텍스트 숨김
            // 나머지 선택지는 잠금 여부와 관계없이 텍스트 표시
            bool showText = i != 3 || isAbilityActive;
            choiceTexts[i].SetActive(showText);

            // 해금된 선택지만 번호 표시
            choiceNumbers[i].SetActive(isUnlocked);

            // 선택지 이미지 설정
            if (isUnlocked)
            {
                btn.image.sprite = (i == _currentSelectedIdx) ? selectedSprite : normalSprite;
            }
            else
            {
                btn.image.sprite = lockedSprite;
            }
        }

        // 능력이 활성화되지 않은 상태에서만 ??? 표시
        hiddenChoiceText.SetActive(!isAbilityActive);
    }

    private void SetChoicesVisible(bool visible)
    {
        for (int i = 0; i < choiceBtns.Length; i++)
        {
            choiceBtns[i].gameObject.SetActive(visible);
        }
    }

    /// <summary>
    /// 선택지에 따른 시퀀스
    /// </summary>
    /// <param name="idx">선택지 번호</param>
    /// <returns></returns>
    private IEnumerator ExecuteEndingSequence(int idx)
    {
        yield return new WaitForSeconds(0.4f);

        // UI 패널 숨기기
        SetChoicesVisible(false);

        switch (idx)
        {
            case 0: // 아무것도 하지 않는다
            case 1: // 타이밍을 기다린다
                if (idx == 0) Debug.Log("선택지 - 아무것도 하지 않는다.");
                else Debug.Log("선택지 - 타이밍을 기다린다.");
                HQBaseBridge.Instance?.SetArrivalChoice(idx);
                yield return StartCoroutine(FadeRotorAndLoadHQBaseScene());
                break;
            case 2: // 구조 요원을 기절시킨다
                Debug.Log("선택지 - 구조 요원을 기절시킨다.");
                GameManager.instance.SetCursorVisible(false); // 커서 안 보이게
                PlayerManager.Instance.SetCameraControllerEnable(true); // 카메라 컨트롤러 활성화
                InputManager.instance.DisableAllInputs(); // 모든 인풋 비활성화
                yield return StartCoroutine(rescueCutscene.PlaySleepingGasEnding());
                break;
            case 3: // 구조 요원을 죽인다
                Debug.Log("선택지 - 구조 요원을 죽인다.");
                GameManager.instance.SetCursorVisible(false); // 커서 안 보이게
                PlayerManager.Instance.SetCameraControllerEnable(true); // 카메라 컨트롤러 활성화
                InputManager.instance.DisableAllInputs(); // 모든 인풋 비활성화
                yield return StartCoroutine(rescueCutscene.PlayKillRescuerSequence());
                break;
        }
    }

    /// <summary>
    /// 헬기 로터 사운드 감쇠 후 페이드 아웃 -> HQBaseScene 로드
    /// </summary>
    /// <returns></returns>
    private IEnumerator FadeRotorAndLoadHQBaseScene()
    {
        float rotorFadeDuration = 2f;

        if (rotorAudioSource != null && rotorAudioSource.isPlaying)
        {
            float startVolume = rotorAudioSource.volume;
            float elapsed = 0f;

            while (elapsed < rotorFadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / rotorFadeDuration);
                float smoothT = t * t;
                rotorAudioSource.volume = Mathf.Lerp(startVolume, 0f, smoothT);
                yield return null;
            }

            rotorAudioSource.volume = 0f;
            rotorAudioSource.Stop();
        }

        yield return StartCoroutine(rescueCutscene.Fade(1f));
        HQBaseText.gameObject.SetActive(true);

        yield return new WaitForSeconds(1f);
        rescueCutscene.Fade(0f);

        // HQBaseSCene으로 넘어가기 전에 현재 플레이 시간을 HQBaseBridge에 저장
        HQBaseBridge.Instance.SetPlayTime(GameTime.Instance.TimeSinceStart);

        SceneManager.LoadScene("HQBaseScene");
    }
}