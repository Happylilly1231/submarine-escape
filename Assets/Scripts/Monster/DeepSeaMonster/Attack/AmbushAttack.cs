using System.Collections;
using System.Collections.Generic;
using DeepSeaMonsterStates;
using DG.Tweening;
using UnityEngine;

public class AmbushAttack : DeepSeaMonsterAttackBase
{
    public override Vector3 SpawnOffset => new Vector3(0f, 0f, 10f);
    public override Vector3 TargetOffset => new Vector3(0f, 0f, 9.5f);
    public override float MoveSpeed => 15f;
    public override bool CanAttackFromBehind => false;
    public override float DamageAmount => 50f; // 100(즉사)에서 50으로 변경

    public AmbushAttack(DeepSeaMonsterController monster) : base(monster)
    {
    }

    public override void OnSpawned()
    {
        monster.energyGunController.ExitAimMode(); // 연출 전에 조준 중이었을 때를 대비해 조준 종료
        FocusManager.Instance.PushFocusState(GameFocusState.GameTimePauseSequence);
        monster.underwaterCameraController.SnapToFrontImmediate();
        // Camera.main.transform.DORotateQuaternion(monster.PlayerTransform.rotation, 0.2f).SetEase(Ease.OutExpo); // 정면 보기
    }

    public override void OnReachedToTarget()
    {
        monster.animator.SetTrigger("attack5");
        monster.audioSource.PlayOneShot(monster.bigAttackSound);
    }

    public override void OnAnimationAttack()
    {
        // monster.audioSource.volume = 0f;
        // GameManager.instance.GameOver(EEndingType.DeepSeaMonsterDeath);

        Debug.Log("공격 성공 - 대미지");
        monster.DamagePlayer(DamageAmount); // 대미지
        monster.underwaterPlayerMove.ApplyKnockback(); // 넉백 적용
        FocusManager.Instance.PopFocusState();
        monster.ChangeState(new RetreatState());
    }

    public override void OnAttackSuccess()
    {

    }

    public override void OnAttackMiss()
    {

    }

    public override bool UpdateMovement()
    {
        return true;
    }
}
