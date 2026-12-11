using TMPro;
using UnityEngine;

public class VersionDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI versionText;

    [Header("플랫폼 태그(STEAM, STOVE 등) 표시 여부")]
    [SerializeField] private bool showPlatformTag = false; // 테스트할 때만 켜고 실제 빌드에서는 false로 안 보이게 함

    private void Awake()
    {
        UpdateVersionText();
    }

    private void UpdateVersionText()
    {
        if (versionText == null) return;

        // Project Settings > Player > Version에 입력한 값을 자동으로 가져옴
        string version = $"v{Application.version}";

        if (showPlatformTag)
        {
#if PLATFORM_STEAM
            version += " [STEAM]";
#elif PLATFORM_STOVE
            version += " [STOVE]";
#else
            version += " [DEV]";
#endif
        }

        versionText.text = version;
    }
}