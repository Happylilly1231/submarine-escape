using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;
using System.Runtime.Serialization;

public class Door : MonoBehaviour, IInteractable, IAbilityInteractable
{
    public bool CanDestroy => true;
    public string OBJECT_KEY => "Object/Door";

    [SerializeField] private Transform frontTransform; // 문 앞 트랜스폼
    [SerializeField] private Transform backTransform; // 문 뒤 트랜스폼
    [SerializeField] private Transform centerTransform; // 중앙 트랜스폼
    [SerializeField] private AudioClip doorOpenSound;
    [SerializeField] private AudioClip doorCloseSound;

    public Vector3 frontPos; // 문 앞 위치
    public Vector3 backPos; // 문 뒤 위치
    public Vector3 centerPos; // 중앙 위치

    public bool isOpened = false; // 열려있는지 변수
    private Transform _doorAxis;
    private float _openDuration = 1f; // 여는 시간
    private bool _isMoving = false;
    public bool isLocked;
    public bool isAdditionalLocked = false; // 추가적으로 잠금됨
    public bool isRepairNeed = false; // 수리 필요 여부

    [SerializeField] private string uniqueID;
    public string UniqueID => uniqueID;
    public bool IsDestroyed => !gameObject.activeSelf;

    public static event Action OnDoorOpenStateChanged; // 문이 열리고 닫힐 때 이벤트
    public static event Action<Door> OnDoorClosed; // 문이 닫힐 때 이벤트(문을 인자로 넘겨줌)

    private OcclusionPortal _occlusionPortal;

    private Tween _doorTween; // 현재 실행 중인 트윈을 저장할 변수

    private AudioSource _audioSource;

#if UNITY_EDITOR

    [ContextMenu("Generate Unique ID")]
    private void GenerateUniqueID()
    {
        UnityEditor.Undo.RecordObject(this, "Generate Door ID");

        uniqueID = Guid.NewGuid().ToString();

        UnityEditor.PrefabUtility
            .RecordPrefabInstancePropertyModifications(this);

        UnityEditor.EditorUtility.SetDirty(this);
    }

#endif

    private void Awake()
    {
        _occlusionPortal = GetComponent<OcclusionPortal>();
        _doorAxis = transform.parent; // 문 회전 축
        _audioSource = GetComponent<AudioSource>();
    }

    void Start()
    {
        frontPos = frontTransform.position;
        backPos = backTransform.position;
        centerPos = centerTransform.position;
    }

    /// <summary>
    /// 상호작용 UI에 표시할 텍스트
    /// </summary>
    /// <returns></returns>
    public string GetInteractText()
    {
        if (_isMoving) return "";
        if (PlayerManager.Instance.CheckMonsterTransformation())
        {
            return LocalizationHelper.GetLocalizedTextWithParameter("Interact/Destructible", LocalizationHelper.GetLocalizedText(OBJECT_KEY));
        }
        if (SubmarineInGameManager.instance && SubmarineInGameManager.instance.CurrentAlertArea == AlertArea.MachinerySpace) return ""; // 기계실 경보 발생돼서 기계실에 갇힌 경우에는 문 열 수 없음
        if (isRepairNeed) return LocalizationHelper.GetLocalizedText("Interact/BrokenRepairRequired");
        if (isLocked) return LocalizationHelper.GetLocalizedText("Interact/Locked");
        if (isAdditionalLocked) return LocalizationHelper.GetLocalizedText("Interact/StillLocked");
        if (isOpened)
            return LocalizationHelper.GetLocalizedText("Interact/Close", "E");
        else
            return LocalizationHelper.GetLocalizedText("Interact/Open", "E");
    }

    /// <summary>
    /// 플레이어가 E키를 입력할 때 문을 열거나 닫음
    /// </summary>
    public void Interact()
    {
        if (_isMoving) return;

        if (PlayerManager.Instance.CheckMonsterTransformation())
        {
            // InteractWithAbility();
            return;
        }

        if (isLocked || isAdditionalLocked || isRepairNeed || (SubmarineInGameManager.instance && SubmarineInGameManager.instance.CurrentAlertArea == AlertArea.MachinerySpace)) return;

        if (!isOpened)
        {
            // 플레이어 위치에 따라 방향 결정 후 열기
            float targetAngle = GetTargetAngleBasedOnPlayer();
            OpenDoor(targetAngle);
        }
        else
        {
            // 닫기 (0도로 복귀)
            CloseDoor();
        }
    }

