using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 전역적인 오디오 재생과 공통으로 사용할 오디오 함수를 관리한다.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;

    [SerializeField] private AudioClip deepSeaMonsterExplosionSound; // 심해 괴물이 부딪혀서 나는 폭발 사운드
    [SerializeField] private AudioClip buttonHoverSound;
    [SerializeField] private AudioClip buttonClickSound;
    public AudioClip fanSound; // 임시 브금으로 쓰기

    public float MasterVolume { get; private set; } = 0.5f;
    public float BGMVolume { get; private set; } = 0.5f;
    public float SFXVolume { get; private set; } = 0.5f;

    private float _masterOffsetDb = -12f;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        ApplyAllVolumes();
    }

    public void ApplyAllVolumes()
    {
        SetMasterVolume(MasterVolume);
        SetBGMVolume(BGMVolume);
        SetSFXVolume(SFXVolume);
    }

    public void SetMasterVolume(float value)
    {
        MasterVolume = Mathf.Clamp01(value);
        float sliderDb = MasterVolume <= 0.0001f ? -80f : Mathf.Log10(MasterVolume) * 20f;
        float finalDb = MasterVolume <= 0.0001f ? -80f : Mathf.Clamp(sliderDb + _masterOffsetDb, -80f, 0f);
        audioMixer.SetFloat("Master", finalDb);
    }

    public void SetBGMVolume(float value)
    {
        BGMVolume = Mathf.Clamp01(value);
        float dB = BGMVolume <= 0.0001f ? -80f : Mathf.Log10(BGMVolume) * 20f;
        audioMixer.SetFloat("BGM", dB);
    }

    public void SetSFXVolume(float value)
    {
        SFXVolume = Mathf.Clamp01(value);
        float dB = SFXVolume <= 0.0001f ? -80f : Mathf.Log10(SFXVolume) * 20f;
        audioMixer.SetFloat("SFX", dB);
    }

    public void SetSFXAudioSourceVolume(float volume)
    {
        sfxSource.volume = volume;
    }

    public void PlayBGM(AudioClip clip, bool loop = true)
    {
        bgmSource.clip = clip;
        bgmSource.loop = loop;
        bgmSource.Play();
    }

    /// <summary>
    /// 전역 오디오 한 번만 재생
    /// </summary>
    /// <param name="clip"></param>
    public void PlayGlobalOneShot(AudioClip clip, float volumeScale = 1f)
    {
        sfxSource.PlayOneShot(clip, volumeScale); // 한 번만 재생
    }

    /// <summary>
    /// 전역 오디오 루프 재생(오디오 매니저의 sfxSource에서 재생됨)
    /// </summary>
    /// <param name="clip">오디오 클립</param>
    public void PlayGlobalSFXLoop(AudioClip clip)
    {
        sfxSource.clip = clip;
        sfxSource.Play(); // 재생
    }

    public void StopBGM()
    {
        bgmSource.Stop();
    }

    public void StopSFX()
    {
        sfxSource.Stop();
    }

    public void FadeOutSFX(float fadeDuration = 0.5f)
    {
        if (sfxSource == null) return;

        // 기존 진행 중인 트윈 중단 후, 지정된 시간 동안 볼륨을 0으로 줄이고 정지
        sfxSource.DOKill();
        sfxSource.DOFade(0f, fadeDuration).OnComplete(() =>
        {
            sfxSource.Stop();
            sfxSource.volume = 1f; // 다음 사운드 재생을 위해 볼륨 원복
        });
    }

    /// <summary>
    /// 해당 오디오 소스에서 안전하게 재생(매 프레임 반복되는 곳에서 호출 시 한 번만 Play(Loop)되도록 함)
    /// </summary>
    /// <param name="audioSource">소리를 재생할 오디오 소스(Loop)</param>
    /// <param name="audioClip">오디오 클립</param>
    /// <param name="pitch">피치 - 기본: 1</param>
    public void PlaySoundSafe(AudioSource audioSource, AudioClip audioClip, float pitch = 1f)
    {
        // 현재 클립 재생 중 -> 중복으로 재생하지 않고 종료
        if (audioSource.clip == audioClip && audioSource.isPlaying)
            return;

        audioSource.clip = audioClip;
        audioSource.pitch = pitch; // 피치 설정 가능
        audioSource.Play();
    }

    /// <summary>
    /// 심해 괴물 폭발 사운드 재생(RadarController는 엔딩으로 씬 넘어갈 시 삭제되므로 이곳에서 함)
    /// </summary>
    public void PlayDeepSeaMonsterExplosionSound()
    {
        PlayGlobalSFXLoop(deepSeaMonsterExplosionSound);
    }

    /// <summary>
    /// 버튼 호버 사운드 재생 함수
    /// </summary>
    public void PlayButtonHoverSound() => sfxSource.PlayOneShot(buttonHoverSound);

    /// <summary>
    /// 버튼 클릭 사운드 재생 함수
    /// </summary>
    public void PlayButtonClickSound() => sfxSource.PlayOneShot(buttonClickSound);

    // /// <summary>
    // /// 버튼 소리 설정(호버, 클릭)
    // /// </summary>
    // /// <param name="button"></param>
    // public void SetupButtonSounds(Button button)
    // {
    //     // 각 버튼에 EventTrigger 컴포넌트가 없다면 추가
    //     EventTrigger trigger = button.gameObject.GetComponent<EventTrigger>();
    //     if (trigger == null) trigger = button.gameObject.AddComponent<EventTrigger>();

    //     // 호버(PointerEnter) 이벤트 연결
    //     AddEvent(trigger, EventTriggerType.PointerEnter, PlayButtonHoverSound);

    //     // 클릭(PointerClick) 이벤트 연결
    //     AddEvent(trigger, EventTriggerType.PointerClick, PlayButtonClickSound);
    // }

    // // 이벤트를 등록하는 헬퍼 함수
    // void AddEvent(EventTrigger trigger, EventTriggerType type, System.Action action)
    // {
    //     EventTrigger.Entry entry = new EventTrigger.Entry();
    //     entry.eventID = type;
    //     entry.callback.AddListener((data) => { action(); });
    //     trigger.triggers.Add(entry);
    // }
}
