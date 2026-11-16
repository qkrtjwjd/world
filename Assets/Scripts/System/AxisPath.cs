using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 자동 이동을 가로 · 세로 구간으로만 걷게 하는 공용 경로(우편함 18 · F-3-9 · E-82 「대각선으로 걷지 않는다」).
///
/// 두 점 사이는 기본으로 「가로 먼저 → 세로」 두 구간으로 나눈다. 지점마다 세로 먼저로 바꿀 수 있다(<see cref="MoveMarker.verticalFirst"/>).
/// <see cref="Step"/> 은 한 번에 정해진 거리만큼 경로를 따라 나아가고, 꺾이는 곳에서 남은 거리를 다음 구간에 그대로 넘긴다 —
/// 꺾이는 곳에서 멈추지 않는다. 한 걸음이 꺾이는 곳을 넘으면 그 프레임의 위치는 꺾이는 곳에 맞추고 남은 거리는 다음 프레임에 쓴다
/// (한 프레임에 x 와 y 가 함께 변하지 않게).
/// </summary>
public class AxisPath
{
    readonly List<Vector2> _points = new List<Vector2>();
    int     _index;
    Vector2 _pos;
    float   _carry;

    /// <summary>지금 위치.</summary>
    public Vector2 Position => _pos;
    /// <summary>지금 걷는 구간의 방향(가로 또는 세로 단위 벡터). 끝났으면 마지막 구간의 방향.</summary>
    public Vector2 Direction { get; private set; }
    /// <summary>마지막 <see cref="Step"/> 에서 새 구간에 들어섰다(바라보는 방향을 바꿀 때).</summary>
    public bool LegChanged { get; private set; }
    /// <summary>끝점까지 갔다.</summary>
    public bool Done => _index >= _points.Count;
    /// <summary>남은 경로 길이.</summary>
    public float Remaining
    {
        get
        {
            if (Done) return 0f;
            float r = Vector2.Distance(_pos, _points[_index]);
            for (int i = _index + 1; i < _points.Count; i++) r += Vector2.Distance(_points[i - 1], _points[i]);
            return r;
        }
    }
    /// <summary>전체 경로 길이(시작 때).</summary>
    public float Length { get; private set; }
    /// <summary>꺾는 점들(끝점 포함 · 시작점 제외).</summary>
    public IReadOnlyList<Vector2> Points => _points;

    public AxisPath(Vector2 from) { _pos = from; }

    /// <summary>from 에서 to 까지 가로 먼저(또는 세로 먼저) 두 구간.</summary>
    public static AxisPath Between(Vector2 from, Vector2 to, bool verticalFirst = false)
    {
        var p = new AxisPath(from);
        p.Add(to, verticalFirst);
        p.Begin();
        return p;
    }

    /// <summary>경유점을 차례로 잇는다. verticalFirst 는 점마다(비거나 짧으면 가로 먼저).</summary>
    public static AxisPath Through(Vector2 from, IList<Vector2> points, IList<bool> verticalFirst = null)
    {
        var p = new AxisPath(from);
        for (int i = 0; i < points.Count; i++)
            p.Add(points[i], verticalFirst != null && i < verticalFirst.Count && verticalFirst[i]);
        p.Begin();
        return p;
    }

    /// <summary>다음 점을 더한다. 마지막 점과 가로 · 세로가 다 다르면 꺾는 점을 하나 끼운다.</summary>
    public AxisPath Add(Vector2 to, bool verticalFirst = false)
    {
        Vector2 last = _points.Count > 0 ? _points[_points.Count - 1] : _pos;
        Vector2 d = to - last;
        const float eps = 0.0001f;
        if (Mathf.Abs(d.x) > eps && Mathf.Abs(d.y) > eps)
            _points.Add(verticalFirst ? new Vector2(last.x, to.y) : new Vector2(to.x, last.y));
        if (d.sqrMagnitude > eps * eps) _points.Add(to);
        return this;
    }

