#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;

/// <summary>장면 다시 보기(<see cref="SceneReplay"/>)의 코루틴을 씬이 바뀌어도 돌리는 빈 오브젝트. 개발 전용.</summary>
public class SceneReplayRunner : MonoBehaviour
{
    static SceneReplayRunner _instance;

    public static void Run(IEnumerator routine)
    {
        if (_instance == null)
        {
            var go = new GameObject("SceneReplay [Dev]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SceneReplayRunner>();
        }
        _instance.StartCoroutine(routine);
    }
}
#endif
