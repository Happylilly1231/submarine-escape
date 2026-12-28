using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace DeepSeaMonsterStates
{
    public class StealthMoveState : IState<DeepSeaMonsterController>
    {
        private float _currentAngle;
        private float _angularSpeed = 0.5f; // 초당 회전 각도(라디안)
        private float _minRadius = 14f;
        private float _radiusVariation = 3f;
        private float _moveFollowSpeed = 8f;
        private int _direction = 1;         // 1: 시계, -1: 반시계
        private float _dirChangeTimer;
        private float _cooldownTimer;

        // 발광 연출
        private float _pulseTimer;
        private float _pulseSpeed = 2.2f;        // 빛이 일렁이는 속도
        private float _minLightIntensity = 0.1f; // 가장 어두울 때 밝기 (거의 꺼진 듯 희미함)
        private float _maxLightIntensity = 1.2f; // 가장 밝을 때 밝기 (은은한 발광)
        private float _originalLightIntensity;   // 은신 종료 후 복구할 원래 밝기

        private Coroutine _waitCoroutine = null;

        private DeepSeaMonsterController _monster;

        public void Enter(DeepSeaMonsterController owner)
        {
            _monster = owner;
            owner.monsterGeo.SetActive(false);
            owner.animator.SetTrigger("Swim");

            // 발광 라이트는 켜두고 원래 밝기 저장
            if (owner.monsterLight != null)
            {
                _originalLightIntensity = owner.monsterLight.intensity;
                owner.monsterLight.enabled = true;
                owner.monsterLight.intensity = _minLightIntensity;
            }

            if (owner.IsExecutingFinalPattern)
            {
                owner.monsterLight.enabled = false;
            }

            Vector3 dirToMonster = owner.Rb.position - owner.underwaterPlayerMove.BasePosition;
            _currentAngle = Mathf.Atan2(dirToMonster.z, dirToMonster.x);
            // _currentAngle = Random.Range(0f, Mathf.PI * 2f);

            _direction = UnityEngine.Random.value > 0.5f ? 1 : -1;
            _dirChangeTimer = UnityEngine.Random.Range(1.5f, 3.0f);
            _cooldownTimer = 0f;

            // 이동 소리 재생
            owner.audioSource.clip = owner.moveSound;
            owner.audioSource.Play();
        }

        public void Update(DeepSeaMonsterController owner)
        {
            // 최종 패턴 예약 중 -> 최종 패턴 즉시 실행
            if (owner.IsFinalPatternPending)
            {
                owner.StartFinalPattern();
                return;
            }

            if (!owner.IsExecutingFinalPattern)
                UpdateStealthLight(owner);

            if (owner.IsWaitingForPlayerAtCenter) return;

            _dirChangeTimer -= Time.deltaTime;
            if (_dirChangeTimer <= 0f)
            {
                _direction *= -1;
                _dirChangeTimer = UnityEngine.Random.Range(1.5f, 3.0f);
            }

            _cooldownTimer += Time.deltaTime;
            if (_cooldownTimer >= owner.AttackCoolDown)
            {
                if (owner.CheckPlayerAtCenter())
                {
                    DecideNextState();
                    return;
                }
                else
                {
                    _waitCoroutine = owner.StartCoroutine(owner.WaitPlayerAtCenterRoutine(DecideNextState));
                }
            }
        }

        public void FixedUpdate(DeepSeaMonsterController owner)
        {
            _currentAngle += _angularSpeed * _direction * Time.fixedDeltaTime;

            float dynamicRadius = (_minRadius + _radiusVariation) + Mathf.Sin(Time.fixedTime * 1f) * _radiusVariation;

            Vector3 offset = new Vector3(
                Mathf.Cos(_currentAngle) * dynamicRadius,
                Mathf.Sin(_currentAngle * 0.5f) * 2f,
                Mathf.Sin(_currentAngle) * dynamicRadius
            );

            Vector3 targetPos = owner.underwaterPlayerMove.BasePosition + offset;

            // 1. 이동 전 현재 위치 저장
            Vector3 currentPos = owner.Rb.position;
            Vector3 nextPos = Vector3.MoveTowards(currentPos, targetPos, _moveFollowSpeed * Time.fixedDeltaTime);

            // // 2. 진행 방향(유영 방향)으로 부드럽게 회전 추가!
            // Vector3 moveDir = nextPos - currentPos;
            // if (moveDir.sqrMagnitude > 0.0001f)
            // {
            //     Quaternion targetRot = Quaternion.LookRotation(moveDir.normalized);
            //     owner.Rb.MoveRotation(Quaternion.Slerp(owner.Rb.rotation, targetRot, 5f * Time.fixedDeltaTime));
            // }

            // 2. 외형이 안 보이므로 항상 플레이어 방향을 바라보도록 회전
            Vector3 toPlayerDir = owner.underwaterPlayerMove.BasePosition - nextPos;
            toPlayerDir.y = 0f; // 위아래로 과하게 꺾이는 게 싫다면 유지, 입체적으로 보게 하려면 제거

            if (toPlayerDir.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(toPlayerDir.normalized);
                owner.Rb.MoveRotation(Quaternion.Slerp(owner.Rb.rotation, targetRot, 8f * Time.fixedDeltaTime));
            }

            // 3. 위치 이동
            owner.Rb.MovePosition(nextPos);
        }

        public void Exit(DeepSeaMonsterController owner)
        {
            if (_waitCoroutine != null)
            {
                owner.StopCoroutine(_waitCoroutine);
                _waitCoroutine = null;
            }

            // 은신 종료 시 원래 빛 밝기로 복구
            if (owner.monsterLight != null)
            {
                owner.monsterLight.intensity = _originalLightIntensity;

                if (owner.IsExecutingFinalPattern)
                    owner.monsterLight.enabled = true;
            }

            owner.audioSource.Stop(); // 이동 소리 정지

            owner.animator.ResetTrigger("Swim");
        }

        /// <summary>
        /// 심해 발광 기관처럼 빛이 서서히 약해졌다가 희미하게 켜지는 연출
        /// </summary>
        private void UpdateStealthLight(DeepSeaMonsterController owner)
        {
            if (owner.monsterLight == null) return;

            _pulseTimer += Time.deltaTime * _pulseSpeed;
            // 0 ~ 1 사이를 부드럽게 왕복 (Sin 파형 보정)
            float t = (Mathf.Sin(_pulseTimer) + 1f) * 0.5f;
            owner.monsterLight.intensity = Mathf.Lerp(_minLightIntensity, _maxLightIntensity, t);
        }

        /// <summary>
        /// 다음 패턴 결정
        /// </summary>
        private void DecideNextState()
        {
            // 최종 패턴의 경우 -> 첫번째, 마지막은 삼키기 상태로 전환 / 나머지는 공격 상태로 전환
            if (_monster.IsExecutingFinalPattern)
            {
                _monster.CurrentFinalPatternCount++; // 현재 공격 카운트 1 증가
                if (_monster.CurrentFinalPatternCount == 1 || _monster.CurrentFinalPatternCount == _monster.MaxFinalPatternCount)
                    _monster.ChangeState(new SwallowState());
                else
                    _monster.ChangeState(new AttackState());
                return;
            }

            // 기습 공격은 직전에 나왔으면 하지 않음
            if (_monster.isLastAmbushReady)
            {
                _monster.isLastAmbushReady = false;
                _monster.ChangeState(new AttackState());
            }
            else
            {
                bool isAmbushReady = UnityEngine.Random.value <= 0.3f; // 기습 공격 가능하면 0.3 확률로 결정됨
                if (isAmbushReady)
                {
                    _monster.isLastAmbushReady = true;
                    _monster.ChangeState(new AmbushReadyState());
                }
                else
                {
                    _monster.isLastAmbushReady = false;
                    _monster.ChangeState(new AttackState());
                }
            }
        }
    }
}