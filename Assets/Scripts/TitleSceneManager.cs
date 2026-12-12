using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TitleSceneManager : MonoBehaviour
{
    [SerializeField] private AudioClip bgmSound;

    private void Start()
    {
        AudioManager.Instance.PlayBGM(bgmSound);
    }

    private void OnDisable()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.StopBGM();
    }
}
