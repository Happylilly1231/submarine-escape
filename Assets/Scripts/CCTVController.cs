using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

public class CCTVController : PuzzleController
{
    protected override bool IsHoverRequired => false;
    protected override bool IsMouseRequiredAtFirst => true;

    [Header("비디오 플레이어")]
    public VideoPlayer[] videoPlayers = new VideoPlayer[4];
    public RenderTexture[] videoScreens = new RenderTexture[4];

    [SerializeField] private GameObject interactUI;

    [SerializeField] private AudioSource noiseAudioSource;

    // // 영상이 한 번이라도 끝까지 재생되었는지 플래그
    // private bool isVideoFinished = false;

    private bool isPuzzleActive = false;

    public override void Start()
    {
        base.Start();

        ClearAllRenderTextures(); // 씬 시작 및 재시작 시 이전 잔상 완벽 제거
        PreLoadVideos();
    }

    private void OnDestroy()
    {
        // 이벤트 구독 해제 (메모리 누수 방지)
        if (videoPlayers.Length > 0 && videoPlayers[0] != null)
        {
            videoPlayers[0].loopPointReached -= OnVideosFinished;
        }
    }

    /// <summary>
    /// 4개의 CCTV RenderTexture를 검은색으로 초기화
    /// </summary>
    private void ClearAllRenderTextures()
    {
        RenderTexture currentRT = RenderTexture.active;
        foreach (var rt in videoScreens)
        {
            if (rt != null)
            {
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.black);
            }
        }
        RenderTexture.active = currentRT;
    }

    /// <summary>
    /// 4개의 CCTV 영상을 미리 로딩하는 함수
    /// </summary>
    private void PreLoadVideos()
    {
        // foreach (var player in videoPlayers)
        // {
        //     if (player != null)
        //     {
        //         player.playOnAwake = false; // 자동 재생 방지
        //         player.time = 0; // 시작 시간 초기화
        //         player.Prepare(); // 비디오 준비(로딩)
        //     }
        // }

        for (int i = 0; i < videoPlayers.Length; i++)
        {
            var player = videoPlayers[i];
            if (player != null)
            {
                player.playOnAwake = false;
                player.isLooping = false; // 개별 루프를 끄고 코드로 4개를 동시에 재시작
                player.time = 0;
                player.Prepare();
            }
        }

        // 0번 메인 플레이어가 끝나는 시점에 4개를 동시에 다시 재생하도록 이벤트 등록
        if (videoPlayers.Length > 0 && videoPlayers[0] != null)
        {
            videoPlayers[0].loopPointReached -= OnVideosFinished;
            videoPlayers[0].loopPointReached += OnVideosFinished;
        }

        if (noiseAudioSource != null)
        {
            noiseAudioSource.playOnAwake = false;
            noiseAudioSource.loop = true;
            noiseAudioSource.Stop();
        }

        Debug.Log("4개의 cctv 영상을 미리 로딩");
    }

    /// <summary>
    /// 영상 1사이클이 끝났을 때 호출되어 4개 화면을 싱크 맞춰 재시작
    /// </summary>
    private void OnVideosFinished(VideoPlayer source)
    {
        if (!isPuzzleActive) return;

        foreach (var player in videoPlayers)
        {
            if (player != null)
            {
                player.time = 0;
                player.Play();
            }
        }

        // 노이즈 오디오도 끊김 없이 계속 재생 유지 (혹시 멈췄다면 재생)
        if (noiseAudioSource != null && !noiseAudioSource.isPlaying)
        {
            noiseAudioSource.Play();
        }
    }

    #region 퍼즐 시작/종료
    public override void ActivatePuzzle()
    {
        interactUI.SetActive(false);

        base.ActivatePuzzle();
    }

    public override void StartPuzzle()
    {
        base.StartPuzzle();

        isPuzzleActive = true;

        // 4개의 CCTV 영상 동시 재생
        foreach (var player in videoPlayers)
        {
            if (player != null)
            {
                player.Play();
            }
        }

        // 노이즈 오디오 재생
        if (noiseAudioSource != null)
        {
            noiseAudioSource.Play();
        }
    }

    public override void ExitPuzzle()
    {
        base.ExitPuzzle();

        isPuzzleActive = false;

        interactUI.SetActive(true);

        // 4개의 CCTV 영상 동시 정지
        foreach (var player in videoPlayers)
        {
            if (player != null && player.isPlaying)
            {
                player.Pause();
            }
        }

        // 노이즈 오디오 일시정지 (다시 들어오면 이어서 재생)
        if (noiseAudioSource != null)
        {
            noiseAudioSource.Pause();
        }
    }
    #endregion
}
