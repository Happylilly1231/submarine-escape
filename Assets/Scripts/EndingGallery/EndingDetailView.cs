using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using System;

public class EndingDetailView : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject detailPanel;

    [Header("Ending Information")]
    [SerializeField] private Image endingImage;
    [SerializeField] private TextMeshProUGUI endingNumberText;
    [SerializeField] private TextMeshProUGUI endingTitleText;
    [SerializeField] private TextMeshProUGUI endingDescriptionText;

    [Header("Ending Records")]
    [SerializeField] private TextMeshProUGUI firstTimeText;
    [SerializeField] private TextMeshProUGUI bestTimeText;

    public bool IsOpened { get; private set; }

    private void Awake()
    {
        detailPanel.SetActive(false);
    }

    /// <summary>
    /// 엔딩 자료 열람
    /// </summary>
    public void ShowDetail(EndingBinderData data)
    {
        if (IsOpened) return;

        RefreshDetail(data);

        IsOpened = true;
        detailPanel.SetActive(true);
    }

    /// <summary>
    /// 엔딩 자료 내용 갱신
    /// </summary>
    public void RefreshDetail(EndingBinderData data)
    {
        endingImage.sprite = data.endingImage;

        endingNumberText.text = data.endingNumber.ToString("D2");

        endingTitleText.text =
            data.LocalizedEndingTitle;

        endingDescriptionText.text =
            data.LocalizedEndingDescription;

        firstTimeText.text =
            FormatTime(data.firstClearTime, data.firstClearDate);

        bestTimeText.text =
            FormatTime(data.bestClearTime, data.bestClearDate);
    }

    /// <summary>
    /// 엔딩 자료 닫기
    /// </summary>
    public void CloseDetail()
    {
        if (!IsOpened) return;

        IsOpened = false;
        detailPanel.SetActive(false);
    }

    /// <summary>
    /// 달성 날짜 및 시간을 yy/MM/dd | HH:MM:SS 형식으로 변환
    /// </summary>
    private string FormatTime(float seconds, string date)
    {
        TimeSpan time = TimeSpan.FromSeconds(
            Mathf.Max(0f, seconds)
        );

        string formattedTime =
            $"{(int)time.TotalHours:D2}:" +
            $"{time.Minutes:D2}:" +
            $"{time.Seconds:D2}";

        string formattedDate = "--/--/--";

        if (DateTime.TryParseExact(
            date,
            "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None,
            out DateTime parsedDate))
        {
            formattedDate = parsedDate.ToString(
                "yy/MM/dd",
                System.Globalization.CultureInfo.InvariantCulture
            );
        }

        return $"{formattedDate} | {formattedTime}";
    }
}
