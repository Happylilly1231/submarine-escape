using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using DG.Tweening;
using UnityEngine.SceneManagement;

public class DeepSeaUIManager : MonoBehaviour
{
    public static DeepSeaUIManager Instance { get; private set; }

    [Header("=== Target Reference ===")]
    // [SerializeField] private DeepSeaPlayerMove player;
    [SerializeField] private UnderwaterPlayerMove underwaterPlayerMove;
    [SerializeField] private UnderwaterPlayerStat underwaterPlayerStat;

    [Header("=== Helmet HUD ===")]
    [SerializeField] private GameObject helmetHUD; // 헬멧 hud
    [SerializeField] private GameObject statUI; // 스탯 UI (능력 사용 게임이라서 괴물 형태일 때만 헬멧 hud 대신 사용)
    public GameObject StatUI => statUI;
    [SerializeField] private GameObject backViewUI; // 백 뷰 표시
    [SerializeField] private GameObject backViewAbilityUI; // 능력 있을 때 백 뷰 표시
    [SerializeField] private GameObject redVignetteImage;

    [Header("=== Oxygen UI ===")]
    [SerializeField] private Image oxygenBackgroundImg; // 산소 게이지 배경 이미지
    [SerializeField] private Image oxygenFillImg; // 산소 게이지 이미지
    [SerializeField] private TextMeshProUGUI oxygenText; // 산소 수치 텍스트
    [SerializeField] private Image oxygenDarknessImg; // 산소 부족 시 화면 어둡게 처리 이미지
    [SerializeField] private float maxDarknessScale = 2f;
    [SerializeField] private float minDarknessScale = 1f;
    [SerializeField] private float darknessEffectSpeed = 2f;

    [Header("=== Temperature UI ===")]
    [SerializeField] private Image temperatureBackgroundImg; // 체온 게이지 배경 이미지
    [SerializeField] private Image temperatureFillImg; // 체온 게이지 이미지
    [SerializeField] private TextMeshProUGUI temperatureText; // 체온 수치 텍스트
    [SerializeField] private TextMeshProUGUI protectorTimerText; // 열 보호 장치 지속 시간 텍스트
    [SerializeField] private Image breathFogImg; // 체온 부족 시 입김 이미지
    [SerializeField] private Vector2 breathFogPosRange = new Vector2(200f, 100f); // 입김 생성 위치 범위
    [SerializeField] private Vector2 breathFogCenter = new Vector2(0f, -100f); // 입김 생성 위치 중심
    [SerializeField] private Vector2 breathFogScaleRange = new Vector2(0.7f, 1.1f); // 입김 초기 크기 범위

    [Header("=== Depth UI ===")]
    [SerializeField] private RectTransform posBounds; // 깊이 UI의 경계
    [SerializeField] private RectTransform playerPosDot; // 플레이어 위치
    [SerializeField] private Image helicopterImg; // 헬리콥터 이미지
    [SerializeField] private TextMeshProUGUI depthText_Ability; // 능력 사용 게임일 때 깊이 텍스트

    [Header("=== ItemSlot UI ===")]
    [SerializeField] private Image[] itemSlotImgs; // 아이템 슬롯 이미지 배열
    [SerializeField] private Sprite slotImg; // 아이템 슬롯 기본 이미지
    [SerializeField] private Sprite glowSlotImg; // 아이템 슬롯 글로우 이미지

    [Header("=== DeepSea Guide ===")]
    [SerializeField] private GameObject guideUI; // 심해 가이드
    [SerializeField] private GameObject guideUIAbility; // 심해 가이드 (능력 플레이 전용)
    [SerializeField] private GameObject[] pages; // 가이드 페이지(조작법, 플레이어 상태, 아이템)
    [SerializeField] private Button[] pageControls; // 페이지 조작 버튼(이전, 다음, 닫기)
    [SerializeField] private Button pageCloseButtonAbility; // 페이지 닫기 버튼 (능력 플레이 전용)

