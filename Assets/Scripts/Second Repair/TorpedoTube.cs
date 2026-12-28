using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

public class TorpedoTube : MonoBehaviour
{
    [SerializeField] private GameObject door; // 문
    [SerializeField] private GameObject panelButton; // 패널의 문 버튼
    [SerializeField] private Transform[] lockingDogPivots; // 4방향 잠금장치 피봇 트랜스폼 배열
    [SerializeField] private Outline[] lockingDogOutlines; // 잠금장치 아웃라인 배열
    [SerializeField] private int torpedoTubeNum; // 1 ~ 4번
    public int TorpedoTubeNum => torpedoTubeNum;

    [Header("Audio")]
    private AudioSource _audioSource;
    public AudioSource audioSource => _audioSource;
    [SerializeField] private AudioClip metalUnlockSound;
    [SerializeField] private AudioClip openDoorSound;
    [SerializeField] private AudioClip closeDoorSound;

    public bool IsOpened { get; private set; } // 문 열린 여부
    public bool IsUnlocked { get; private set; } // 잠금 해제 여부
    private bool _isCloseAvailable = true;
    public bool IsCloseAvailable // 문 닫기 가능 여부
    {
        get => _isCloseAvailable;
        set
        {
            _isCloseAvailable = value;

            // 닫기 가능 여부가 바뀌면 닫기 버튼 상태만 갱신 (열기 버튼은 건드리지 않음)
            OnCloseButtonStateChanged?.Invoke(IsOpened && _isCloseAvailable);
        }
    }

    private bool _isRotating = false; // 문 회전 중 여부

    public event Action OnUnlocked; // 잠금 해제 이벤트
    public static event Action OnOpened; // 문 열림 이벤트
    public static event Action OnClosed; // 문 닫힘 이벤트
    public event Action<bool> OnDoorOpenStateChanged; // 순수 문 열림/닫힘 상태 (열기 버튼용)
    public event Action<bool> OnCloseButtonStateChanged; // 닫기 버튼 활성화 여부 (닫기 버튼용)

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
    }

    private void Start()
    {
        IsOpened = false;
        IsUnlocked = false;
        IsCloseAvailable = true;

        if (torpedoTubeNum == 3) // 3번 발사관은 잠금해제 된 상태임
        {
            SetUnlockedInstant();
        }
        else
            IsUnlocked = false;
    }

    public void SetLockingDogOutlinesShow(bool isShow)
    {
        foreach (var lockingDogOutline in lockingDogOutlines)
        {
            lockingDogOutline.enabled = isShow;
        }
    }

    /// <summary>
    /// [초기화/세이브 로드용] 연출과 소리 없이 즉시 잠금 해제 상태로 세팅
    /// </summary>
    public void SetUnlockedInstant()
    {
        IsUnlocked = true;

        foreach (Transform lockingDogPivot in lockingDogPivots)
        {
            // 현재 각도에서 -90도 더한 최종 각도로 즉시 고정
            lockingDogPivot.localRotation *= Quaternion.Euler(-90f, 0f, 0f);
        }

        if (torpedoTubeNum == 4)
        {
            door.transform.localRotation *= Quaternion.Euler(0f, -3f, 0f);
        }

        OnUnlocked?.Invoke();
    }

    /// <summary>
    /// 문 잠금 해제
    /// </summary>
    public void Unlock()
    {
        // 잠금 장치 열리는 소리
        _audioSource.PlayOneShot(metalUnlockSound);

        for (int i = 0; i < lockingDogPivots.Length; i++)
        {
            bool isLast = (i == lockingDogPivots.Length - 1);

            Tween t = lockingDogPivots[i].DOLocalRotate(new Vector3(-90f, 0f, 0f), 2f, RotateMode.LocalAxisAdd);

            // 완료 콜백은 마지막 피벗 트윈에만 한 번 연결
            if (isLast)
            {
                t.OnComplete(HandleUnlockComplete);
            }
        }
    }

    private void HandleUnlockComplete()
    {
        switch (torpedoTubeNum)
        {
            case 1: // 1번 발사관 -> 문 진동하다가 폭발 사망 엔딩
                door.transform.DOShakeRotation(2f, new Vector3(2f, 2f, 2f), 10)
                .OnComplete(() =>
                {
                    // 폭발 소리 재생
                    AudioManager.Instance.PlayGlobalOneShot(SubmarineInGameManager.instance.explosionSound);

                    // 폭발 사망 엔딩
                    GameManager.instance.GameOver(EEndingType.PuzzleExplosion);
                });
                break;

            case 4: // 4번 발사관 -> 문이 약간 비틀어짐(비정상)
                door.transform.DOLocalRotate(new Vector3(0f, -3f, 0f), 1f, RotateMode.LocalAxisAdd)
                .OnComplete(() =>
                {
                    // 비틀어지는 것까지 보여준 다음에 exit되게 함
                    IsUnlocked = true;
                    OnUnlocked?.Invoke();
                });
                break;

            default: // 나머지 경우
                IsUnlocked = true;
                OnUnlocked?.Invoke();
                break;
        }
    }

    /// <summary>
    /// 문 열기/닫기
    /// </summary>
    /// <param name="isOpen">여는 여부</param>
    public void SetDoorOpenState(bool isOpen)
    {
        if (_isRotating) return;
        if (IsOpened == isOpen) return;
        if (!isOpen && !IsCloseAvailable) return; // 닫기 불가인데 닫으려는 경우

        _isRotating = true;

        // 문을 닫기 시작하면 즉시 닫기 버튼 비활성화 알림
        if (!isOpen)
        {
            OnCloseButtonStateChanged?.Invoke(false);
        }

        float rotValue;
        if (isOpen)
        {
            rotValue = -90f;

            // 문 열기 소리
            _audioSource.PlayOneShot(openDoorSound);
        }
        else
        {
            rotValue = 90f;

            // 문 닫기 소리
            _audioSource.PlayOneShot(closeDoorSound);
        }

        door.transform.DOLocalRotate(new Vector3(0f, rotValue, 0f), 2f, RotateMode.WorldAxisAdd)
        .OnComplete(() =>
        {
            IsOpened = isOpen;
            _isRotating = false;

            // 순수 문 열림/닫힘 상태 알림
            OnDoorOpenStateChanged?.Invoke(isOpen);

            // 닫기 버튼 활성화 여부 알림
            OnCloseButtonStateChanged?.Invoke(isOpen && IsCloseAvailable);

            if (isOpen)
                OnOpened?.Invoke();
            else
                OnClosed?.Invoke();
        });
    }

    #region Save & Load
    /// <summary>
    /// 어뢰 장전이 완료된 발사관 상태 복원
    /// </summary>
    public void RestoreLoadedState()
    {
        // 잠금장치 해제 상태 복원
        if (!IsUnlocked)
        {
            foreach (Transform pivot in lockingDogPivots)
            {
                pivot.DOKill(false);

                pivot.localRotation *= Quaternion.Euler(-90f, 0f, 0f);
            }
        }

        IsUnlocked = true;

        // 장전 완료 시 문이 닫혀 있는 상태
        IsOpened = false;
        IsCloseAvailable = true;
        _isRotating = false;

        SetLockingDogOutlinesShow(false);

        // 수동 유압 장치의 해당 어뢰관 버튼 활성화
        OnUnlocked?.Invoke();
    }
    #endregion
}
