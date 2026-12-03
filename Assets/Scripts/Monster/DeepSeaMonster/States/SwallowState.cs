using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;


namespace DeepSeaMonsterStates
{
    public class SwallowState : IState<DeepSeaMonsterController>
    {
        private Vector3 _spawnOffset = new Vector3(0f, 0f, 12f);
        private DeepSeaMonsterController _monster;
        private Sequence _spawnSequence;

        public void Enter(DeepSeaMonsterController owner)
        {
            _monster = owner;
            owner.monsterGeo.SetActive(false); // 괴물 외형 비활성화
            owner.currentPattern = new SwallowAttack(owner); // 현재 공격을 삼키기 공격으로 설정
            owner.currentPattern.OnSpawned(); // 삼키기 공격의 초기화 로직 실행

            PlaySwallowAttackSequence();
        }

        public void Update(DeepSeaMonsterController owner)
        {

        }

        public void FixedUpdate(DeepSeaMonsterController owner)
        {

        }

        public void Exit(DeepSeaMonsterController owner)
        {
            owner.currentPattern = null;
            _spawnSequence?.Kill();
        }

        /// <summary>
        /// 모두 약화 성공 시 삼키기 공격 연출
        /// </summary>
        private void PlaySwallowAttackSequence()
        {
            // float approachDuration = GameManager.instance.IsAbilityActive ? 0.5f : 2.6f;

            // 게임 시간 정지 연출 포커스 (입력 불가)
            FocusManager.Instance.PushFocusState(GameFocusState.GameTimePauseSequence);

            // // 큰 공격 소리 재생
            // _monster.audioSource.PlayOneShot(_monster.bigAttackSound);

            // 연출 시작
            _spawnSequence = DOTween.Sequence().SetLink(_monster.gameObject);

            // 카메라 정면 보기 (뒤돌기 상태였으면 종료)
            _spawnSequence.AppendCallback(() =>
            {
                // _monster.underwaterCameraController.ResetToFrontView(true);
                _monster.underwaterCameraController.SnapToFrontImmediate();
                Debug.Log("???: " + Camera.main.transform.position);
            });
            _spawnSequence.AppendInterval(0.5f); // 정면 보는 회전 시간. 정면 이미 보고 있었으면 조금 기다림

            // 모두 약화되었고, 능력 사용 게임이 아닐 때만 -> 에너지 건 확인
            if (_monster.IsWeakenFully && !GameManager.instance.IsAbilityActive)
            {
                _spawnSequence.AppendCallback(() =>
                {
                    DeepSeaInventoryManager.Instance.UnselectSlot(); // 슬롯 선택 해제 (이미 들고 있는 경우 대비)
                });
                _spawnSequence.AppendInterval(0.1f);

                // 에너지 건 들고 현재 게이지 완충된 거 확인 (이후 자동으로 내려놓음)
                _spawnSequence.AppendCallback(() =>
                {
                    // 에너지 건 들기
                    DeepSeaInventoryManager.Instance.SelectSlot(0); // 1번째 아이템인 에너지 건 슬롯 선택 (EquipItem)
                    _monster.energyGunController.CheckCurrentGauge(); // 현재 완충된 게이지 확인
                });
                _spawnSequence.AppendInterval(0.3f); // 딱 들었을 때
                _spawnSequence.AppendCallback(() =>
                {
                    // 에너지 건 삼키기 상태일 때의 빠른 충전 상태로 전환, 약점 2개 생성 (괴물 입 벌릴 때 드러남)
                    // -> 딱 들면 바로 0부터 완전히 빠르게 채워지는 걸 볼 수 있음
                    _monster.energyGunController.BeginSwallowMode();
                });
                _spawnSequence.AppendInterval(1.8f); // 게이지 확인 후 내려놓을 때까지 기다림
            }
            // else
            // {
            //     _spawnSequence.AppendInterval(approachDuration);
            // }

            // 괴물 스폰
            _spawnSequence.AppendCallback(() =>
            {
                // 괴물 외형 활성화
                _monster.monsterGeo.SetActive(true);

                // 스폰 위치에 스폰 (카메라 기준)
                Vector3 spawnPos = Camera.main.transform.TransformPoint(_spawnOffset);
                _monster.transform.position = spawnPos;
                _monster.Rb.MovePosition(spawnPos);

                // 카메라를 바라보는 방향으로 회전 적용
                Vector3 dirToPlayer = Camera.main.transform.position - spawnPos; // 스폰 위치에서 카메라를 향하는 방향 벡터 계산
                if (dirToPlayer.sqrMagnitude > 0.001f)
                {
                    Quaternion lookRot = Quaternion.LookRotation(dirToPlayer);
                    _monster.transform.rotation = lookRot;
                    _monster.Rb.MoveRotation(lookRot);
                }

                Debug.Log("???: " + Camera.main.transform.position + " / " + _monster.transform.position.y);
                _monster.Rb.DOMove(Camera.main.transform.TransformPoint(new Vector3(0f, 0f, 10f)), 0.5f).SetEase(Ease.InCubic);
            });
            _spawnSequence.AppendInterval(0.5f);

            // 약화 전부 완료했을 때 -> 본격적인 삼키기(느리게) 시작, 반격 가능 / 약화 미완료 시 -> 그대로 죽고 게임 오버
            _spawnSequence.OnComplete(() =>
            {
                if (_monster.IsWeakenFully)
                {
                    FocusManager.Instance.PopFocusState(); // 게임 시간 정지 연출 포커스 해제
                    FocusManager.Instance.PushFocusState(GameFocusState.DeepSeaSwallow); // 삼키기 포커스

                    if (!GameManager.instance.IsAbilityActive)
                        _monster.energyGunController.IsMouseOpen = true; // 입 이제 열린 걸로 설정
                }
                else
                {
                    // UI 끄기
                    DeepSeaUIManager.Instance?.gameObject.SetActive(false); // 헬멧 UI 끄기
                    if (GameManager.instance.IsAbilityActive) // 능력 게임일 때 -> 스탯 UI, 능력 UI 끄기
                    {
                        DeepSeaUIManager.Instance.StatUI.SetActive(false); // 스탯 UI 끄기
                        PlayerManager.Instance.playerAbility.abilityUI.SetShowAbilityUI(false); // 능력 UI 끄기
                    }
                }

                Debug.Log("!!!: " + Camera.main.transform.position + " / " + _monster.transform.position.y);

                // 애니메이션 재생
                _monster.animator.SetTrigger("SwallowAttack");
                // if (GameManager.instance.IsAbilityActive)
                //     _monster.animator.speed = 0.7f;
                // else
                _monster.animator.speed = 1f;
            });
        }
    }
}