    [Header("=== Item Selection UI ===")]
    [SerializeField] private GameObject itemSelectionUI; // 아이템 장착 선택 ui
    [SerializeField] private Button oxygenCapsuleButton; // 산소 캡슐 버튼
    [SerializeField] private Button thermalProtectorButton; // 열 보호 장치 버튼
    [SerializeField] private Button equipItemButton; // 장착하기 버튼
    [SerializeField] private Image oxygenCapsuleButtonImg;
    [SerializeField] private Image thermalProtectorButtonImg;
    [SerializeField] private Sprite normalItemSprite;
    [SerializeField] private Sprite selectedItemSprite;

    private Item _selectedItem;
    public bool IsActiveItemSelection =>
        itemSelectionUI != null && itemSelectionUI.activeSelf;

    public bool IsActiveGuide { get; private set; } = false;

    private int _inactivePageIdx; // 비활성화된 페이지
    private int _currentStartIndex = 0;       // 현재 화면 맨 왼쪽(첫 번째)에 보일 아이템 인덱스
    private DeepSeaMonsterController _deepSeaMonsterController;

    private bool _isSurvivalWarningActive = true; // 생존 경고 UI 활성화 여부
    private Coroutine _temperatureWarningCoroutine; // 체온 부족 경고 코루틴
    private Coroutine _breathFogCoroutine; // 입김 반복 코루틴
    private Sequence _breathFogSequence; // 입김 연출 시퀀스
    private Coroutine _oxygenWarningCoroutine; // 산소 부족 경고 코루틴
    private float _targetDarknessAlpha = 0f; // 산소 부족 시 화면 어둡게 처리 이미지의 목표 알파 값
    private float _targetDarknessScale = 2f; // 산소 부족 시 화면 비네팅 목표 크기

    private bool _isDeepSeaEscapeLoad;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;

            _isDeepSeaEscapeLoad = SavePointManager.Instance != null && SavePointManager.Instance.IsDeepSeaEscapeLoad;
            _deepSeaMonsterController = FindObjectOfType<DeepSeaMonsterController>();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        // 심해 탈출 세이브 포인트 복원
        if (_isDeepSeaEscapeLoad)
        {
            HideDeepSeaUI();
            return;
        }

        // Player 레퍼런스를 지정하지 않았을 경우 자동 검색
        if (underwaterPlayerMove == null)
        {
            underwaterPlayerMove = FindObjectOfType<UnderwaterPlayerMove>();
        }

        DeepSeaAreaController.Instance.OnCurrentSeaZoneChanged += UpdateUICurrentSeaZone;

        helmetHUD.SetActive(false);
        guideUI.SetActive(false);
        guideUIAbility.SetActive(false);
        statUI.SetActive(false);
        depthText_Ability.gameObject.SetActive(false);
        //oxygenDarknessImg.gameObject.SetActive(false);

        redVignetteImage.SetActive(GameManager.instance.IsAbilityActive);

        // 아이템 선택 UI 초기화
        itemSelectionUI.SetActive(false);

        oxygenCapsuleButton.onClick.AddListener(SelectOxygenCapsule);
        thermalProtectorButton.onClick.AddListener(SelectThermalProtector);
        equipItemButton.onClick.AddListener(ConfirmItemSelection);

