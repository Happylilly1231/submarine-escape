using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace DeepSeaMonsterStates
{
    public class RetreatState : IState<DeepSeaMonsterController>
    {
        private Vector3 _retreatDirection;
        private float _retreatTimer;
        private float _retreatSpeed = 30f;
        private float _rotateSpeed = 90f; // 회전 속도

        private float _knockbackDuration = 0.7f;
        private bool _hasTurnedAround;

        public void Enter(DeepSeaMonsterController owner)
        {
            owner.monsterGeo.SetActive(true);

            _retreatTimer = 0f;
            _hasTurnedAround = false;

            // 기본 퇴각 방향: 현재 바라보는 방향의 반대
            Vector3 defaultDir = -owner.transform.forward;
            // _retreatDirection = defaultDir;

            if (owner.IsRetreatingByPlayerAttack)
            {
                owner.animator.SetTrigger("GetHit"); // 맞은 애니메이션 재생
                AudioManager.Instance.PlayGlobalOneShot(owner.weakenSound); // 잘 안 들려서 전역으로 재생

                // 현재 플레이어가 바라보고 있는 방향으로 후퇴 (바라보는 방향으로 플레이어가 쏘거나 공격했으니까)
                _retreatDirection = Camera.main.transform.forward;
            }
            else
            {
                owner.animator.SetTrigger("Swim");

                _retreatDirection = defaultDir;
            }
        }

        public void FixedUpdate(DeepSeaMonsterController owner)
        {
            _retreatTimer += Time.fixedDeltaTime;

            // 1. 이동 처리: 밀리는 구간이든 도망가는 구간이든 항상 퇴각 방향(_retreatDirection)으로 이동
            // (참고: owner.transform.position 대신 owner.Rb.position을 쓰는 것이 물리 동기화에 더 안전합니다)
            Vector3 targetPos = owner.Rb.position + (_retreatDirection * _retreatSpeed * Time.fixedDeltaTime);
            owner.Rb.MovePosition(targetPos);

            // 2. 회전 처리: 넉백 시간이 지난 직후 즉시 뒤를 돌아봄
            if (!_hasTurnedAround && (!owner.IsRetreatingByPlayerAttack || _retreatTimer >= _knockbackDuration))
            {
                if (_retreatDirection != Vector3.zero)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(_retreatDirection);
                    owner.Rb.MoveRotation(targetRotation);
                }

                _hasTurnedAround = true;
            }

            // 3. 1.5초 지나면 쿨다운 상태로 전환
            if (_retreatTimer > 1.5f)
            {
                owner.ChangeState(new StealthMoveState());
            }
        }

        public void Update(DeepSeaMonsterController owner)
        {

        }

        public void Exit(DeepSeaMonsterController owner)
        {
            owner.IsRetreatingByPlayerAttack = false;

            owner.animator.ResetTrigger("Swim");

            // 최종 패턴 예약 중 -> 후퇴 상태 종료 시 최종 패턴 실행
            if (owner.IsFinalPatternPending)
            {
                owner.StartFinalPattern();
                return;
            }
        }
    }
}