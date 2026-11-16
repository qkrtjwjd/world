using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yarn.Unity;

/// <summary>
/// 원격 플레이 장치(에디터 전용). 요청 파일을 읽어 Play 모드를 몰고 결과 · 화면을 파일로 남긴다.
/// 사용자의 키보드 · 마우스를 쓰지 않는다 — KeyInput 주입 · 반사(reflection)만 쓴다.
/// 요청 파일이 없으면 아무것도 하지 않는다. 사용법 = Claude outputs/우편함/플레이/사용법.md
/// </summary>
[InitializeOnLoad]
public static class RemotePlay
{
    static readonly string Root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Claude outputs", "우편함", "플레이"));
    static string ReqPath => Path.Combine(Root, "요청.txt");
    static string ResPath => Path.Combine(Root, "결과.txt");
    static string StatePath => Path.Combine(Root, ".진행");
    static string LogPath => Path.Combine(Root, ".로그");

    // ── 지속 상태(도메인 리로드를 넘긴다) ──────────────
    static int _doneNo = -1, _curNo = -1, _idx;
    static bool _session;          // 장치가 재생을 시작했다
    static List<string> _cmds;
    static IEnumerator _run;
    static double _cmdStart, _nextPoll, _waitPlayUntil;
    static bool _waitedUser;
    static int _pickOption = -1;

    // ── 이동 주입 ────────────────────────────────
    static Vector2 _move;
    static double _moveUntil;
    static FieldInfo _moveField;