        equipItemButton.interactable = false;
    }

    private void OnDisable()
    {
        if (DeepSeaAreaController.Instance != null)
            DeepSeaAreaController.Instance.OnCurrentSeaZoneChanged -= UpdateUICurrentSeaZone;
    }

    private void Update()
    {
        // 심해 탈출 복원 시 UI 갱신 중단
        if (_isDeepSeaEscapeLoad) return;
        if (underwaterPlayerMove == null) return;
        if (DeepSeaIntroCutScene.Instance.IsCutScene) return;
        if (GameManager.instance.IsAbilityActive && depthText_Ability.gameObject.activeSelf) // 능력 사용 게임이고 수면 아래일 때 -> 깊이 UI만 업데이트
        {
            depthText_Ability.text = $"·{underwaterPlayerMove.DisplayDepth:F0}m·";
            return;
        }

        UpdateOxygenUI();
        UpdateTemperatureUI();
        UpdatePositionUI();

        UpdateOxygenVisionEffect();
    }

    private void UpdateUICurrentSeaZone(SeaZone currentSeaZone)
    {
        switch (currentSeaZone)
        {
            case SeaZone.ShallowSea:
                depthText_Ability.color = Color.white;
                break;
            case SeaZone.Surface:
                depthText_Ability.gameObject.SetActive(false);
                break;
        }
    }

    public void SetActiveBackViewUI(bool isEnable)
    {
        if (_isDeepSeaEscapeLoad) return;
        if (GameManager.instance.IsAbilityActive)
            backViewAbilityUI.SetActive(isEnable);
        else
            backViewUI.SetActive(isEnable);
    }

    #region Save & Load
    /// <summary>
    /// 심해 탈출 세이브 포인트 복원 시 심해 UI 비활성화
    /// </summary>
    public void HideDeepSeaUI()
    {
        IsActiveGuide = false;

        // 헬멧 및 스탯 UI
        helmetHUD.SetActive(false);
        statUI.SetActive(false);

        // 후방 확인 UI
        backViewUI.SetActive(false);
        backViewAbilityUI.SetActive(false);

        // 수심 및 헬기 아이콘
        depthText_Ability.gameObject.SetActive(false);
        helicopterImg.enabled = false;

        // 심해 가이드
        guideUI.SetActive(false);
        guideUIAbility.SetActive(false);

        // 아이템 선택 UI
        itemSelectionUI.SetActive(false);

        // 비네팅
        redVignetteImage.SetActive(false);

        // 산소 및 체온 경고, 입김 효과 종료
        DisableSurvialWarning();

        Debug.Log("[DeepSeaUIManager] 심해 탈출 UI 비활성화 완료");
    }
    #endregion

    #region DeepSea 가이드 UI
    /// <summary>
    /// 심해 가이드 ui 설정
    /// </summary>
    public void SetDeepSeaGuide()
    {
        if (_isDeepSeaEscapeLoad) return;

        IsActiveGuide = true;

        // 헬멧 hud 비활성화 및 가이드 ui 활성화
        helmetHUD.SetActive(false);
        if (GameManager.instance.IsAbilityActive)
        {

            guideUIAbility.SetActive(true);

            pageCloseButtonAbility.gameObject.SetActive(true);
            pageCloseButtonAbility.onClick.AddListener(ClosePage);
        }
        else
        {
            guideUI.SetActive(true);

            // 다음 버튼 활성화 및 닫기 버튼 비활성화
            pageControls[0].gameObject.SetActive(false);
            pageControls[0].onClick.AddListener(PrevPage);
            pageControls[1].gameObject.SetActive(true);
            pageControls[1].onClick.AddListener(NextPage);
            pageControls[2].gameObject.SetActive(false);
            pageControls[2].onClick.AddListener(ClosePage);
        }
    }

    private void PrevPage()
    {
        _currentStartIndex = Mathf.Max(0, _currentStartIndex - 1);
        UpdatePage();
    }

    private void NextPage()
    {
        _inactivePageIdx = 0;
        int maxStartIndex = Mathf.Max(0, pages.Length - 3);
        _currentStartIndex = Mathf.Min(maxStartIndex, _currentStartIndex + 1);
        UpdatePage();
    }

    private void UpdatePage()
    {
        // 현재 시작 인덱스부터 3개만 활성화하고 나머지는 비활성화
        for (int i = 0; i < pages.Length; i++)
        {
            bool isVisible = (i >= _currentStartIndex) && (i < _currentStartIndex + 3);
            pages[i].SetActive(isVisible);
        }

        // 첫 페이지 여부와 마지막 페이지 여부 계산
        int maxStartIndex = Mathf.Max(0, pages.Length - 3);
        bool isFirstPage = (_currentStartIndex == 0);
        bool isLastPage = (_currentStartIndex >= maxStartIndex);

        pageControls[0].gameObject.SetActive(!isFirstPage);
        pageControls[1].gameObject.SetActive(!isLastPage);
        pageControls[2].gameObject.SetActive(isLastPage);
    }

    /// <summary>
    /// 가이드 ui 비활성화 후 게임 시작
    /// <para> - 게임 ui 비활성화 및 헬멧 hud 활성화</para>
    /// <para> - </para>
    /// </summary>
    public void ClosePage()
    {
        // 능력 사용 게임일 경우 바로 게임 시작
        if (GameManager.instance.IsAbilityActive)
        {
            guideUIAbility.SetActive(false);

            StartDeepSeaGameplay();
            return;
        }

        // 일반 플레이 가이드 UI 비활성화
        guideUI.SetActive(false);

        // 잠수복 미착용 + 두 아이템 모두 보유
        if (DeepSeaInventoryManager.Instance.RequiresItemSelection)
        {
            OpenItemSelectionUI();
            return;
        }

        // 아이템 선택이 필요하지 않으면 바로 게임 시작
        StartDeepSeaGameplay();
    }

    /// <summary>
    /// 가이드 및 아이템 선택 완료 후 심해 게임 시작
    /// </summary>
    private void StartDeepSeaGameplay()
    {
        if (GameManager.instance.IsAbilityActive)
        {
            statUI.SetActive(true);
            depthText_Ability.gameObject.SetActive(true);

            PlayerManager.Instance.playerAbility.abilityUI.SetShowAbilityUI(true);
        }
        else
        {
            helmetHUD.SetActive(true);

            // 헬멧 HUD 초기화
            oxygenFillImg.fillAmount = 1f;
            temperatureFillImg.fillAmount = 1f;

            // 인벤토리 슬롯 UI 초기화
            SetItemSlotUI();
        }

        FocusManager.Instance.PushFocusState(GameFocusState.DeepSea);

        IsActiveGuide = false;

        // 심해 괴물 등장 컷씬 시작
        DeepSeaMonsterAppearCutScene.Instance.PlayMonsterAppearSequence();
    }
    #endregion

    #region 아이템 선택 UI
    /// <summary>
    /// 장착할 아이템 선택 UI 활성화
    /// </summary>
    private void OpenItemSelectionUI()
    {
        _selectedItem = null;

        itemSelectionUI.SetActive(true);

        UpdateItemSelectionUI();
    }

    /// <summary>
    /// 산소 캡슐 선택
    /// </summary>
    private void SelectOxygenCapsule()
    {
        _selectedItem = DeepSeaInventoryManager.Instance.oxygenCapsuleItem;

        UpdateItemSelectionUI();
    }

    /// <summary>
    /// 열 보호 장치 선택
    /// </summary>
    private void SelectThermalProtector()
    {
        _selectedItem = DeepSeaInventoryManager.Instance.thermalProtectorItem;

        UpdateItemSelectionUI();
    }

    /// <summary>
    /// 선택된 아이템에 따라 버튼 Sprite 변경
    /// </summary>
    private void UpdateItemSelectionUI()
    {
        DeepSeaInventoryManager inventory = DeepSeaInventoryManager.Instance;

        bool isOxygenSelected =
            _selectedItem != null &&
            _selectedItem == inventory.oxygenCapsuleItem;

        bool isThermalSelected =
            _selectedItem != null &&
            _selectedItem == inventory.thermalProtectorItem;

        // 산소 캡슐 버튼 이미지 변경
        oxygenCapsuleButtonImg.sprite = isOxygenSelected
            ? selectedItemSprite
            : normalItemSprite;

        // 열 보호 장치 버튼 이미지 변경
        thermalProtectorButtonImg.sprite = isThermalSelected
            ? selectedItemSprite
            : normalItemSprite;

        // 아이템을 선택한 경우에만 장착하기 버튼 활성화
        equipItemButton.interactable = _selectedItem != null;
    }

    /// <summary>
    /// 선택한 아이템 장착 확정
    /// </summary>
    private void ConfirmItemSelection()
    {
        if (!IsActiveItemSelection || _selectedItem == null)
            return;

        // 선택한 아이템을 인벤토리에 추가
        if (!DeepSeaInventoryManager.Instance.EquipSelectedItem(_selectedItem))
            return;

        // 아이템 선택 UI 비활성화
        itemSelectionUI.SetActive(false);

        // 심해 게임 시작
        StartDeepSeaGameplay();
    }

    #endregion

    // #region DeepSea 능력 사용 게임 UI
    // /// <summary>
    // /// 능력 있을 때 UI 설정
    // /// </summary>
    // public void SetUIWithAbility()
    // {
    //     // 헬멧 HUD 따로 켜지 않음

    //     FocusManager.Instance.PushFocusState(GameFocusState.DeepSea);

    //     IsActiveGuide = false;

    //     // CloseInventoryUI(); // 인벤토리 UI 닫기
    //     statUI.SetActive(true);
    //     depthText_Ability.gameObject.SetActive(true);
    //     PlayerManager.Instance.playerAbility.abilityUI.SetActive(true);
    //     DeepSeaMonsterAppearCutScene.Instance.PlayMonsterAppearSequence(); // 심해 괴물 등장 컷씬 시작
    // }
    // #endregion

    #region 헬멧 HUD(체온, 산소, 수심, 아이템 슬롯) UI 업데이트
    /// <summary>
    /// 헬기 HUD 이미지 활성화 여부 설정
    /// </summary>
    /// <param name="isActive">활성화 여부</param>
    public void SetHelicopterUI(bool isActive)
    {
        helicopterImg.enabled = !_isDeepSeaEscapeLoad && isActive;
    }

    /// <summary>
    /// 산소 UI 업데이트
    /// </summary>
    private void UpdateOxygenUI()
    {
        float currentO2 = underwaterPlayerStat.CurrentOxygen;
        float maxO2 = underwaterPlayerStat.MaxOxygen;


        if (oxygenFillImg != null)
        {
            oxygenFillImg.fillAmount = Mathf.Clamp01(currentO2 / maxO2);
        }

        if (oxygenText != null)
        {
            oxygenText.text = $"{Mathf.CeilToInt(oxygenFillImg.fillAmount * 100)}%";
        }
    }

    /// <summary>
    /// 체온 UI 업데이트
    /// </summary>
    private void UpdateTemperatureUI()
    {
        float currentTemp = underwaterPlayerStat.CurrentTemperature;
        float maxTemp = underwaterPlayerStat.MaxTemperature;

        if (temperatureFillImg != null)
        {
            temperatureFillImg.fillAmount = Mathf.Clamp01(currentTemp / maxTemp);
        }

        if (temperatureText != null)
        {
            temperatureText.text = $"{Mathf.CeilToInt(temperatureFillImg.fillAmount * 100)}%";
        }

        if (DeepSeaInventoryManager.Instance.IsThermalProtectorActive)
        {
            protectorTimerText.enabled = true;

            float remainingTime = underwaterPlayerStat.ThermalProtectorDuration;
            float minutes = Mathf.FloorToInt(remainingTime / 60f);
            float seconds = Mathf.FloorToInt(remainingTime % 60f);

            protectorTimerText.text = $"[ {minutes:00}:{seconds:00} ]";
        }
        else
        {
            protectorTimerText.enabled = false;
        }
    }

    /// <summary>
    /// 위치 UI 업데이트
    /// </summary>
    private void UpdatePositionUI()
    {
        Vector3 pos = underwaterPlayerMove.transform.position; // 플레이어의 현재 위치 가져오기

        float normalizedDepth = Mathf.InverseLerp(0f, 350f, underwaterPlayerMove.DisplayDepth); // 0 ~ 350 범위를 0~1로 정규화
        float y = Mathf.Lerp(-posBounds.rect.height / 2f, posBounds.rect.height / 2f, 1 - normalizedDepth);

        // 플레이어 점이 영역 밖으로 나가지 않도록 제한
        float halfHeight = playerPosDot.rect.height / 2f;

        y = Mathf.Clamp(y, -posBounds.rect.height / 2f + halfHeight, posBounds.rect.height / 2f - halfHeight);

        playerPosDot.anchoredPosition = new Vector2(0f, y);
    }

    /// <summary>
    /// 아이템 슬롯 UI 초기화
    /// </summary>
    public void SetItemSlotUI()
    {
        if (DeepSeaInventoryManager.Instance == null) return;

        DeepSeaInventoryManager inventory = DeepSeaInventoryManager.Instance;
        bool isDivingsuitEquipped = inventory.IsDivingsuitEquipped;

        for (int i = 0; i < itemSlotImgs.Length; i++)
        {
            // 잠수복 착용 여부에 따라 아이템 슬롯 활성화/비활성화
            // 단, 잠수복 미착용 시 2번 슬롯만 활성화
            itemSlotImgs[i].gameObject.SetActive(isDivingsuitEquipped || i == 1);

            // 모든 슬롯 비활성화
            Image itemImg = itemSlotImgs[i].transform.GetChild(0).GetComponent<Image>();
            itemImg.enabled = false;

            // 해당 슬롯에 아이템이 없으면 건너뛰기
            if (i >= inventory.playerInventory.Count) continue;

            Item item = inventory.playerInventory[i];

            if (item == null) continue;

            // 아이템 이미지 설정
            itemImg.enabled = true;
            itemImg.sprite = item.ItemImage;
        }
    }

    /// <summary>
    /// 아이템 슬롯 글로우 효과 설정
    /// <para> - slotIndex에 해당하는 슬롯만 글로우 효과 적용 </para>
    /// </summary>
    /// <param name="slotIndex"></param>
    public void SetSlotGlow(int slotIndex)
    {
        // 모든 슬롯 글로우 해제
        foreach (var slotImg in itemSlotImgs)
        {
            slotImg.sprite = this.slotImg;
        }

        if (slotIndex < 0 || slotIndex >= itemSlotImgs.Length) return;

        itemSlotImgs[slotIndex].sprite = glowSlotImg;
    }

    /// <summary>
    /// 아이템 슬롯 비우기
    /// <para> - slotIndex에 해당하는 슬롯만 비우기 </para>
    /// </summary>
    /// <param name="slotIndex"></param>
    public void EmptySlot(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= itemSlotImgs.Length) return;

        itemSlotImgs[slotIndex].transform.GetChild(0).GetComponent<Image>().enabled = false;
    }

    /// <summary>
    /// 게이지 glow 효과
    /// </summary>
    /// <param name="item">게이지 관련 아이템</param>
    /// <returns></returns>
    public IEnumerator GlowGaugeImg(Item item)
    {
        switch (item.ItemName)
        {
            case "Thermal Protector": // 열 보호 장치가 지속되는 동안 glow 효과
                SetImageAlpha(temperatureBackgroundImg, 255f);
                yield return new WaitWhile(() => DeepSeaInventoryManager.Instance.IsThermalProtectorActive);
                SetImageAlpha(temperatureBackgroundImg, 100f);
                break;
            case "Oxygen Capsule": // 2초동안 glow 효과
                SetImageAlpha(oxygenBackgroundImg, 255f);
                yield return new WaitForSeconds(2f);
                SetImageAlpha(oxygenBackgroundImg, 100f);
                break;
        }
    }

    private void SetImageAlpha(Image image, float alpha)
    {
        Color color = image.color;
        color.a = alpha / 255f;
        image.color = color;
    }
    #endregion

    #region 플레이어 생존 상태에 따른 경고 UI
    public void UpdateSurvivalWarning(bool isOxygenLow, bool isTemperatureLow)
    {
        // 생존 경고 UI 비활성화 상태일 때는 경고 UI 업데이트하지 않음
        if (!_isSurvivalWarningActive) return;

        // 산소 부족 상태
        if (isOxygenLow)
        {
            if (_oxygenWarningCoroutine == null)
            {
                _oxygenWarningCoroutine = StartCoroutine(BlinkGauge(oxygenBackgroundImg));
            }

            // 산소가 부족할수록 0 -> 1
            float ratio = Mathf.InverseLerp(
                underwaterPlayerStat.LowStatThreshold,
                0f,
                underwaterPlayerStat.CurrentOxygen
            );

            // 산소가 부족할수록 불투명해짐
            _targetDarknessAlpha = Mathf.Lerp(
                0f,
                255f,
                Mathf.Clamp01(ratio * 3f)
            );

            // 산소가 부족할수록 투명 영역이 좁아짐
            _targetDarknessScale = Mathf.Lerp(
                maxDarknessScale,
                minDarknessScale,
                ratio
            );
        }
        else
        {
            StopWarning(ref _oxygenWarningCoroutine, oxygenBackgroundImg);

            _targetDarknessAlpha = 0f;
            _targetDarknessScale = maxDarknessScale;
        }

        bool isThermalProtectorActive = DeepSeaInventoryManager.Instance.IsThermalProtectorActive;

        if (isThermalProtectorActive) // 열 보호 장치 장착 상태일 때 -> 체온 부족 경고 종료
        {
            StopWarning(ref _temperatureWarningCoroutine, temperatureBackgroundImg, 255f);

            StopBreathFogEffect();
        }
        else if (isTemperatureLow)// 열 보호 장치 장착x & 체온 부족 상태일 때 -> 체온 부족 경고 시작
        {
            if (_temperatureWarningCoroutine == null)
            {
                _temperatureWarningCoroutine = StartCoroutine(BlinkGauge(temperatureBackgroundImg));
            }

            // 입김 효과 시작
            if (_breathFogCoroutine == null)
            {
                _breathFogCoroutine = StartCoroutine(BreathFogLoop());
            }
        }
        else // 체온 부족 상태가 아닐 때 -> 체온 부족 경고 종료
        {
            StopWarning(ref _temperatureWarningCoroutine, temperatureBackgroundImg);

            StopBreathFogEffect();
        }
    }

    /// <summary>
    /// 최종 패턴 클리어 시 산소/체온 경고 중지, 화면 암전 제거
    /// </summary>
    public void DisableSurvialWarning()
    {
        _isSurvivalWarningActive = false;

        StopWarning(ref _oxygenWarningCoroutine, oxygenBackgroundImg, 255f);
        StopWarning(ref _temperatureWarningCoroutine, temperatureBackgroundImg, 255f);

        oxygenFillImg.fillAmount = 1f;
        temperatureFillImg.fillAmount = 1f;

        // 산소 부족 효과 초기화
        _targetDarknessAlpha = 0f;
        _targetDarknessScale = maxDarknessScale;

        if (oxygenDarknessImg != null)
        {
            SetImageAlpha(oxygenDarknessImg, 0f);

            oxygenDarknessImg.rectTransform.localScale =
                Vector3.one * maxDarknessScale;
        }

        // 체온 부족 입김 효과 종료
        StopBreathFogEffect(true);
    }

    private IEnumerator BlinkGauge(Image gaugeImage)
    {
        while (true)
        {
            SetImageAlpha(gaugeImage, 100f);
            yield return new WaitForSeconds(0.5f);
            SetImageAlpha(gaugeImage, 255f);
            yield return new WaitForSeconds(0.5f);
        }
    }

    private void StopWarning(ref Coroutine coroutine, Image gaugeImage, float alpha = 100f)
    {
        if (coroutine != null)
        {
            StopCoroutine(coroutine);
            coroutine = null;
        }

        SetImageAlpha(gaugeImage, alpha); // 게이지 원래 색상으로 복원
    }

    /// <summary>
    /// 산소 부족 시 시야 축소 효과 업데이트
    /// </summary>
    private void UpdateOxygenVisionEffect()
    {
        float speed = Time.deltaTime * darknessEffectSpeed;

        // 이미지 투명도 변경
        Color color = oxygenDarknessImg.color;

        color.a = Mathf.Lerp(
            color.a,
            _targetDarknessAlpha / 255f,
            speed
        );

        oxygenDarknessImg.color = color;

        // 이미지 크기 변경
        RectTransform rect = oxygenDarknessImg.rectTransform;

        rect.localScale = Vector3.Lerp(
            rect.localScale,
            Vector3.one * _targetDarknessScale,
            speed
        );
    }

    /// <summary>
    /// 체온 부족 시 입김 효과 반복
    /// </summary>
    private IEnumerator BreathFogLoop()
    {
        while (true)
        {
            // 체온이 낮을수록 0 -> 1
            float ratio = Mathf.InverseLerp(
                underwaterPlayerStat.LowStatThreshold,
                0f,
                underwaterPlayerStat.CurrentTemperature
            );

            // 입김 효과 재생
            PlayBreathFogEffect(ratio);

            // 입김 연출이 끝날 때까지 대기
            yield return _breathFogSequence.WaitForCompletion();

            // 체온이 낮을수록 대기 시간 감소
            float interval = Mathf.Lerp(3f, 0.3f, ratio);

            // 발생 간격에도 랜덤성 추가
            interval *= Random.Range(0.8f, 1.2f);

            yield return new WaitForSeconds(interval);
        }
    }

    /// <summary>
    /// 입김 생성 및 확산 연출
    /// </summary>
    private void PlayBreathFogEffect(float ratio)
    {
        _breathFogSequence?.Kill();
        breathFogImg.DOKill();

        RectTransform rect = breathFogImg.rectTransform;

        // 체온에 따른 최대 투명도 범위
        float minAlpha = Mathf.Lerp(0.15f, 0.4f, ratio);
        float maxAlpha = Mathf.Lerp(0.3f, 0.7f, ratio);

        float randomAlpha = Random.Range(minAlpha, maxAlpha);

        // 랜덤 초기 크기
        float startScale = Random.Range(
            breathFogScaleRange.x,
            breathFogScaleRange.y
        );

        // 랜덤 확산 크기
        float endScale = startScale * Random.Range(1.2f, 1.5f);

        // 중앙 범위 내 랜덤 생성 위치
        Vector2 startPosition = breathFogCenter + new Vector2(
            Random.Range(-breathFogPosRange.x, breathFogPosRange.x),
            Random.Range(-breathFogPosRange.y, breathFogPosRange.y)
        );

        // 입김이 퍼지면서 이동할 위치
        Vector2 endPosition = startPosition + new Vector2(
            Random.Range(-30f, 30f),
            Random.Range(40f, 80f)
        );

        // 랜덤 연출 시간
        float duration = Random.Range(1.6f, 2.2f);

        float fadeInDuration = duration * 0.3f;
        float fadeOutDuration = duration * 0.7f;

        // 초기 상태 설정
        SetImageAlpha(breathFogImg, 0f);
        rect.localScale = Vector3.one * startScale;
        rect.anchoredPosition = startPosition;

        _breathFogSequence = DOTween.Sequence();

        // 입김 생성
        _breathFogSequence.Append(
            breathFogImg.DOFade(randomAlpha, fadeInDuration)
                .SetEase(Ease.OutSine)
        );

        // 입김 소멸
        _breathFogSequence.Append(
            breathFogImg.DOFade(0f, fadeOutDuration)
                .SetEase(Ease.InOutSine)
        );

        // 입김 확산
        _breathFogSequence.Insert(
            0f,
            rect.DOScale(endScale, duration)
                .SetEase(Ease.OutSine)
        );

        // 입김 이동
        _breathFogSequence.Insert(
            0f,
            rect.DOAnchorPos(endPosition, duration)
                .SetEase(Ease.OutSine)
        );
    }

    /// <summary>
    /// 입김 효과 종료
    /// </summary>
    private void StopBreathFogEffect(bool immediately = false)
    {
        if (_breathFogCoroutine != null)
        {
            StopCoroutine(_breathFogCoroutine);
            _breathFogCoroutine = null;
        }

        if (_breathFogSequence != null)
        {
            _breathFogSequence.Kill();
            _breathFogSequence = null;
        }

        if (immediately)
        {
            breathFogImg.DOKill();
            SetImageAlpha(breathFogImg, 0f);
        }
        else if (breathFogImg.color.a > 0f &&
                 !DOTween.IsTweening(breathFogImg))
        {
            breathFogImg.DOFade(0f, 0.5f);
        }
    }
    #endregion
}