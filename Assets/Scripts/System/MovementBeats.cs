/// <summary>
/// 인물 움직임 1차(우편함 17번)의 초안값 — 한 곳에 모은다.
/// 값은 전부 초안이다. 정본(D · F)이 수치를 정하면 여기만 고친다.
/// </summary>
public static class MovementBeats
{
    // ── S#02 루가 침대로 돌아가는 때 (D-S#02 「문 손잡이가 천천히 돌아간다. 루는 자리에 눕는다.」) ──
    /// <summary>손잡이 소리와 루의 첫 걸음 사이(초). 0 = 같은 프레임.</summary>
    public const float S02KnobToLuStepSeconds = 0f;

    // ── 세라 컷씬 걸음 (집 컷씬 · 배드 엔딩 공통 — 세라는 어느 장면에서도 서두르지 않는다) ──
    /// <summary>세라 컷씬 걸음(유닛/초). 집 컷씬의 씬 값(NightSequenceManager · KitchenTriggerCutscene 1.2)과 같다.</summary>
    public const float SeraCutsceneWalkSpeed = 1.2f;

    // ── S#17D 쿠루가 앞장선다 (D 905 「뒤를 돌아 앞장선다」) ──
    /// <summary>쿠루 앞장 걸음(유닛/초).</summary>
    public const float KuruLeadSpeed = 2.0f;
    /// <summary>루보다 진행 방향으로 몇 타일 앞에서 멈추는가.</summary>
    public const float KuruLeadStopTiles = 3f;
    /// <summary>루가 이 거리(타일) 안으로 오면 평소 따라오기로 돌아간다.</summary>
    public const float KuruLeadRejoinTiles = 1f;
    /// <summary>쿠루가 루 바로 뒤(같은 줄)에 있을 때 루를 뚫지 않도록 옆으로 비키는 거리(타일).</summary>
    public const float KuruLeadSidestepTiles = 0.75f;
    /// <summary>쿠루가 걷다 막혔을 때 대사가 영영 멈추지 않게 하는 상한(초).</summary>
    public const float KuruLeadTimeoutSeconds = 8f;
    /// <summary>안전장치 — 멈춰 기다리는 쿠루에게 루가 이 시간(조작 가능한 시간만 센다) 안에 오지 않으면 따라오기로 돌아간다. 명령에 없는 값.</summary>
    public const float KuruLeadWaitTimeoutSeconds = 8f;

    // ── S#19D 쿠루가 먼저 나간다 (D 1017 「쿠루가 루보다 먼저 화면 밖으로 걸어 나가고 루가 뒤따르게」) ──
    /// <summary>쿠루가 화면 밖으로 걸어 나가는 걸음(유닛/초).</summary>
    public const float KuruExitSpeed = 2.0f;
    /// <summary>쿠루가 화면 밖으로 나간 프레임에 루가 걷기 시작하는 걸음(유닛/초) — 루 평소 걸음.</summary>
    public const float LuFollowSpeed = 2.25f;
    /// <summary>루가 뒤따라 걷는 거리(타일). 걸음이 끝나면 루의 대사 「네, 가요」.</summary>
    public const float LuFollowTiles = 1.5f;
    /// <summary>쿠루가 화면 밖으로 나가기까지의 상한(초). 넘으면 그 자리에 세우고 루를 걷게 한다.</summary>
    public const float KuruExitTimeoutSeconds = 10f;
}
