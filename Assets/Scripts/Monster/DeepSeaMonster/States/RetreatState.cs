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

        public void Enter(DeepSeaMonsterController owner)
        {
            owner.monsterGeo.SetActive(true);

            _retreatTimer = 0f;

            // 기본 퇴각 방향: 현재 바라보는 방향의 반대
            Vector3 defaultDir = -owner.transform.forward;
            // _retreatDirection = defaultDir;

            if (owner.IsRetreatingByPlayerAttack)
            {
                owner.animator.SetTrigger("GetHit"); // 맞은 애니메이션 재생
                AudioManager.Instance.PlayGlobalOneShot(owner.weakenSound); // 잘 안 들려서 전역으로 재생

                // 현재 플레이어가 바라보고 있는 방향으로 후퇴 (바라보는 방향으로 플레이어가 쏘거나 공격했으니까)
                // _retreatDirection = owner.underwaterPlayerMove.GetViewHorizontalForward();
                // // _retreatDirection = (owner.Rb.position - Camera.main.transform.position).normalized;
                // _retreatDirection = (owner.Rb.position - Camera.main.transform.position).normalized;
                _retreatDirection = Camera.main.transform.forward;
            }
            else
            {
                owner.animator.SetTrigger("Swim");

                _retreatDirection = defaultDir;
            }

            // // 2. 뒤쪽 지형 검사
            // if (Physics.Raycast(owner.transform.position, defaultDir, 8.0f, owner.obstacleLayerMask))
            // {
            //     _retreatDirection = GetFreeRetreatDirection(owner);
            // }
            // else
            // {
            //     _retreatDirection = defaultDir;
            // }
        }

        public void FixedUpdate(DeepSeaMonsterController owner)
        {
            _retreatTimer += Time.fixedDeltaTime;

            // 1. 이동 처리: 밀리는 구간이든 도망가는 구간이든 항상 퇴각 방향(_retreatDirection)으로 이동
            // (참고: owner.transform.position 대신 owner.Rb.position을 쓰는 것이 물리 동기화에 더 안전합니다)
            Vector3 targetPos = owner.Rb.position + (_retreatDirection * _retreatSpeed * Time.fixedDeltaTime);
            owner.Rb.MovePosition(targetPos);

            // 2. 회전 처리: 넉백 시간이 지난 후에만 뒤를 돌아봄!
            if (!owner.IsRetreatingByPlayerAttack || _retreatTimer >= _knockbackDuration)
            {

                if (_retreatDirection != Vector3.zero)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(_retreatDirection);

                    Quaternion nextRotation = Quaternion.Slerp(
                        owner.Rb.rotation,
                        targetRotation,
                        _rotateSpeed * Time.fixedDeltaTime
                    );

                    owner.Rb.MoveRotation(nextRotation);
                }
            }
            // else if (owner.IsRetreatingByWeakening)
            // {
            //     // (선택사항) 약화 후퇴일 때 넉백 중에는 확실히 플레이어를 노려보게 고정하고 싶다면 추가
            //     Vector3 dirToPlayer = (owner.PlayerTransform.position - owner.Rb.position).normalized;
            //     if (dirToPlayer != Vector3.zero)
            //     {
            //         owner.Rb.MoveRotation(Quaternion.Slerp(owner.Rb.rotation, Quaternion.LookRotation(dirToPlayer), 15f * Time.fixedDeltaTime));
            //     }
            // }

            // 3. 1.5초 지나면 쿨다운 상태로 전환
            if (_retreatTimer > 1.5f)
            {
                owner.ChangeState(new StealthMoveState());
            }
        }

        public void Update(DeepSeaMonsterController owner)
        {
            // // 최종 패턴 예약 중 -> 최종 패턴 즉시 실행
            // if (owner.IsFinalPatternPending)
            // {
            //     owner.StartFinalPattern();
            //     return;
            // }
        }

        public void Exit(DeepSeaMonsterController owner)
        {
            // 최종 패턴 예약 중 -> 후퇴 상태 종료 시 최종 패턴 실행
            if (owner.IsFinalPatternPending)
            {
                owner.StartFinalPattern();
                return;
            }

            owner.IsRetreatingByPlayerAttack = false;

            owner.animator.ResetTrigger("Swim");
        }

        private Vector3 GetFreeRetreatDirection(DeepSeaMonsterController monster)
        {
            Vector3[] checkDirections = { Vector3.up, monster.transform.right, -monster.transform.right };

            foreach (var dir in checkDirections)
            {
                if (!Physics.Raycast(monster.transform.position, dir, 8.0f, monster.obstacleLayerMask))
                {
                    return dir;
                }
            }

            return Vector3.up;
        }
    }
}