    /// <summary>
    /// 다음 점을 더하되, 가로 먼저 길이 가구 · 벽(움직이지 않는 단단한 콜라이더)에 막히고 세로 먼저 길은 열려 있으면 세로 먼저로 더한다.
    /// forceVerticalFirst 이면(표식의 「세로 먼저」) 검사 없이 세로 먼저. 둘 다 막히면 가로 먼저로 두고 경고를 남긴다 — 경유 표식이 필요한 곳이다.
    /// self 의 콜라이더 · 움직이는 몸(인물)은 막힘으로 치지 않는다.
    /// </summary>
    public AxisPath AddAuto(Vector2 to, bool forceVerticalFirst, Transform self, string who = "")
    {
        Vector2 last = _points.Count > 0 ? _points[_points.Count - 1] : _pos;
        if (forceVerticalFirst) return Add(to, true);
        Vector2 hc = new Vector2(to.x, last.y), vc = new Vector2(last.x, to.y);
        if (Mathf.Abs(to.x - last.x) < 0.0001f || Mathf.Abs(to.y - last.y) < 0.0001f) return Add(to, false);
        string hb = BlockedBy(last, hc, self) ?? BlockedBy(hc, to, self);
        if (hb == null) return Add(to, false);
        string vb = BlockedBy(last, vc, self) ?? BlockedBy(vc, to, self);
        if (vb == null)
        {
            Dbg.Log($"[AxisPath] {who} {last} → {to} — 가로 먼저 길이 「{hb}」에 막혀 세로 먼저로 걷는다");
            return Add(to, true);
        }
        Debug.LogWarning($"[AxisPath] {who} {last} → {to} — 가로 먼저(「{hb}」) · 세로 먼저(「{vb}」) 둘 다 막힌다. 가로 먼저로 걷는다 — 경유 표식이 필요하다(동선표)");
        return Add(to, false);
    }

    /// <summary>a → b 선분을 막는 움직이지 않는 단단한 콜라이더 이름(없으면 null).</summary>
    public static string BlockedBy(Vector2 a, Vector2 b, Transform self)
    {
        if ((b - a).sqrMagnitude < 0.000001f) return null;
        foreach (var h in Physics2D.LinecastAll(a, b))
        {
            var c = h.collider;
            if (c == null || c.isTrigger || !c.enabled) continue;
            if (self != null && c.transform.IsChildOf(self)) continue;
            var rb = c.attachedRigidbody;
            if (rb != null && rb.bodyType != RigidbodyType2D.Static) continue;   // 인물 · 움직이는 몸
            return c.name;
        }
        return null;
    }

    /// <summary>끝에서 trim 만큼 못 미쳐 멈추게 마지막 구간들을 줄인다(사람에게 다가갈 때).</summary>
    public AxisPath TrimEnd(float trim)
    {
        while (trim > 0f && _points.Count > 0)
        {
            Vector2 prev = _points.Count > 1 ? _points[_points.Count - 2] : _pos;
            Vector2 last = _points[_points.Count - 1];
            float len = Vector2.Distance(prev, last);
            if (len > trim)
            {
                _points[_points.Count - 1] = Vector2.MoveTowards(last, prev, trim);
                trim = 0f;
            }
            else
            {
                _points.RemoveAt(_points.Count - 1);
                trim -= len;
            }
        }
        Begin();
        return this;
    }

    /// <summary>경로 길이 · 첫 방향을 정한다. Add 뒤에 부른다(Between · Through 는 스스로 부른다).</summary>
    public AxisPath Begin()
    {
        _index = 0;
        _carry = 0f;
        _startForAt = _pos;
        // 길이 0 구간은 버린다.
        for (int i = _points.Count - 1; i >= 0; i--)
        {
            Vector2 prev = i > 0 ? _points[i - 1] : _pos;
            if ((_points[i] - prev).sqrMagnitude < 0.00000001f) _points.RemoveAt(i);
        }
        float len = 0f;
        Vector2 a = _pos;
        foreach (var q in _points) { len += Vector2.Distance(a, q); a = q; }
        Length = len;
        Direction = _points.Count > 0 ? Axis(_points[0] - _pos) : Vector2.zero;
        LegChanged = true;
        return this;
    }