    public void InteractWithAbility()
    {
        PlayerManager.Instance.playerAbility.TryDestroy(transform.parent.gameObject, LocalizationHelper.GetLocalizedText(OBJECT_KEY)); // gameobject 대신 부모인 Door Axis Pos를 비활성화하게 함 (문에 자식으로 있지 않고 문 부모 아래에 키패드나 자물쇠 등이 있는 경우가 있어서)
    }

    public bool CanInteractwithSelectedItem(Item item)
    {
        return false;
    }

    private float GetTargetAngleBasedOnPlayer()
    {
        // 플레이어의 현재 위치 가져오기
        Vector3 playerPos = PlayerManager.Instance.playerMoveBase.transform.position;

        // 플레이어와 frontPoint 사이의 거리 vs backPoint 사이의 거리 비교
        float distToFront = Vector3.Distance(playerPos, frontPos);
        float distToBack = Vector3.Distance(playerPos, backPos);

        // 앞에서 보면 -90도(뒤로 밀기), 뒤에서 보면 90도(앞으로 밀기)
        return (distToFront < distToBack) ? -90f : 90f;
    }

    /// <summary>
    /// 문 열기
    /// </summary>
    /// <param name="angle">문 열 각도 (문 축의 로컬 기준)</param>
    /// <param name="isRotate">회전 여부 (기본: true, false면 회전 없이 진행, 이때 angle은 그냥 0 넣으면 됨)</param>
    public virtual void OpenDoor(float angle, bool isRotate = true)
    {
        _isMoving = true;

        // 탈출실 문을 연 경우
        if (gameObject.CompareTag("EscapeRoomDoor"))
        {
            // SubmarineInGameManager.instance.hasEverOpenedEscapeDoor = true; // 탈출실 문 한번이라도 열었음으로 설정(이후에 조종실에서 경보가 울려도 탈출실에 계속 있음)
            SubmarineInGameManager.instance.AlertOn(AlertArea.EscapeRoom); // 경보 발생

        }
        // 선원실 1-4 문을 연 경우
        else if (gameObject.CompareTag("CrewRoom4Door"))
        {
            ObjectiveManager.Instance.CompleteObjective("UnlockCrewRoom");
        }
        // 기계실 문을 연 경우
        else if (gameObject.CompareTag("MachinerySpaceDoor"))
        {
            // 비상 폐쇄 중인 상태 & 외부에서 열었을 때만 -> 경보 발생
            if (SubmarineInGameManager.instance.machinerySpaceDoorRepairController.IsEmergencyLockdown) // 비상 폐쇄 중인지 검사
            {
                Vector3 playerPos = SubmarineInGameManager.instance.player.transform.position;

                Vector2 playerXZ = new Vector2(playerPos.x, playerPos.z);
                Vector2 frontXZ = new Vector2(frontPos.x, frontPos.z);
                Vector2 backXZ = new Vector2(backPos.x, backPos.z);

                // 평면 거리 계산 (제곱 거리 사용)
                float frontSqrDist = (frontXZ - playerXZ).sqrMagnitude;
                float backSqrDist = (backXZ - playerXZ).sqrMagnitude;

                if (frontSqrDist < backSqrDist) // 외부에서 열었을 때만
                    SubmarineInGameManager.instance.AlertOn(AlertArea.MachinerySpace); // 기계실 문 경보 발생
            }
        }

        _occlusionPortal.open = true;

        if (isRotate)
        {
            // 문 열기 소리 재생
            if (_audioSource != null && doorOpenSound != null)
                _audioSource.PlayOneShot(doorOpenSound);

            _doorTween = _doorAxis.DOLocalRotate(new Vector3(0, angle, 0), _openDuration)
            .SetEase(Ease.InOutQuad)
            .OnComplete(() =>
            {
                isOpened = true;
                _isMoving = false;
                _doorTween = null;
                OnDoorOpenStateChanged?.Invoke();
            });
        }
        else
        {
            isOpened = true;
            _isMoving = false;
            _doorTween = null;
            OnDoorOpenStateChanged?.Invoke();
        }
    }

