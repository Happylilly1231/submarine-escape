using System.Collections;
using System.Collections.Generic;
using DeepSeaMonsterStates;
using DG.Tweening;
using UnityEngine;

public class SwallowAttack : DeepSeaMonsterAttackBase
{
    public override Vector3 SpawnOffset => new Vector3(0f, 0f, 10f);
    public override Vector3 TargetOffset => new Vector3(0f, 0f, 9.5f);
    public override float MoveSpeed => 15f;
    public override bool CanAttackFromBehind => false;
    public override float DamageAmount => 100f;

    private Sequence _waitSequence = null;

    private bool _isResolved = false; // 결과 결정되었는지 플래그

    public SwallowAttack(DeepSeaMonsterController monster) : base(monster)
    {
    }

    public override void OnSpawned()
    {
        _isResolved = false;
        // FocusManager.Instance.PushFocusState(GameFocusState.DeepSeaSwallow);
        // Camera.main.transform.DORotateQuaternion(monster.PlayerTransform.rotation, 0.2f).SetEase(Ease.OutExpo).SetUpdate(true); // 정면 보기

        // // 모두 약화 시 -> 입에 약점 2개 랜덤으로 생성 (능력 게임일 때 -> 약점 생성 X)
        // if (!GameManager.instance.IsAbilityActive && monster.IsWeakenFully)
        //     monster.energyGunController.BeginSwallowWeakPoints();
    }

    public override void OnReachedToTarget()
    {
        // monster.animator.SetTrigger("SwallowAttack");
        // monster.audioSource.PlayOneShot(monster.bigAttackSound);
    }

    public override void OnAnimationAttack()
    {
        if (_isResolved) return;

        monster.animator.speed = 0f;
        monster.vignetteImage.gameObject.SetActive(true);
        monster.vignetteImage.rectTransform.localScale = new Vector3(6f, 6f, 1f);
        _waitSequence = DOTween.Sequence().SetUpdate(true);
        _waitSequence.AppendCallback(() =>
        {
            monster.vignetteImage.rectTransform.DOScale(new Vector3(2f, 2f, 1f), 0.7f);
        });
        _waitSequence.AppendInterval(0.1f);
        _waitSequence.AppendCallback(() => monster.animator.speed = 0.1f);
        _waitSequence.AppendInterval(0.3f);
        _waitSequence.AppendCallback(() => monster.animator.speed = 0.3f);
        _waitSequence.AppendInterval(0.3f);
        _waitSequence.OnComplete(() =>
        {
            if (_isResolved) return;
            _isResolved = true;

            monster.audioSource.volume = 0f;
            monster.StartCoroutine(monster.GameOverSequenceCoroutine());
        });
    }

    public override void OnAttackSuccess()
    {

    }

    public override void OnAttackMiss()
    {
        if (_isResolved) return;
        _isResolved = true;

        if (_waitSequence != null)
        {
            _waitSequence?.Kill();
            monster.vignetteImage.rectTransform.DOKill();
            _waitSequence = null;
            monster.vignetteImage.rectTransform.localScale = new Vector3(6f, 6f, 1f);
        }
        monster.vignetteImage.gameObject.SetActive(false);

        monster.animator.speed = 1f;
        float currentTimeScale = Time.timeScale;
        Time.timeScale = 0.05f;
        Time.fixedDeltaTime = 0.02f * Time.timeScale;
        Sequence seq = DOTween.Sequence().SetLink(monster.gameObject).SetUpdate(true);
        seq.AppendInterval(0.1f);
        seq.AppendCallback(() => Time.timeScale = currentTimeScale);
        seq.OnComplete(() =>
        {
            FocusManager.Instance.PopFocusState();
            if (monster.CurrentFinalPatternCount == monster.MaxFinalPatternCount || monster.Hp == 0f)
            {
                monster.ClearFinalPattern(); // 최종 패턴 클리어
            }
            else
            {
                monster.ChangeState(new RetreatState());
            }
        });
    }

    public override bool UpdateMovement()
    {
        return true;
    }
}