    static RemotePlay()
    {
        LoadState();
        EditorApplication.update += Tick;
        Application.logMessageReceivedThreaded += OnLog;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.ExitingPlayMode) _move = Vector2.zero; };
    }

    static void OnLog(string c, string st, LogType t)
    {
        if (t == LogType.Log) return;
        if (_curNo < 0) return;
        try { File.AppendAllText(LogPath, $"[{t}] {c.Replace('\n', ' ')}\n", Encoding.UTF8); } catch { }
    }

    static void LoadState()
    {
        try
        {
            if (!File.Exists(StatePath)) return;
            var l = File.ReadAllLines(StatePath);
            _doneNo = int.Parse(l[0]); _curNo = int.Parse(l[1]); _idx = int.Parse(l[2]); _session = l[3] == "1";
            _cmdStart = double.Parse(l[4], CultureInfo.InvariantCulture) - 0; // 재시작 뒤 값은 절대 시각
        }
        catch { }
    }

    static double Now => (DateTime.UtcNow - new DateTime(2026, 1, 1)).TotalSeconds;

    static void SaveState()
    {
        Directory.CreateDirectory(Root);
        File.WriteAllLines(StatePath, new[] { _doneNo.ToString(), _curNo.ToString(), _idx.ToString(), _session ? "1" : "0", _cmdStart.ToString(CultureInfo.InvariantCulture) });
    }

    static void Res(string s) => File.AppendAllText(ResPath, s + "\n", Encoding.UTF8);

    // ── 메인 틱 ──────────────────────────────────
    static void Tick()
    {
        ApplyMove();
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

        if (_run != null) { Step(); return; }

        if (_curNo >= 0 && _cmds != null) { NextCommand(); return; }

        if (_curNo >= 0 && _cmds == null)   // 도메인 리로드 뒤 이어 가기
        {
            if (!File.Exists(ReqPath)) { _curNo = -1; SaveState(); return; }
            _cmds = ParseCmds(File.ReadAllLines(ReqPath, Encoding.UTF8));
            return;
        }

        if (EditorApplication.timeSinceStartup < _nextPoll) return;
        _nextPoll = EditorApplication.timeSinceStartup + 0.5;
        Poll();
    }

    static void Poll()
    {
        if (!File.Exists(ReqPath)) return;
        string[] lines;
        try { lines = File.ReadAllLines(ReqPath, Encoding.UTF8); } catch { return; }
        if (lines.Length == 0 || !lines[0].StartsWith("요청:")) return;
        if (!int.TryParse(lines[0].Substring(3).Trim(), out int no) || no == _doneNo) return;

        if (!EditorApplication.isPlaying) AssetDatabase.Refresh();   // 창이 뒤에 있으면 자동 갱신이 안 돈다
        if (EditorApplication.isPlaying && !_session)
        {
            if (!_waitedUser)
            {
                _waitedUser = true;
                File.WriteAllText(ResPath, $"결과: {no}\n사용자 플레이 중 — 대기\n끝\n", Encoding.UTF8);
            }
            return;
        }
        _waitedUser = false;
        _curNo = no; _idx = 0; _cmds = ParseCmds(lines);
        File.WriteAllText(ResPath, $"결과: {no}\n", Encoding.UTF8);
        File.WriteAllText(LogPath, "", Encoding.UTF8);
        SaveState();
    }

    static List<string> ParseCmds(string[] lines) =>
        lines.Skip(1).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();

    static void NextCommand()
    {
        // 재생 시작 뒤 도메인 리로드를 지나 Play 에 들어갈 때까지 기다린다
        if (_session && !EditorApplication.isPlaying && _idx < _cmds.Count && _cmds[_idx] != "재생 시작")
        {
            if (_waitPlayUntil == 0) _waitPlayUntil = EditorApplication.timeSinceStartup + 90;
            if (EditorApplication.timeSinceStartup < _waitPlayUntil) return;
            _waitPlayUntil = 0;
            Fail(_cmds[_idx], "Play 모드에 못 들어갔다(컴파일 오류 · 모달 창 확인)");
            return;
        }
        _waitPlayUntil = 0;
        if (_idx >= _cmds.Count) { Finish(); return; }
        _cmdStart = Now; SaveState();
        _run = Exec(_cmds[_idx]);
    }

    static void Step()
    {
        bool more;
        try { more = _run.MoveNext(); }
        catch (Exception e)
        {
            var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            Fail(_cmds[_idx], inner.Message);
            return;
        }
        if (more) return;
        Res($"[{_cmds[_idx]}] OK {Now - _cmdStart:0.0}초" + (_note != null ? " — " + _note : ""));
        _note = null;
        _run = null; _idx++; SaveState();
    }

    static string _note;

    static void Fail(string cmd, string why)
    {
        Res($"[{cmd}] 실패 {Now - _cmdStart:0.0}초 — {why}");
        _run = null;
        _idx = _cmds.Count;
        try
        {
            if (EditorApplication.isPlaying) { Directory.CreateDirectory(Root); ScreenCapture.CaptureScreenshot(Path.Combine(Root, "실패.png")); Res("화면 실패.png"); }
        }
        catch { }
    }

    static void Finish()
    {
        string log = File.Exists(LogPath) ? File.ReadAllText(LogPath, Encoding.UTF8) : "";
        var counted = log.Split('\n').Where(l => l.Length > 0).GroupBy(l => l).Select(g => g.Count() > 1 ? $"{g.Key} (×{g.Count()})" : g.Key).ToList();
        Res($"콘솔 {counted.Count}종");
        foreach (var l in counted.Take(60)) Res("  " + (l.Length > 300 ? l.Substring(0, 300) : l));
        Res("끝");
        _doneNo = _curNo; _curNo = -1; _cmds = null; SaveState();
    }

    // ── 명령 ─────────────────────────────────────
    static IEnumerator Wait(double seconds)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < until) yield return null;
    }

    static void NeedPlay() { if (!EditorApplication.isPlaying) throw new Exception("재생 중이 아니다"); }

    static IEnumerator Exec(string line)
    {
        var p = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        string c = p[0];
        string two = p.Length > 1 ? c + " " + p[1] : c;

        if (two == "재생 시작")
        {
            if (EditorApplication.isPlaying) { _note = "이미 재생 중"; yield break; }
            var title = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/TitleScene.unity");
            EditorSceneManager.playModeStartScene = title;   // 파일 · 열린 씬은 안 바뀐다
            _session = true;
            Res($"[{line}] 시작");
            _idx++; SaveState();
            // 창에 포커스가 없으면 Play 진입이 다음 입력까지 미뤄질 수 있다 — 플레이어 루프를 깨우며 다시 부른다.
            double giveUp = EditorApplication.timeSinceStartup + 60, again = 0;
            while (EditorApplication.timeSinceStartup < giveUp)    // 도메인 리로드가 이 반복기를 끝낸다
            {
                if (EditorApplication.timeSinceStartup >= again)
                {
                    again = EditorApplication.timeSinceStartup + 3;
                    File.AppendAllText(LogPath, $"[재생 시작 시도] 틱 {EditorApplication.timeSinceStartup:0.0} isPlaying={EditorApplication.isPlaying} 컴파일={EditorApplication.isCompiling}\n", Encoding.UTF8);
                    EditorApplication.EnterPlaymode();
                    UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                }
                EditorApplication.QueuePlayerLoopUpdate();
                yield return null;
            }
            _idx--;
            throw new Exception("Play 모드에 못 들어갔다(컴파일 오류 · 모달 창 확인)");
        }
        if (two == "재생 정지")
        {
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            while (EditorApplication.isPlaying) yield return null;
            EditorSceneManager.playModeStartScene = null;
            _session = false;
            _move = Vector2.zero;
            yield break;
        }
        if (c == "대기") { foreach (var o in WaitSeconds(F(p[1]))) yield return o; yield break; }
        if (c == "화면") { foreach (var o in Shot(p[1])) yield return o; yield break; }

        NeedPlay();
        switch (c)
        {
            case "타이틀":
                if (two == "타이틀 불러오기")
                {
                    int slot = int.Parse(p[3]);
                    var sm = SaveManager.Instance ?? throw new Exception("SaveManager 없음");
                    if (sm.LoadSaveData(slot - 1) == null) throw new Exception($"슬롯 {slot} 저장 없음");
                    sm.LoadGame(slot - 1);
                    foreach (var o in WaitGame()) yield return o;
                }
                else throw new Exception("모르는 명령");
                break;
            case "새":
                UnityEngine.Object.FindAnyObjectByType<MainMenu>().OnClickStart();
                foreach (var w in WaitSeconds(1.0)) yield return w;
                break;
            case "이어하기":
                SaveManager.Instance.LoadSuspend();
                foreach (var o in WaitGame()) yield return o;
                break;
            case "키":
                foreach (var o in Key(p)) yield return o;
                break;
            case "클릭":
                Click(F(p[1]), F(p[2]));
                foreach (var w in WaitSeconds(0.1)) yield return w;
                break;
            case "버튼":
                PressButton(string.Join(" ", p.Skip(1)));
                foreach (var w in WaitSeconds(0.1)) yield return w;
                break;
            case "이동":
                foreach (var o in WalkTo(new Vector2(F(p[1]), F(p[2])), p.Length > 3 ? F(p[3]) : 0.15f)) yield return o;
                break;
            case "순간이동":
                PlayerStats.Instance.transform.position = new Vector2(F(p[1]), F(p[2]));
                Physics2D.SyncTransforms();
                _note = "순간이동 사용";
                break;
            case "대사":
                foreach (var o in DialogueToEnd()) yield return o;
                break;
            case "선택":
                _pickOption = int.Parse(p[1]) - 1;
                if (ActiveOptions().Count > 0) PickOption();
                foreach (var w in WaitSeconds(0.2)) yield return w;
                break;
            case "상태":
                Res(StateText());
                break;
            case "값":
                var q = Tokens(line);
                if (q.Count < 5) throw new Exception("값 오브젝트 컴포넌트 필드 값 — 이름에 공백이 있으면 따옴표");
                SetValue(q[1], q[2], q[3], string.Join(" ", q.Skip(4)));
                break;
            case "공격까지":
                foreach (var o in AttackUntil(F(p[1]))) yield return o;
                break;
            case "공격":
                Attack();
                foreach (var w in WaitSeconds(0.1)) yield return w;
                break;
            case "조건":   // 조건 전투 30 : 턴제 전투가 켜질 때까지 대화를 넘기며 기다린다
                foreach (var o in Until(p[1], p.Length > 2 ? F(p[2]) : 30f)) yield return o;
                break;
            case "추적":
                foreach (var o in Trace(F(p[1]), p.Length > 2 && p[2] == "넘김")) yield return o;
                break;
            case "장면":   // 장면 S17D : 그 컷신부터 바로 시작한다(우편함 18 · SceneReplay — 개발 전용)
                if (p.Length < 2) throw new Exception("장면 번호 — " + string.Join(" · ", SceneReplay.Ids()));
                if (!SceneReplay.Play(p[1])) throw new Exception(SceneReplay.Status);
                {
                    double giveUp = EditorApplication.timeSinceStartup + 60;
                    while (SceneReplay.Busy && EditorApplication.timeSinceStartup < giveUp) yield return null;
                }
                Res($"[{line}] {SceneReplay.Status}");
                break;
            default:
                throw new Exception("모르는 명령");
        }
    }

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    static IEnumerable WaitGame()
    {
        string from = SceneManager.GetActiveScene().name;
        double until = EditorApplication.timeSinceStartup + 30;
        while (EditorApplication.timeSinceStartup < until)
        {
            if (SceneManager.GetActiveScene().name != from && PlayerStats.Instance != null) break;
            yield return null;
        }
        foreach (var o in WaitSeconds(2.0)) yield return o;
    }

    static IEnumerable WaitSeconds(double s) { var w = Wait(s); while (w.MoveNext()) yield return null; }

    // ── 화면 ─────────────────────────────────────
    static IEnumerable Shot(string name)
    {
        Directory.CreateDirectory(Root);
        string path = Path.Combine(Root, name + ".png");
        if (File.Exists(path)) File.Delete(path);
        ShowGameView();
        ScreenCapture.CaptureScreenshot(path);
        EditorApplication.QueuePlayerLoopUpdate();
        double until = EditorApplication.timeSinceStartup + 6;
        while (!File.Exists(path) && EditorApplication.timeSinceStartup < until) { EditorApplication.QueuePlayerLoopUpdate(); yield return null; }
        if (!File.Exists(path)) throw new Exception("화면 파일이 안 생겼다(Game 뷰가 안 그려지는 상태일 수 있다)");
        _note = name + ".png";
    }

    static void ShowGameView()
    {
        var t = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var all = Resources.FindObjectsOfTypeAll(t);
        if (all.Length > 0) t.GetMethod("ShowTab", BindingFlags.Public | BindingFlags.Instance)?.Invoke(all[0], null);
    }

    // ── 입력 ─────────────────────────────────────
    static readonly Dictionary<string, Vector2> Axis = new Dictionary<string, Vector2>
    {
        {"W", Vector2.up}, {"S", Vector2.down}, {"A", Vector2.left}, {"D", Vector2.right},
        {"Up", Vector2.up}, {"Down", Vector2.down}, {"Left", Vector2.left}, {"Right", Vector2.right},
    };

    static IEnumerable Key(string[] p)
    {
        string k = p[1];
        if (Axis.TryGetValue(k, out var dir))
        {
            double seconds = p.Length > 2 ? F(p[2]) : 0.2;
            _move = dir; _moveUntil = EditorApplication.timeSinceStartup + seconds;
            while (EditorApplication.timeSinceStartup < _moveUntil) yield return null;
            _move = Vector2.zero;
            yield break;
        }
        var code = (KeyCode)Enum.Parse(typeof(KeyCode), k, true);
        if (code != KeyCode.Space && code != KeyCode.E)
            _note = $"{k} 는 게임이 KeyInput 으로 읽는 키가 아니면 안 듣는다(E · Space 만 확인됨)";
        int n = p.Length > 2 ? Mathf.Max(1, (int)F(p[2])) : 1;
        for (int i = 0; i < n; i++)
        {
            KeyInput.SimulateKeyDown(code);
            foreach (var o in WaitSeconds(0.2)) yield return o;
        }
    }

    /// <summary>반사로 이동 입력을 넣는다. Update 가 지운 뒤 · 다음 프레임 FixedUpdate 전에 들어간다. 게임 코드는 그대로다.</summary>
    static void ApplyMove()
    {
        if (!EditorApplication.isPlaying || _move == Vector2.zero) return;
        var c = PlayerController();
        if (c == null) return;
        if (Time.timeScale == 0f || IsLocked(c)) return;
        if (_moveField == null) _moveField = typeof(ClearSky.SimplePlayerController).GetField("_moveInput", BindingFlags.NonPublic | BindingFlags.Instance);
        _moveField.SetValue(c, _move);
    }

    static ClearSky.SimplePlayerController PlayerController() =>
        PlayerStats.Instance != null ? PlayerStats.Instance.GetComponent<ClearSky.SimplePlayerController>() : null;

    static bool IsLocked(ClearSky.SimplePlayerController c) =>
        (bool)typeof(ClearSky.SimplePlayerController).GetField("_lockedByCode", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(c);

    static void Click(float x, float y)
    {
        // 좌표: 640×360 · 왼쪽 위 (0,0). 화면 크기에 맞춰 배율을 곱한다.
        var pos = new Vector2(x / 640f * Screen.width, Screen.height - y / 360f * Screen.height);
        if (YarnDialogue.IsRunning)
        {
            if (YarnCommandBridge.TrySelectOptionAt(pos)) return;
            YarnDialogue.Runner.RequestHurryUpLine();
            YarnDialogue.Runner.RequestNextLine();
        }
        var es = EventSystem.current;
        if (es == null) throw new Exception("EventSystem 없음");
        var ped = new PointerEventData(es) { position = pos, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>();
        es.RaycastAll(ped, hits);
        if (hits.Count == 0) { _note = "맞은 UI 없음"; return; }
        var go = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        _note = "맞음 " + hits[0].gameObject.name;
        if (go != null) ExecuteEvents.Execute(go, ped, ExecuteEvents.pointerClickHandler);
    }

    static void PressButton(string name)
    {
        var candidates = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .Where(b => b.isActiveAndEnabled && b.interactable).ToList();
        var hit = candidates.FirstOrDefault(b => Label(b) == name) ?? candidates.FirstOrDefault(b => b.name == name);
        if (hit == null) throw new Exception($"버튼 없음 — 지금 눌리는 버튼: {string.Join(", ", candidates.Select(b => Label(b) ?? b.name))} · 떠 있는 UI: {OpenPanels()}");
        var es = EventSystem.current;
        ExecuteEvents.Execute(hit.gameObject, new PointerEventData(es) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        _note = hit.name;
    }

    /// <summary>켜진 캔버스 바로 아래의 켜진 오브젝트 이름.</summary>
    static string OpenPanels()
    {
        var names = new List<string>();
        foreach (var cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!cv.isRootCanvas || !cv.isActiveAndEnabled) continue;
            foreach (Transform t in cv.transform)
                if (t.gameObject.activeInHierarchy && t.GetComponentInChildren<Graphic>() != null) names.Add($"{cv.name}/{t.name}");
        }
        return names.Count == 0 ? "없음" : string.Join(", ", names.Take(30));
    }

    static string Label(Button b)
    {
        var t = b.GetComponentInChildren<TMP_Text>(true);
        return t != null ? t.text.Trim() : null;
    }

    static void Attack()
    {
        var lu = PlayerStats.Instance;
        var rc = lu.GetComponent<RealityCombatController>();
        var eh = UnityEngine.Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).OrderBy(e => Vector2.Distance(e.transform.position, lu.transform.position)).FirstOrDefault();
        if (rc == null || eh == null) throw new Exception("공격 대상 없음");
        var o = (Vector2)eh.transform.position + Vector2.up * 0.8f;
        var hit = Physics2D.Raycast(o, Vector2.down, 2f, rc.enemyLayer);
        if (hit.collider == null) throw new Exception("적 판정에 안 맞음");
        float before = eh.currentHealth;
        typeof(RealityCombatController).GetMethod("HandleHit", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(rc, new object[] { hit, Vector2.down });
        _note = $"적 체력 {eh.currentHealth:0.#}" + (Mathf.Approximately(before, eh.currentHealth) ? " · 회피(피해 0)" : "");
    }

    static bool HasEnemy() => HackSlashCombatManager.IsActive && UnityEngine.Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).Any(e => e.currentHealth > 0f);

    /// <summary>전투가 끝나거나 적이 없어질 때까지 공격 간격(0.3초)마다 때린다. 판정만 넣는다 — 조준은 없다.</summary>
    static IEnumerable AttackUntil(float seconds)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        int hits = 0, miss = 0;
        while (EditorApplication.timeSinceStartup < until)
        {
            if (!HasEnemy()) { _note = $"{hits}회 · 회피 {miss} · 전투 종료"; yield break; }
            Attack();
            hits++;
            if (_note != null && _note.Contains("회피")) miss++;
            foreach (var w in WaitSeconds(0.3)) yield return w;
        }
        _note = $"{hits}회 · 회피 {miss} · {seconds}초 초과";
    }

    // ── 대사 ─────────────────────────────────────
    static List<OptionItem> ActiveOptions() =>
        UnityEngine.Object.FindObjectsByType<OptionItem>(FindObjectsSortMode.None).Where(i => i.isActiveAndEnabled)
            .OrderBy(i => i.transform.GetSiblingIndex()).ToList();

    static void PickOption()
    {
        var it = ActiveOptions();
        if (it.Count == 0) return;
        int i = Mathf.Clamp(_pickOption >= 0 ? _pickOption : 0, 0, it.Count - 1);
        _pickOption = -1;
        var c = new Vector3[4];
        ((RectTransform)it[i].transform).GetWorldCorners(c);
        var cv = it[i].GetComponentInParent<Canvas>().rootCanvas;
        var cam = cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : cv.worldCamera;
        YarnCommandBridge.TrySelectOptionAt(RectTransformUtility.WorldToScreenPoint(cam, (c[0] + c[2]) / 2));
        Res($"  선택지 {i + 1}/{it.Count}: {it[i].GetComponentInChildren<TMP_Text>()?.text}");
    }

    static IEnumerable DialogueToEnd()
    {
        double until = EditorApplication.timeSinceStartup + 180;
        double idle = EditorApplication.timeSinceStartup;
        string lastLine = null;
        while (EditorApplication.timeSinceStartup < until)
        {
            if (YarnDialogue.IsRunning)
            {
                idle = EditorApplication.timeSinceStartup;
                // 넘기기 전에 지금 줄을 적는다 — 결과만 보고 어떤 대사가 나왔는지 알 수 있게.
                string line = CurrentLine();
                if (!string.IsNullOrEmpty(line) && line != lastLine)
                {
                    lastLine = line;
                    var r = YarnDialogue.Runner;
                    Res($"  줄 [{(r != null && r.IsDialogueRunning ? r.Dialogue.CurrentNode : "-")}] {line}");
                }
                if (ActiveOptions().Count > 0) PickOption(); else KeyInput.SimulateKeyDown(KeyCode.Space);
                foreach (var o in WaitSeconds(0.25)) yield return o;
            }
            else
            {
                if (EditorApplication.timeSinceStartup - idle > 0.6) yield break;
                yield return null;
            }
        }
        throw new Exception("대사가 3분 안에 안 끝남");
    }

    static IEnumerable Until(string what, float seconds)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        while (EditorApplication.timeSinceStartup < until)
        {
            if (Check(what)) yield break;
            if (YarnDialogue.IsRunning && ActiveOptions().Count == 0) KeyInput.SimulateKeyDown(KeyCode.Space);
            else if (ActiveOptions().Count > 0) PickOption();
            foreach (var o in WaitSeconds(0.25)) yield return o;
        }
        throw new Exception($"조건 {what} 이 {seconds}초 안에 안 됨");
    }

    static bool Check(string what)
    {
        switch (what)
        {
            case "턴제": return BattleSystem.Instance != null;
            case "내차례":
                var b = BattleSystem.Instance;
                return b != null && b.State == BattleState.PLAYERTURN && !YarnDialogue.IsRunning && b.mainMenuPanel != null && b.mainMenuPanel.activeSelf;
            case "숲문":
                var gate = GameObject.Find("ExitBlock [Auto]");
                return gate == null || !gate.GetComponent<BoxCollider2D>().enabled;
            case "액션": return HackSlashCombatManager.IsActive;
            case "전투끝": return BattleSystem.Instance == null && !HackSlashCombatManager.IsActive;
            case "합류": return GameState.isKuruJoined;
            case "마을": case "MapScene": return SceneManager.GetActiveScene().name == "MapScene";
            default:
                if (what.StartsWith("노드:"))
                {
                    var r = YarnDialogue.Runner;
                    return r != null && r.IsDialogueRunning && r.Dialogue.CurrentNode == what.Substring(3);
                }
                throw new Exception("모르는 조건: " + what);
        }
    }

    // ── 이동(격자 길찾기) ──────────────────────────
    const float Step_ = 0.25f;

    static bool Blocked(Vector2 p, Vector2 size, Transform lu)
    {
        foreach (var c in Physics2D.OverlapBoxAll(p, size, 0f))
        {
            if (c.isTrigger || c.transform.IsChildOf(lu) || c.GetComponentInParent<CompanionFollow>() != null) continue;
            if (Physics2D.GetIgnoreLayerCollision(c.gameObject.layer, lu.gameObject.layer)) continue;
            return true;
        }
        return false;
    }

    static List<Vector2> FindPath(Vector2 from, Vector2 to)
    {
        var lu = PlayerStats.Instance.transform;
        var col = lu.GetComponents<Collider2D>().First(c => !c.isTrigger);
        var size = (Vector2)col.bounds.size * 1.02f;
        var off = (Vector2)col.bounds.center - (Vector2)lu.position;
        Vector2Int C(Vector2 v) => new Vector2Int(Mathf.RoundToInt(v.x / Step_), Mathf.RoundToInt(v.y / Step_));
        var s = C(from); var g = C(to);
        var prev = new Dictionary<Vector2Int, Vector2Int> { [s] = s };
        var q = new Queue<Vector2Int>(); q.Enqueue(s);
        var ds = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        var best = s; float bd = Vector2Int.Distance(s, g);
        int guard = 0;
        while (q.Count > 0 && guard++ < 60000)
        {
            var c = q.Dequeue();
            if (c == g) { best = c; break; }
            foreach (var d in ds)
            {
                var n = c + d;
                if (prev.ContainsKey(n) || Blocked((Vector2)n * Step_ + off, size, lu)) continue;
                prev[n] = c; q.Enqueue(n);
                float dd = Vector2Int.Distance(n, g);
                if (dd < bd) { bd = dd; best = n; }
            }
        }
        var path = new List<Vector2>();
        for (var c = best; ; c = prev[c]) { path.Add((Vector2)c * Step_); if (prev[c] == c) break; }
        path.Reverse();
        if (path.Count > 0 && best != g) _note = $"목표까지 길 없음 — 가장 가까운 ({(Vector2)best * Step_}) 까지";
        // 직선 구간을 묶는다
        var w = new List<Vector2>();
        for (int i = 0; i < path.Count; i++)
            if (i == path.Count - 1 || i == 0 || (path[i] - path[i - 1]) != (path[i + 1] - path[i])) w.Add(path[i]);
        return w;
    }

    static IEnumerable WalkTo(Vector2 target, float within)
    {
        var lu = PlayerStats.Instance.transform;
        var path = FindPath(lu.position, target);
        var note = _note;
        foreach (var w in path)
        {
            Vector2 last = lu.position; double lastMove = EditorApplication.timeSinceStartup;
            while (true)
            {
                if (lu == null) { _move = Vector2.zero; throw new Exception("이동 중 씬이 바뀌었다"); }
                Vector2 pos = lu.position; Vector2 d = w - pos;
                if (Mathf.Abs(d.x) <= 0.12f && Mathf.Abs(d.y) <= 0.12f) break;
                var pc = PlayerController();
                if (YarnDialogue.IsRunning || BattleSystem.Instance != null || (pc != null && IsLocked(pc)))
                { _move = Vector2.zero; _note = $"대사 · 연출 · 전투가 시작돼 멈춤 ({pos})"; yield break; }
                _move = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2(Mathf.Sign(d.x), 0f) : new Vector2(0f, Mathf.Sign(d.y));
                if (Vector2.Distance(pos, last) > 0.05f) { last = pos; lastMove = EditorApplication.timeSinceStartup; }
                if (EditorApplication.timeSinceStartup - lastMove > 2.0) { _move = Vector2.zero; throw new Exception($"막힘 ({pos})"); }
                yield return null;
            }
        }
        _move = Vector2.zero;
        if (note != null) _note = note;
        if (Vector2.Distance(lu.position, target) > within + 0.3f) _note = (_note ?? "") + $" · 도착 {(Vector2)lu.position}";
    }

    // ── 상태 · 값 ───────────────────────────────
    /// <summary>지금 떠 있는 대사 글 — 전투 중이면 동료 말칸, 아니면 대화창.</summary>
    static string CurrentLine()
    {
        var cu = BattleCompanionUI.Instance;
        string line = null;
        if (cu != null && cu.companionDialogue != null && cu.companionDialogue.gameObject.activeInHierarchy) line = cu.companionDialogue.text;
        if (string.IsNullOrEmpty(line))
            foreach (var lp in UnityEngine.Object.FindObjectsByType<LinePresenter>(FindObjectsSortMode.None))
                if (lp.lineText != null && lp.lineText.gameObject.activeInHierarchy && lp.isActiveAndEnabled) line = lp.lineText.text;
        return line;
    }

    static string StateText()
    {
        var sb = new StringBuilder();
        var ps = PlayerStats.Instance;
        sb.AppendLine($"  씬 {SceneManager.GetActiveScene().name} · 프레임 {Time.frameCount} · timeScale {Time.timeScale} · 포커스 {Application.isFocused}");
        if (ps != null) sb.AppendLine($"  루 {(Vector2)ps.transform.position} · HP {ps.currentHealth}/{ps.maxHealth} · 멘탈 {ps.currentMental}");
        sb.AppendLine($"  인형화 {CorruptionManager.Instance?.currentCorruption} · 게이지 {GaugeManager.Instance?.fantasyRealityGauge}");
        var inv = InventoryManager.Instance;
        if (inv != null) sb.AppendLine("  아이템 " + string.Join(", ", inv.inventoryItems.Where(i => i != null).Select(i => i.DisplayName)));
        sb.AppendLine($"  step {GameState.tutorialBattleStep} · 쿠루 합류 {GameState.isKuruJoined}");
        var r = YarnDialogue.Runner;
        sb.AppendLine($"  Yarn {(r != null && r.IsDialogueRunning ? r.Dialogue.CurrentNode : "없음")}");
        var cu = BattleCompanionUI.Instance;
        string line = CurrentLine();
        sb.AppendLine($"  대사 {line}");
        if (cu != null) sb.AppendLine($"  동료칸 켬={cu.portraitImage?.enabled} 그림={cu.portraitImage?.sprite?.name}");
        var bs = BattleSystem.Instance;
        sb.AppendLine($"  전투 턴제={BattleSystem.IsActive}{(bs != null ? "/" + bs.State : "")} 액션={HackSlashCombatManager.IsActive}");
        foreach (var im in UnityEngine.Object.FindObjectsByType<Image>(FindObjectsSortMode.None))
            if (im.isActiveAndEnabled && (im.name.StartsWith("PortraitImage") || im.name.StartsWith("PlayerPortrait") || im.name == "CompanionPortrait"))
            {
                var wc = new Vector3[4]; im.rectTransform.GetWorldCorners(wc);
                sb.AppendLine($"  칸 {im.name} 그림={im.sprite?.name} x {wc[0].x:0}~{wc[2].x:0} y {wc[0].y:0}~{wc[2].y:0} (화면 {Screen.width}x{Screen.height})");
            }
        var sera = UnityEngine.Object.FindObjectsByType<SeraLightDirector>(FindObjectsSortMode.None).FirstOrDefault();
        var seraSr = sera != null && sera.facingSource != null ? sera.facingSource.GetComponentInChildren<SpriteRenderer>() : null;
        if (seraSr != null) sb.AppendLine($"  세라 {(Vector2)seraSr.transform.position} 그림={seraSr.sprite?.name} 머티={seraSr.sharedMaterial?.name} 뒤집힘={seraSr.transform.lossyScale.x < 0f || seraSr.flipX}");
        var om = ObjectiveManager.Instance;
        sb.Append($"  목표 {om?.objectiveHeaderText?.text} / {om?.objectiveBodyText?.text}");
        return sb.ToString();
    }

    static List<string> Tokens(string line)
    {
        var r = new List<string>(); var cur = new StringBuilder(); bool quoted = false;
        foreach (char ch in line)
        {
            if (ch == '"') { quoted = !quoted; continue; }
            if (ch == ' ' && !quoted) { if (cur.Length > 0) { r.Add(cur.ToString()); cur.Clear(); } continue; }
            cur.Append(ch);
        }
        if (cur.Length > 0) r.Add(cur.ToString());
        return r;
    }

    static string Similar(IEnumerable<string> names, string want)
    {
        var hit = names.Distinct().Where(n => n.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0 || want.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0).Take(10).ToList();
        return hit.Count == 0 ? "비슷한 이름 없음" : string.Join(", ", hit);
    }

    static void SetValue(string objName, string compName, string field, string value)
    {
        var scene = Resources.FindObjectsOfTypeAll<GameObject>().Where(g => g.scene.IsValid()).ToList();
        var same = scene.Where(g => g.name == objName).ToList();
        if (same.Count == 0) throw new Exception($"오브젝트 없음 — 후보: {Similar(scene.Select(g => g.name), objName)}");
        // 같은 이름이 여럿일 수 있다(싱글턴이 사본을 지우면 빈 오브젝트가 남는다). 컴포넌트가 있는 쪽을 쓴다.
        var comp = same.SelectMany(g => g.GetComponents<Component>()).FirstOrDefault(k => k != null && k.GetType().Name == compName);
        if (comp == null)
        {
            var owners = scene.Where(g => g.GetComponents<Component>().Any(k => k != null && k.GetType().Name == compName)).Select(g => g.name).Distinct().Take(10).ToList();
            var has = same.SelectMany(g => g.GetComponents<Component>()).Where(k => k != null).Select(k => k.GetType().Name).Distinct().Take(20);
            throw new Exception($"컴포넌트 없음 — {objName} {same.Count}개의 컴포넌트: {string.Join(", ", has)} · {compName} 이 붙은 오브젝트: {(owners.Count == 0 ? "없음" : string.Join(", ", owners))} · 이름 후보: {Similar(same.SelectMany(g => g.GetComponents<Component>()).Where(k => k != null).Select(k => k.GetType().Name), compName)}");
        }
        const BindingFlags B = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        var f = comp.GetType().GetField(field, B);
        var pr = f == null ? comp.GetType().GetProperty(field, B) : null;
        if (f == null && pr == null)
            throw new Exception($"필드 없음 — 후보: {Similar(comp.GetType().GetFields(B).Select(x => x.Name).Concat(comp.GetType().GetProperties(B).Select(x => x.Name)), field)}");
        var t = f != null ? f.FieldType : pr.PropertyType;
        object v = t == typeof(bool) ? (object)(value == "true" || value == "1" || value == "켬")
                 : Convert.ChangeType(value, t, CultureInfo.InvariantCulture);
        if (f != null) f.SetValue(comp, v); else pr.SetValue(comp, v);
        _note = $"{field} = {v}";
    }

    // ── 진단 ─────────────────────────────────────
    static IEnumerable Trace(float seconds, bool advance)
    {
        double start = EditorApplication.timeSinceStartup, nextKey = 0;
        string last = null;
        while (EditorApplication.timeSinceStartup - start < seconds)
        {
            var bs = BattleSystem.Instance;
            var cu = BattleCompanionUI.Instance;
            var enemies = UnityEngine.Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
            var lu = PlayerStats.Instance;
            string dist = lu != null ? string.Join(",", enemies.Select(e => $"{e.name}:{Vector2.Distance(e.transform.position, lu.transform.position):0.0}")) : "";
            string s = $"게이지={GaugeManager.Instance?.fantasyRealityGauge:0} 대화={YarnDialogue.IsRunning} 대사칸={(cu != null && cu.companionDialogue != null && cu.companionDialogue.gameObject.activeInHierarchy)} 상태={(bs != null ? bs.State.ToString() : "-")} 메인메뉴={(bs != null && bs.mainMenuPanel != null && bs.mainMenuPanel.activeSelf)} 액션={HackSlashCombatManager.IsActive} HP={(lu != null ? lu.currentHealth : 0):0} 적={enemies.Length}";
            string words = cu != null && cu.companionDialogue != null && cu.companionDialogue.gameObject.activeInHierarchy ? cu.companionDialogue.text : "";
            if (string.IsNullOrEmpty(words) && bs != null && bs.dialogueText != null) words = "[로그] " + bs.dialogueText.text;
            if (words.Length > 24) words = words.Substring(0, 24);
            s += " 글=" + words;
            if (s != last) { Res($"  +{EditorApplication.timeSinceStartup - start:0.00}초 프레임{Time.frameCount} {s} {dist}"); last = s; }
            if (advance && YarnDialogue.IsRunning && EditorApplication.timeSinceStartup >= nextKey)
            {
                KeyInput.SimulateKeyDown(KeyCode.Space);
                Res($"  +{EditorApplication.timeSinceStartup - start:0.00}초 Space");
                nextKey = EditorApplication.timeSinceStartup + 0.8;
            }
            yield return null;
        }
    }
}
