using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 자동 이동의 속도 · 기다리는 초를 한 곳에 모은 값 에셋(우편함 18 · F-3-9). 에셋은 <c>Assets/Resources/동선값.asset</c> 하나다.
/// 이름 규칙: 씬번호_누구_무엇 (예: S02_세라_걸음_속도). 인스펙터에서 숫자만 고치면 다음 실행부터 반영된다.
///
/// 코드는 <see cref="Get"/> 으로 이름을 찾는다. 에셋이나 이름이 없으면 코드 · 씬에 원래 있던 값을 그대로 쓴다(전과 같은 동작).
/// 값은 전부 초안값이다. 어느 값을 누가 쓰는지는 우편함 동선표.md 에 있다.
/// </summary>
[CreateAssetMenu(fileName = "동선값", menuName = "무채색 낙원/동선값")]
public class MoveValues : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        [Tooltip("씬번호_누구_무엇")] public string 이름 = "";
        public float 값;
        [Tooltip("메모 — 단위 · 쓰는 곳. 동작에는 쓰지 않는다.")] public string 설명 = "";
    }

    public const string ResourcePath = "동선값";

    public List<Entry> 값목록 = new List<Entry>();

    static MoveValues _instance;
    static bool _loaded;
    Dictionary<string, float> _map;

    static MoveValues Instance
    {
        get
        {
            if (!_loaded)
            {
                _instance = Resources.Load<MoveValues>(ResourcePath);
                _loaded = true;
            }
            return _instance;
        }
    }

    void OnValidate() { _map = null; }   // 인스펙터에서 고치면 다시 읽는다(에디터)

    /// <summary>이름 붙은 값. 에셋이나 이름이 없으면 fallback(원래 값).</summary>
    public static float Get(string valueName, float fallback)
    {
        var inst = Instance;
        if (inst == null) return fallback;
        if (inst._map == null)
        {
            inst._map = new Dictionary<string, float>();
            foreach (var e in inst.값목록)
                if (e != null && !string.IsNullOrEmpty(e.이름)) inst._map[e.이름] = e.값;
        }
        return inst._map.TryGetValue(valueName, out float v) ? v : fallback;
    }

    /// <summary>시험 · 개발용 — 다음 Get 에서 에셋을 다시 읽는다.</summary>
    public static void Reload() { _loaded = false; if (_instance != null) _instance._map = null; }
}