    /// <summary>
    /// 경로를 따라 distance 만큼 나아간다. 꺾이는 곳에 닿으면 그 프레임은 꺾이는 곳에서 끝나고,
    /// 남은 거리는 다음 Step 에 더한다(멈추지 않고 이어 걷는다 · 한 프레임에 두 축이 함께 변하지 않는다).
    /// </summary>
    public Vector2 Step(float distance)
    {
        LegChanged = false;
        if (Done) return _pos;
        float d = distance + _carry;
        _carry = 0f;
        Vector2 target = _points[_index];
        float left = Vector2.Distance(_pos, target);
        if (d < left)
        {
            _pos = Vector2.MoveTowards(_pos, target, d);
            return _pos;
        }
        _pos = target;
        _carry = d - left;
        _index++;
        if (!Done)
        {
            Direction = Axis(_points[_index] - _pos);
            LegChanged = true;
        }
        else _carry = 0f;
        return _pos;
    }

    /// <summary>시작점에서 경로를 따라 s(0~Length) 만큼 간 자리 · 그 구간 방향. 시간 곡선(SmoothStep 등)으로 움직일 때 쓴다.</summary>
    public Vector2 At(float s, out Vector2 dir)
    {
        Vector2 a = _startForAt;
        dir = Direction;
        if (_points.Count == 0) return a;
        for (int i = 0; i < _points.Count; i++)
        {
            float len = Vector2.Distance(a, _points[i]);
            dir = Axis(_points[i] - a);
            if (s <= len) return Vector2.MoveTowards(a, _points[i], s);
            s -= len;
            a = _points[i];
        }
        return _points[_points.Count - 1];
    }

    Vector2 _startForAt;

    /// <summary>
    /// <see cref="At"/> 와 같되 한 프레임에 꺾이는 곳을 넘지 않는다 — 넘으면 그 프레임은 꺾이는 곳에 두고 leg 를 하나 올린다
    /// (한 프레임에 x 와 y 가 함께 변하지 않게). leg 는 호출부가 0 부터 들고 있는다.
    /// </summary>
    public Vector2 AtStepwise(float s, ref int leg, out Vector2 dir)
    {
        Vector2 a = _startForAt;
        dir = Direction;
        if (_points.Count == 0) return a;
        int idx = 0; Vector2 pos = _points[_points.Count - 1]; Vector2 legStart = a;
        for (int i = 0; i < _points.Count; i++)
        {
            float len = Vector2.Distance(a, _points[i]);
            idx = i; legStart = a;
            if (s <= len) { pos = Vector2.MoveTowards(a, _points[i], s); break; }
            s -= len;
            a = _points[i];
            pos = _points[i];
        }
        if (idx > leg && leg < _points.Count)
        {
            pos = _points[leg];
            leg++;
            dir = leg < _points.Count ? Axis(_points[leg] - pos) : Axis(pos - (leg >= 2 ? _points[leg - 2] : _startForAt));
            return pos;
        }
        dir = Axis(_points[idx] - legStart);
        return pos;
    }

    static Vector2 Axis(Vector2 d)
    {
        if (Mathf.Abs(d.x) >= Mathf.Abs(d.y)) return new Vector2(d.x >= 0f ? 1f : -1f, 0f);
        return new Vector2(0f, d.y >= 0f ? 1f : -1f);
    }

    /// <summary>가로 · 세로 거리 합(경로 길이).</summary>
    public static float ManhattanLength(Vector2 a, Vector2 b) => Mathf.Abs(b.x - a.x) + Mathf.Abs(b.y - a.y);
}
