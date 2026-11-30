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
        private float _rotateSpeed = 10f; // 회전 속도

        public void Enter(DeepSeaMonsterController owner)
        {
            owner.monsterGeo.SetActive(true);

            _retreatTimer = 0f;

            owner.audioSource.DOFade(0.3f, 1.5f).SetLink(owner.gameObject);

            // 기본 퇴각 방향: 현재 바라보는 방향의 반대
            Vector3 defaultDir = -owner.transform.forward;

            if (owner.IsRetreatingByWeakening) // 만약 약화로 인한 후퇴라면
            {
                // 현재 플레이어가 바라보고 있는 방향으로 후퇴 (바라보는 방향으로 플레이어가 쏘거나 공격했으니까)
                _retreatDirection = owner.Rb.position - Camera.main.transform.position;
            }
            else
            {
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

            // 1. 회전 처리 (퇴각 방향 _retreatDirection을 바라보도록 회전)
            if (_retreatDirection != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(_retreatDirection);

                // Slerp로 부드럽게 회전
                Quaternion nextRotation = Quaternion.Slerp(
                    owner.Rb.rotation,
                    targetRotation,
                    _rotateSpeed * Time.fixedDeltaTime
                );

                owner.Rb.MoveRotation(nextRotation);
            }

            // 2. 이동 처리 (퇴각 방향으로 전속력 이동)
            Vector3 targetPos = owner.transform.position + (_retreatDirection * _retreatSpeed * Time.fixedDeltaTime);
            owner.Rb.MovePosition(targetPos);

            // 3. 1.5초 지나면 쿨다운 상태로 전환
            if (_retreatTimer > 1.5f)
            {
                owner.ChangeState(new StealthMoveState());
            }
        }

        public void Update(DeepSeaMonsterController owner)
        {
            // 최종 패턴 예약 중 -> 최종 패턴 즉시 실행
            if (owner.IsFinalPatternPending)
            {
                owner.StartFinalPattern();
                return;
            }
        }

        public void Exit(DeepSeaMonsterController owner)
        {
            owner.IsRetreatingByWeakening = false;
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