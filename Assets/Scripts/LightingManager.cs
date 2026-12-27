using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 조명 관리
/// </summary>
public class LightingManager : MonoBehaviour
{
    [SerializeField] private Transform[] lightParents; // 조명 부모 객체들 (0, 1: 1층 / 2, 3: 2층)
    private Light[][] _lightsArray; // Light 이차원 배열(부모 객체 index, 해당 부모의 자식 간의 index)
    private Material[][] _bulbMaterialsArray; // 전구 머티리얼 이차원 배열

    [Header("층별 조명 최적화")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private float secondFloorY = 6f;   // 2층 기준 Y 높이

    [Header("조명 색상")]
    [SerializeField] private Color fluorescentLightColor = new Color32(195, 216, 224, 255); // #C3D8E0

    private bool _isFirstFloorLightsOff = false; // 현재 1층 조명이 높이 조건으로 꺼져 있는지 여부
    private bool _isForceFirstFloorOn = false; // 외부 연출 등으로 인해 1층 조명을 강제로 켜두어야 하는 상태인지 여부

    public bool IsPowerOn { get; private set; } // 현재 전력 복구 여부(=불 켜져있는지 여부)

    // 이벤트
    public event Action<bool> OnLightChanged; // 조명 켜지거나 꺼질 때 이벤트
    public event Action OnLightTurnedOn; // 조명 켜질 때 이벤트

    // 싱글톤 변수
    public static LightingManager instance;

    /// <summary>
    /// 싱글톤 구현
    /// </summary>
    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (playerTransform == null)
        {
            playerTransform = PlayerManager.Instance.playerMove.transform;
        }

        // 이차원 배열 동적 할당
        _lightsArray = new Light[lightParents.Length][];
        _bulbMaterialsArray = new Material[lightParents.Length][];

        // Light & 전구 머티리얼 배열 초기화
        for (int i = 0; i < lightParents.Length; i++)
        {
            _lightsArray[i] = lightParents[i].GetComponentsInChildren<Light>();

            _bulbMaterialsArray[i] = new Material[_lightsArray[i].Length];
            for (int j = 0; j < _lightsArray[i].Length; j++)
            {
                // 기본 형광등 색상 설정(#C3D8E0)
                _lightsArray[i][j].color = fluorescentLightColor;
                Transform bulbTransform = _lightsArray[i][j].transform.parent.GetChild(0); // Light 컴포넌트 객체의 부모의 첫번째 자식이 전구임
                _bulbMaterialsArray[i][j] = bulbTransform.GetComponent<Renderer>().material;
            }
        }

        // 초기 설정
        LightToggle(false); // 조명 끄기
        Debug.Log("조명을 껐습니다.");
    }

    private void Update()
    {
        // 게임 정지 중에는 검사 X
        if (GameManager.instance.IsPausing) return;
        // 전력이 꺼져 있거나 플레이어가 없을 때도 검사 X
        if (!IsPowerOn || playerTransform == null) return;

        // 강제 점등 중이 아닐 때만 높이 조건 체크
        // 현재 1층 불을 켜야하는지 여부 검사
        bool shouldTurnOffFirstFloor = !_isForceFirstFloorOn && (playerTransform.position.y > secondFloorY);

        // 상태가 바뀔 때만 1층 조명(0, 1번 인덱스) 제어
        if (_isFirstFloorLightsOff != shouldTurnOffFirstFloor)
        {
            _isFirstFloorLightsOff = shouldTurnOffFirstFloor;
            SetFirstFloorLightsEnabled(!shouldTurnOffFirstFloor);
        }
    }

    /// <summary>
    /// 1층 조명(0, 1번 인덱스) 일괄 켜기/끄기
    /// </summary>
    private void SetFirstFloorLightsEnabled(bool isEnabled)
    {
        for (int i = 0; i <= 1 && i < _lightsArray.Length; i++)
        {
            for (int j = 0; j < _lightsArray[i].Length; j++)
            {
                _lightsArray[i][j].enabled = isEnabled;
            }
        }
    }

    /// <summary>
    /// 구역 파괴 연출 등 외부에서 1층 조명을 강제로 켜거나 원래 높이 조건대로 복구할 때 호출
    /// </summary>
    public void SetForceFirstFloorLightOn(bool isForceOn)
    {
        _isForceFirstFloorOn = isForceOn;

        // 전체 전력이 꺼져있다면 조명을 켜지 않고 상태만 저장해둠
        if (!IsPowerOn) return;

        // 강제 켜기가 활성화되면 무조건 1층 조명을 켜고, 해제되면 현재 플레이어 높이에 맞춰 즉시 갱신
        bool shouldTurnOffFirstFloor = !_isForceFirstFloorOn && (playerTransform != null && playerTransform.position.y > secondFloorY);

        if (_isFirstFloorLightsOff != shouldTurnOffFirstFloor)
        {
            _isFirstFloorLightsOff = shouldTurnOffFirstFloor;
            SetFirstFloorLightsEnabled(!shouldTurnOffFirstFloor);
        }
    }

    /// <summary>
    /// 조명 켜기/끄기
    /// </summary>
    /// <param name="isTurnOn">조명 켜는지 여부</param>
    public void LightToggle(bool isTurnOn)
    {
        IsPowerOn = isTurnOn;

        // 배열에 저장된 모든 Light 컴포넌트의 활성화 여부 설정
        for (int i = 0; i < _lightsArray.Length; i++)
        {
            for (int j = 0; j < _lightsArray[i].Length; j++)
            {
                _lightsArray[i][j].enabled = isTurnOn;
            }
        }

        Color currenBulbMaterialColor; // 현재 전구 머티리얼 색
        if (isTurnOn) // 조명이 켜지면
        {
            FXManager.instance.BloomOn(0.5f); // 매우 약한 발광 효과
            currenBulbMaterialColor = Color.white; // 현재 전구 머티리얼 색을 하얀색으로 변경 

            // 불이 켜지는 순간 플레이어가 이미 2층(y > 6)에 있다면 1층 조명은 바로 끔
            if (playerTransform != null)
            {
                // 강제 점등 중이 아닐 때만 높이 체크
                _isFirstFloorLightsOff = !_isForceFirstFloorOn && (playerTransform.position.y > secondFloorY);
                if (_isFirstFloorLightsOff)
                {
                    SetFirstFloorLightsEnabled(false);
                }
            }
        }
        else // 조명이 꺼지면
        {
            FXManager.instance.BloomOn(4f); // 강한 발광 효과
            currenBulbMaterialColor = Color.black; // 현재 전구 머티리얼 색을 검은색으로 변경
            _isFirstFloorLightsOff = false;
        }

        // 배열에 저장된 모든 전구 머티리얼 색을 현재 전구 머티리얼 색으로 변경
        for (int i = 0; i < _lightsArray.Length; i++)
        {
            for (int j = 0; j < _lightsArray[i].Length; j++)
            {
                _bulbMaterialsArray[i][j].color = currenBulbMaterialColor;
            }
        }

        // 조명 켜지거나 꺼질 때 이벤트 알림
        OnLightChanged?.Invoke(isTurnOn); // 인자는 켜진 여부
        if (isTurnOn) OnLightTurnedOn?.Invoke();
    }
}
