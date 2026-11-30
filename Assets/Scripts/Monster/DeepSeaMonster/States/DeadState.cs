using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;


namespace DeepSeaMonsterStates
{
    public class DeadState : IState<DeepSeaMonsterController>
    {
        public void Enter(DeepSeaMonsterController owner)
        {
            owner.monsterGeo.SetActive(true);
            owner.monsterLight.gameObject.SetActive(false);
            owner.animator.Play("Die"); // 죽는 애니메이션 재생
            AudioManager.Instance.PlayGlobalOneShot(owner.deadSound);

            Sequence seq = DOTween.Sequence().SetLink(owner.gameObject);
            seq.AppendInterval(1f);
            // seq.Append(owner.Rb.DOMoveY(-3f, 3f).SetRelative());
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