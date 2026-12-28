using UnityEngine.Localization.Settings;

public static class LocalizationHelper
{
    /// <summary>
    /// 상호작용 텍스트 번역 얻기 (기본 번역 얻을 때도 사용 가능)
    /// </summary>
    /// <param name="key">원하는 번역 키</param>
    /// <param name="keyBinding">바인딩된 상호작용 키 (기본: 없음)</param>
    /// <returns>바인딩된 키가 없으면 번역 그대로 뽑고, 있으면 ~ [상호작용 키] 형태로 반환</returns>
    public static string GetLocalizedText(string key, string keyBinding = "")
    {
        string translatedText = LocalizationSettings.StringDatabase.GetLocalizedString("ST_UI", key);

        if (string.IsNullOrEmpty(keyBinding))
            return translatedText;

        return $"{translatedText} [{keyBinding}]";
    }

    /// <summary>
    /// 변수가 포함된 번역 얻기
    /// </summary>
    /// <param name="key">원하는 번역 키</param>
    /// <param name="paramValue">해당 키에 들어갈 변수({0} 자리에 들어갈 변수) (기본: 없음)</param>
    /// <param name="keyBinding">바인딩된 키</param>
    /// <returns>바인딩된 키가 없으면 번역 그대로 뽑고, 있으면 ~ [키] 형태로 반환</returns>
    public static string GetLocalizedTextWithParameter(string key, string paramValue, string keyBinding = "")
    {
        // {0} 자리 <- paramValue
        string translatedText = LocalizationSettings.StringDatabase.GetLocalizedString("ST_UI", key, new object[] { paramValue });

        if (string.IsNullOrEmpty(keyBinding))
            return translatedText;
        else
            return $"{translatedText} [{keyBinding}]";
    }
}
