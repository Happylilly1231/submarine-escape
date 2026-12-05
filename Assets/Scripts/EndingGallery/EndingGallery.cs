using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum EEndingType
{
    /// === 잠수함 엔딩 === ///
    MonsterDeath,           // 내부 괴물에게 죽음
    SubmarineExplode,       // 잠수함 폭발
    FallingDeath,           // 낙사
    PuzzleExplosion,        // 키패드 폭발 대미지로 죽음
    Mutation,               // 괴물화

    /// === 심해 엔딩 === ///
    DeepSeaMonsterDeath,    // 심해 괴물에게 죽음
    Hypoxia,                // 산소부족으로 죽음
    Hypothermia,            // 저체온증으로 죽음
    NoRescue,               // 구조 헬기가 없어 결국 저체온증으로 죽음

    /// === 헬기/본부 엔딩 === ///
    Silenced,               // 기밀 유지를 위해 제거됨
    GasBombDetonation,      // 가스 폭탄을 터트리고 떠남
    StunAndEscape,          // 구조요원을 기절시키고 도망침

    /// === 히든 엔딩 === ///
    KillAndVanish,          // 구조요원을 죽이고 사라짐
    RevengeAtHQ,            // 복수를 위해 본부로 감
    DeepSeaMutation,        // 플레이어가 심해 괴물이 됨


    EscapeSuccess     // 탈출 성공
}

[System.Serializable]
public class EndingBinderData
{
    public EEndingType type;      // 엔딩 종류
    public EndingBinder binder;     // 바인더
    public Sprite endingImage;      // 엔딩 이미지
    public string endingTitle; // 엔딩 제목
    [TextArea]
    public string endingDescription; // 엔딩 설명
    // 해당 엔딩을 클리어하는 데 걸린 시간
    public bool isUnlocked; // 해금 여부
    [HideInInspector] public float firstClearTime; // 최초 기록
    [HideInInspector] public string firstClearDate; // 최초 기록
    [HideInInspector] public float bestClearTime;  // 최단 기록
    [HideInInspector] public string bestClearDate; // 최단 기록
    [HideInInspector] public int endingNumber; // 엔딩 자료 번호

    /// <summary>
    /// 번역된 엔딩 타이틀
    /// </summary>
    public string LocalizedEndingTitle
    {
        get
        {
            // 공백 제거
            string cleanEndingType = type.ToString().Replace(" ", "");

            string tableKey = $"Ending/{cleanEndingType}/Title";
            string localizedEndingTitle = LocalizationSettings.StringDatabase.GetLocalizedString("ST_UI", tableKey);

            // 테이블에 키가 없거나 할 경우 -> 기존 endingTitle 반환
            return string.IsNullOrEmpty(localizedEndingTitle) ? endingTitle : localizedEndingTitle;
        }
    }

    /// <summary>
    /// 번역된 엔딩 설명
    /// </summary>
    public string LocalizedEndingDescription
    {
        get
        {
            // 공백 제거
            string cleanEndingType = type.ToString().Replace(" ", "");

            string tableKey = $"Ending/{cleanEndingType}/Description";
            string localizedEndingDescription = LocalizationSettings.StringDatabase.GetLocalizedString("ST_UI", tableKey);

            // 테이블에 키가 없거나 할 경우 -> 기존 endingDescription 반환
            return string.IsNullOrEmpty(localizedEndingDescription) ? endingDescription : localizedEndingDescription;
        }
    }
}

public class EndingGallery : MonoBehaviour
{
    [Header("Ending Data")]
    [SerializeField] private List<EndingBinderData> endingBinders;

    [Header("UI")]
    [SerializeField] private EndingDetailView detailView;

    [Header("Audio")]
    [SerializeField] private AudioClip bgmSound;

    private EndingBinderData currentOpenedBinder;

    void Start()
    {
        //GameManager.instance.SetCursorVisible(true); // 커서 보이게
        UpdateGallery();
        AudioManager.Instance.PlayBGM(bgmSound); // 브금 재생
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLanguageChanged;
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLanguageChanged;

        if (AudioManager.Instance != null)
            AudioManager.Instance.StopBGM();
    }

    /// <summary>
    /// 엔딩 데이터 및 바인더 상태 업데이트
    /// </summary>
    public void UpdateGallery()
    {
        for (int i = 0; i < endingBinders.Count; i++)
        {
            var data = endingBinders[i];

            data.endingNumber = i + 1;

            EndingRecord record = EndingSaveManager.Instance.GetEndingRecord(data.type);

            data.isUnlocked = record != null && record.isUnlocked;

            data.firstClearTime = data.isUnlocked ? record.firstTime : 0f;
            data.firstClearDate = data.isUnlocked ? record.firstDate : "";

            data.bestClearTime = data.isUnlocked ? record.bestTime : 0f;
            data.bestClearDate = data.isUnlocked ? record.bestDate : "";

            if (data.binder != null)
            {
                data.binder.Initialize(this, data.type, data.isUnlocked);
            }
        }
    }

    /// <summary>
    /// 특정 엔딩 자료 열람
    /// </summary>
    public void OpenEndingDetail(EEndingType type)
    {
        if (detailView.IsOpened) return;

        EndingBinderData data = endingBinders.Find(b => b.type == type);

        if (data == null || !data.isUnlocked)
            return;

        currentOpenedBinder = data;

        detailView.ShowDetail(data);
    }

    /// <summary>
    /// 엔딩 자료 닫기
    /// </summary>
    public void CloseEndingDetail()
    {
        detailView.CloseDetail();
        currentOpenedBinder = null;
    }

    /// <summary>
    /// 언어 변경 시 현재 열람 중인 자료 갱신
    /// </summary>
    private void OnLanguageChanged(Locale newLocale)
    {
        if (detailView.IsOpened && currentOpenedBinder != null)
        {
            detailView.RefreshDetail(currentOpenedBinder);
        }
    }
}
