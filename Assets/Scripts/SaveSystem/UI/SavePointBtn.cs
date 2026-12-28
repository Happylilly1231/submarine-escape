using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// 세이브 포인트 선택 버튼 관리
/// <para> - 해금된 세이브 포인트 UI 표시 </para>
/// <para> - 세이브 포인트 이름, 플레이 시간 및 저장 날짜 표시 </para>
/// <para> - 선택한 세이브 포인트 로드 예약 및 게임 시작 </para>
/// </summary>
public class SavePointBtn : MonoBehaviour
{
    [SerializeField] private List<Button> saveBtns;

    #region 세이브 포인트 UI

    /// <summary>
    /// 전체 세이브 포인트 데이터에 따라 버튼 UI 업데이트
    /// <para> - 해금된 세이브 포인트만 활성화 </para>
    /// <para> - 세이브 포인트 정보 및 클릭 이벤트 갱신 </para>
    /// </summary>
    public void UpdateSavePointUI()
    {
        if (SavePointManager.Instance == null)
            return;

        // 실제 저장 순서대로 세이브 포인트 가져오기
        List<SavePointData> orderedSavePoints = SavePointManager.Instance.GetOrderedSavePoints();

        // 버튼 초기화
        foreach (Button btn in saveBtns)
        {
            if (btn == null)
                continue;

            btn.onClick.RemoveAllListeners();

            btn.gameObject.SetActive(false);
        }

        // 표시 가능한 버튼 검색
        List<Button> availableButtons = saveBtns.FindAll(btn => btn != null);

        // 실제 Hierarchy 순서대로 버튼 정렬
        availableButtons.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));

        int count = Mathf.Min(availableButtons.Count, orderedSavePoints.Count);

        // 저장 순서대로 버튼 정보 적용
        for (int i = 0; i < count; i++)
        {
            Button btn = availableButtons[i];

            SavePointData data = orderedSavePoints[i];

            // 버튼 활성화
            btn.gameObject.SetActive(true);

            // 버튼 내용 갱신
            UpdateButtonContent(btn, data);

            // 실제 세이브 포인트 종류 연결
            ESavePointType targetType = data.savePointType;

            btn.onClick.AddListener(() => OnSavePointButtonClicked(targetType));
        }

        // 버튼 개수 부족 검사
        if (orderedSavePoints.Count > availableButtons.Count)
        {
            Debug.LogWarning("[SavePointBtn] 세이브 포인트 버튼 개수가 부족합니다.");
        }
    }

    /// <summary>
    /// 세이브 포인트 버튼의 텍스트 정보 갱신
    /// </summary>
    /// <param name="btn">갱신할 세이브 포인트 버튼</param>
    /// <param name="data">표시할 세이브 포인트 데이터</param>
    private void UpdateButtonContent(Button btn, SavePointData data)
    {
        // 이름, 플레이 시간, 저장 날짜 오브젝트 확인
        if (btn.transform.childCount < 3)
        {
            Debug.LogWarning($"[SavePointBtn] {btn.name}의 UI 구성이 올바르지 않습니다.");

            return;
        }

        TextMeshProUGUI nameText = btn.transform.GetChild(0).GetComponent<TextMeshProUGUI>();

        TextMeshProUGUI playTimeText = btn.transform.GetChild(1).GetComponent<TextMeshProUGUI>();

        TextMeshProUGUI saveDateText = btn.transform.GetChild(2).GetComponent<TextMeshProUGUI>();

        // 세이브 포인트 이름
        if (nameText != null)
            nameText.text = GetLocalizedContent(data.savePointType);

        // 플레이 시간
        if (playTimeText != null)
            playTimeText.text = FormatTime(data.playTime);

        // 저장 날짜
        if (saveDateText != null)
            saveDateText.text = data.saveDate;
    }

    #endregion

    #region 세이브 포인트 선택

    /// <summary>
    /// 세이브 포인트 버튼 클릭 시 호출
    /// <para> - 선택한 세이브 포인트 로드 예약 </para>
    /// <para> - 로드 예약 성공 시 게임 시작 </para>
    /// </summary>
    /// <param name="type">선택한 세이브 포인트 종류</param>
    private void OnSavePointButtonClicked(ESavePointType type)
    {
        if (SavePointManager.Instance == null || GameManager.instance == null)
        {
            return;
        }

        // 세이브 포인트 로드 예약
        if (!SavePointManager.Instance.TryQueryLoadFromTitle(type))
        {
            Debug.LogWarning($"[SavePointBtn] {type} 로드 예약 실패");

            return;
        }

        Debug.Log($"[SavePointBtn] {type} 기점으로 게임을 시작합니다.");

        // 게임 시작 및 대상 씬 이동
        GameManager.instance.StartGame();
    }

    #endregion

    #region 텍스트 변환

    /// <summary>
    /// 인게임 경과 시간을 MM:SS 형식으로 변환
    /// </summary>
    /// <param name="time">인게임 경과 시간(초)</param>
    /// <returns>변환된 시간 문자열</returns>
    private string FormatTime(float time)
    {
        int minutes = Mathf.FloorToInt(time / 60);
        int seconds = Mathf.FloorToInt(time % 60);

        return $"{minutes:00}:{seconds:00}";
    }

    /// <summary>
    /// 세이브 포인트 종류에 해당하는 로컬라이징 텍스트 반환
    /// </summary>
    /// <param name="type">세이브 포인트 종류</param>
    /// <returns>현재 언어에 해당하는 세이브 포인트 이름</returns>
    public string GetLocalizedContent(ESavePointType type)
    {
        return LocalizationHelper.GetLocalizedText($"SavePoint/Name/{type}");
    }

    #endregion
}