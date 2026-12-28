using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;


namespace DeepSeaMonsterStates
{
    public class HiddenState : IState<DeepSeaMonsterController>
    {
        public void Enter(DeepSeaMonsterController owner)
        {
            owner.monsterGeo.SetActive(true);
            owner.monsterLight.gameObject.SetActive(false);
            owner.animator.Play("Attacked"); // 맞은 애니메이션 재생
            AudioManager.Instance.PlayGlobalOneShot(owner.hideSound);

            // 2. 뒤(-forward) + 아래(-up) 대각선 방향 계산
            Vector3 retreatDir = (-owner.transform.forward + Vector3.down * 0.7f).normalized;
            Quaternion targetRot = Quaternion.LookRotation(retreatDir);
            Vector3 targetPos = owner.Rb.position + (retreatDir * 60f);

            Sequence seq = DOTween.Sequence().SetLink(owner.gameObject);

            // 0.7초 동안 피격 모션 유지
            seq.AppendInterval(0.7f);

            // 0.7초 후: 수영 애니메이션 전환 + 즉시 뒤·밑 대각선 방향 바라보기
            seq.AppendCallback(() =>
            {
                owner.Rb.MoveRotation(targetRot);
            });

            // 바라본 대각선 방향으로 2초 동안 이동
            seq.Append(owner.Rb.DOMove(targetPos, 2f).SetEase(Ease.InSine));

            seq.OnComplete(() =>
            {
                owner.monsterGeo.SetActive(false);
            });
        }

        public void Update(DeepSeaMonsterController owner)
        {

        }

        public void Exit(DeepSeaMonsterController owner)
        {

        }
    }
}