    public void CloseDoor()
    {
        // 1. 이미 실행 중인 트윈이 있다면 즉시 종료
        if (_doorTween != null && _doorTween.IsActive())
        {
            _doorTween.Kill();
        }

        _isMoving = true;

        // 문 닫기 소리 재생
        if (_audioSource != null && doorCloseSound != null)
            _audioSource.PlayOneShot(doorCloseSound);

        _doorTween = _doorAxis.DOLocalRotate(Vector3.zero, _openDuration)
            .SetEase(Ease.InOutQuad)
            .OnComplete(() =>
            {
                isOpened = false;
                _isMoving = false;
                _doorTween = null;

                // 탈출실 문을 닫은 경우
                if (gameObject.CompareTag("EscapeRoomDoor"))
                {
                    // 내부 괴물의 현재 위치 가져오기
                    Vector3 innerMonsterPos = SubmarineInGameManager.instance.innerMonsterTransform.position;

                    // 내부 괴물과 frontPoint 사이의 거리 vs backPoint 사이의 거리 비교
                    float distToFront = Vector3.Distance(innerMonsterPos, frontPos);
                    float distToBack = Vector3.Distance(innerMonsterPos, backPos);

                    Debug.Log(GetTargetAngleBasedOnPlayer());

                    // 문을 닫았는데 플레이어가 탈출실 안쪽으로 들어온 경우(문 앞과 가까운 경우 = 탈출실 안쪽에 있는 경우)
                    if (GetTargetAngleBasedOnPlayer() == -90f)
                    {
                        Debug.Log(distToBack + " / " + distToFront);
                        if (distToFront < 5f && distToFront < distToBack) // 괴물이 같이 탈출실 안에 있는 경우 -> 즉사 
                        {
                            GameManager.instance.GameOver(EEndingType.MonsterDeath); // 괴물에게 죽음
                            return;
                        }
                        // else // 괴물 없이 혼자 무사히 탈출실에 들어와 문을 닫은 경우
                        // {
                        //     GameManager.instance.GameClear(); // 탈출 성공
                        //     return;
                        // }
                    }
                }

                OnDoorOpenStateChanged?.Invoke();
                OnDoorClosed?.Invoke(this);
                _occlusionPortal.open = false;
            });
    }

    /// <summary>
    /// 문 열린 여부 설정 (초기화할 때 사용, 열리거나 닫히는 모션 없이 즉시 설정)
    /// </summary>
    /// <param name="isOpen">열린 여부</param>
    public void SetDoorOpenState(bool isOpen)
    {
        if (_occlusionPortal == null)
            return;

        isOpened = isOpen;
        _occlusionPortal.open = isOpen;
        _doorAxis.localRotation = Quaternion.identity;

        OnDoorOpenStateChanged?.Invoke();
        if (!isOpened)
            OnDoorClosed?.Invoke(this);
    }

    #region Save & Load
    /// <summary>
    /// 현재 문 상태를 저장 데이터로 반환
    /// </summary>
    public DoorSaveData GetSaveData()
    {
        return new DoorSaveData
        {
            uniqueID = uniqueID,

            isDestroyed = IsDestroyed,
            isOpened = isOpened,
            isLocked = isLocked,
            isAdditionalLocked = isAdditionalLocked,
            isRepairNeed = isRepairNeed,

            localRotation = new SerializableVector3(
                transform.parent.localEulerAngles
            )
        };
    }

    /// <summary>
    /// 저장된 문 상태 즉시 복원
    /// <para> - 애니메이션 및 상호작용 이벤트 실행 X </para>
    /// </summary>
    public void RestoreSaveData(DoorSaveData data)
    {
        if (data == null)
            return;

        if (_doorAxis == null)
            _doorAxis = transform.parent;

        if (_occlusionPortal == null)
            _occlusionPortal = GetComponent<OcclusionPortal>();

        // 기존 문 애니메이션 종료
        if (_doorTween != null)
        {
            _doorTween.Kill(false);
            _doorTween = null;
        }

        _isMoving = false;

        // 문 상태 복원
        isOpened = data.isOpened;
        isLocked = data.isLocked;
        isAdditionalLocked = data.isAdditionalLocked;
        isRepairNeed = data.isRepairNeed;

        // 문 회전값 복원
        _doorAxis.localEulerAngles = data.localRotation.ToVector3();

        // 오클루전 상태 복원
        if (_occlusionPortal != null)
        {
            _occlusionPortal.open = data.isDestroyed || data.isOpened;
        }

        gameObject.SetActive(!data.isDestroyed);
    }
    #endregion
}
