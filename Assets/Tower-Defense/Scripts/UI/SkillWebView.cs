using System;
using UnityEngine;
using UnityEngine.UIElements;

// The graph is drawn under actual Toolkit buttons. The links, route inspector
// and purchase checks all read the same directed prerequisites.
internal sealed class SkillWebView
{
    private static readonly (string Name, string Effect)[] TextKeys =
    {
        (LocalizationKeys.Vitality, LocalizationKeys.EffectVitality),
        (LocalizationKeys.Firepower, LocalizationKeys.EffectFirepower),
        (LocalizationKeys.RapidFire, LocalizationKeys.EffectRapidFire),
        (LocalizationKeys.Flak, LocalizationKeys.EffectFlak),
        (LocalizationKeys.Ambush, LocalizationKeys.EffectAmbush),
        (LocalizationKeys.Breach, LocalizationKeys.EffectBreach),
        (LocalizationKeys.Finisher, LocalizationKeys.EffectFinisher),
        (LocalizationKeys.Salvo, LocalizationKeys.EffectSalvo),
        (LocalizationKeys.Barrier, LocalizationKeys.EffectBarrier),
        (LocalizationKeys.Repair, LocalizationKeys.EffectRepair),
        (LocalizationKeys.Reassembly, LocalizationKeys.EffectReassembly),
        (LocalizationKeys.Relay, LocalizationKeys.EffectRelay),
        (LocalizationKeys.Flux, LocalizationKeys.EffectFlux),
        (LocalizationKeys.Plating, LocalizationKeys.EffectPlating),
        (LocalizationKeys.Sanctuary, LocalizationKeys.EffectSanctuary),
        (LocalizationKeys.Failsafe, LocalizationKeys.EffectFailsafe),
        (LocalizationKeys.Drive, LocalizationKeys.EffectDrive),
        (LocalizationKeys.Logistics, LocalizationKeys.EffectLogistics),
        (LocalizationKeys.Accelerant, LocalizationKeys.EffectAccelerant),
        (LocalizationKeys.Servo, LocalizationKeys.EffectServo),
        (LocalizationKeys.Drift, LocalizationKeys.EffectDrift),
        (LocalizationKeys.Radar, LocalizationKeys.EffectRadar),
        (LocalizationKeys.Evasion, LocalizationKeys.EffectEvasion),
        (LocalizationKeys.Strafe, LocalizationKeys.EffectStrafe),
        (LocalizationKeys.Capacitor, LocalizationKeys.EffectCapacitor),
        (LocalizationKeys.Cooling, LocalizationKeys.EffectCooling),
        (LocalizationKeys.Blast, LocalizationKeys.EffectBlast),
        (LocalizationKeys.Ignition, LocalizationKeys.EffectIgnition),
        (LocalizationKeys.Rail, LocalizationKeys.EffectRail),
        (LocalizationKeys.Surge, LocalizationKeys.EffectSurge),
        (LocalizationKeys.Siphon, LocalizationKeys.EffectSiphon),
        (LocalizationKeys.Afterglow, LocalizationKeys.EffectAfterglow),
        (LocalizationKeys.Leech, LocalizationKeys.EffectLeech),
        (LocalizationKeys.ShieldBurst, LocalizationKeys.EffectShieldBurst),
        (LocalizationKeys.DualCore, LocalizationKeys.EffectDualCore),
        (LocalizationKeys.Sniper, LocalizationKeys.EffectSniper),
    };
    private static readonly string[] Branches =
        { LocalizationKeys.WebArsenal, LocalizationKeys.WebDefense, LocalizationKeys.WebDrive,
            LocalizationKeys.WebImpulse, LocalizationKeys.WebJunction };
    private readonly VisualElement page, board, core, icon;
    private readonly Button[] nodes, links = new Button[3];
    private readonly Button action;
    private readonly int[] targets = new int[3];
    private readonly int[][] parents = new int[SkillWeb.Count][];
    private readonly long[] paths = new long[SkillWeb.Count];
    private SkillTreeState state;
    private int selected, pulseNode = -1;
    private float wave;
    private IVisualElementScheduledItem pulse;

    internal SkillWebView(VisualElement page, Button[] nodes, Button action)
    {
        this.page = page;
        board = page.Q("skillList");
        core = board.Q("webCore");
        icon = page.Q("skillDetailIcon");
        this.nodes = nodes;
        this.action = action;
        for (int i = 0; i < nodes.Length; i++)
        {
            int id = i;
            long mask = SkillWeb.Parents((PlayerSkill)i);
            paths[i] = 1L << i;
            if (mask == 0) parents[i] = new[] { -1 };
            else
            {
                var sources = new System.Collections.Generic.List<int>(2);
                for (int j = 0; j < i; j++)
                {
                    if ((mask & (1L << j)) == 0) continue;
                    sources.Add(j);
                    paths[i] |= paths[j];
                }
                parents[i] = sources.ToArray();
            }
            nodes[i].clicked += () => Select(id);
            R07Glyphs.BindTalent(nodes[i].Q(className: "talent-icon"), () => id);
        }
        for (int i = 0; i < links.Length; i++)
        {
            int slot = i;
            links[i] = page.Q<Button>("webLink" + i);
            links[i].clicked += () => Select(targets[slot]);
        }
        for (int i = 0; i < 4; i++) board.Q<Label>("webPath" + i).style.color = Colors[i];
        R07Glyphs.BindTalent(icon, () => selected);
        board.generateVisualContent += Paint;
        board.RegisterCallback<GeometryChangedEvent>(_ => Layout());
        action.clicked += Activate;
    }

    private bool Known(int i) => state != null && state.Has((PlayerSkill)i);
    private bool Ready(int i) => state != null && state.IsUnlocked((PlayerSkill)i);
    private bool Route(int i) => (paths[selected] & 1L << i) != 0;
    private int[] Parents(int i) => parents[i];
    private static string Title(int i) => GameLocalization.Text(TextKeys[i].Name);

    private void Layout()
    {
        if (!(Scale > 0)) return;
        void Place(VisualElement part, Vector2 center, float size)
        {
            part.style.width = part.style.height = size;
            part.style.left = center.x - size / 2;
            part.style.top = center.y - size / 2;
        }
        Place(core, board.contentRect.center, 75*Scale);
        for (int i = 0; i < nodes.Length; i++)
            Place(nodes[i], At(i), Mathf.Max(44, 2 * Radius(i) + 4 * Scale));
        board.MarkDirtyRepaint();
    }

    private void Select(int id)
    {
        selected = id;
        Refresh(state);
        icon.AddToClassList("kit-pulse");
        icon.schedule.Execute(() => icon.RemoveFromClassList("kit-pulse")).StartingIn(140);
    }

    private void Activate()
    {
        if (!Application.isPlaying || state == null) return;
        if (!Ready(selected))
        {
            for (int i = 0; i < selected; i++)
                if (Route(i) && !Known(i) && Ready(i)) { Select(i); return; }
            return;
        }
        if (!PlayerProgression.TryUpgrade((PlayerSkill)selected)) return;
        pulse?.Pause();
        pulseNode = selected;
        wave = 0;
        float start = Time.unscaledTime;
        pulse = board.schedule.Execute(() =>
        {
            wave = Mathf.Clamp01((Time.unscaledTime - start) / .55f);
            board.MarkDirtyRepaint();
            if (wave < 1) return;
            pulseNode = -1;
            pulse.Pause();
        }).Every(16);
    }

    internal void Refresh(SkillTreeState progress)
    {
        state = progress;
        int learned = 0;
        for (int i = 0; i < nodes.Length; i++)
        {
            if (Known(i)) learned++;
            nodes[i].tooltip = Title(i);
            nodes[i].EnableInClassList("is-locked", !Ready(i));
            nodes[i].EnableInClassList("is-selected", selected == i);
            nodes[i].EnableInClassList("is-earned", Known(i));
            nodes[i].EnableInClassList("is-route", Route(i));
        }
        bool known = Known(selected);
        bool unlocked = Ready(selected);
        int cost = state.NextCost((PlayerSkill)selected);
        page.Q<Label>("webProgress").text = GameLocalization.Format(LocalizationKeys.WebProgress, learned, nodes.Length);
        var heading = page.Q<Label>("skillDetailRank");
        heading.style.color = Colors[selected / 8];
        string branch = GameLocalization.Text(Branches[selected / 8]);
        heading.text = selected < SkillWeb.Junction
            ? GameLocalization.Format(LocalizationKeys.WebStep, branch, selected % 8 + 1) : branch;
        page.Q<Label>("skillDetailTitle").text = Title(selected);
        page.Q<Label>("skillDetailBonus").text = GameLocalization.Text(TextKeys[selected].Effect);
        icon.MarkDirtyRepaint();
        board.MarkDirtyRepaint();
        UpdateRoute();
        bool shortfall = unlocked && !known && state.Money < cost;
        var hint = page.Q<Label>("skillShort");
        hint.text = shortfall ? GameLocalization.Format(LocalizationKeys.SkillShort, cost - state.Money) :
            !unlocked ? GameLocalization.Format(LocalizationKeys.WebLockedCost, cost) : "";
        page.Q<Label>("upgradeSkillText").text = GameLocalization.Text(known ? LocalizationKeys.WebLearned :
            unlocked ? LocalizationKeys.WebBuy : LocalizationKeys.WebGo);
        page.Q("upgradeSkillPrice").EnableInClassList("is-hidden", known || !unlocked);
        page.Q<Label>("upgradeSkillCost").text = cost.ToString();
        action.EnableInClassList("web-go", !unlocked);
        action.SetEnabled(!known && !shortfall);
    }

    private void UpdateRoute()
    {
        int count = 0;
        void Link(int target, bool parent)
        {
            var button = links[count];
            targets[count++] = target;
            button.text = GameLocalization.Text(parent ? LocalizationKeys.WebPrereq : LocalizationKeys.WebNext)
                + "   ·   " + Title(target);
            button.EnableInClassList("is-earned", Known(target));
            button.EnableInClassList("is-locked", !Ready(target));
        }
        foreach (int previous in parents[selected])
            if (previous >= 0) Link(previous, true);
        for (int i = selected + 1; i < nodes.Length; i++)
            if ((SkillWeb.Parents((PlayerSkill)i) & (1L << selected)) != 0) Link(i, false);
        for (int i = 0; i < links.Length; i++) links[i].EnableInClassList("is-hidden", i >= count);
        page.Q<Label>("webPathTitle").text = GameLocalization.Text(
            selected >= SkillWeb.Junction ? LocalizationKeys.WebBoth : LocalizationKeys.WebPath);
    }

    internal static readonly Color[] Colors =
    {
        new(.32f,.92f,.82f), new(.38f,.78f,1f), new(1f,.76f,.37f), new(.82f,.64f,1f), new(1f,.84f,.47f)
    };
    private static readonly Vector2[] Steps =
    {
        new(80,48), new(158,51), new(231,94), new(153,129),
        new(80,181), new(168,215), new(266,187), new(327,101)
    };

    private static Vector2 Position(int i)
    {
        if (i >= 32) return i switch
        {
            32 => new(0,-201), 33 => new(320,0), 34 => new(0,201), _ => new(-320,0)
        };
        Vector2 point = Steps[i % 8];
        if (i / 8 is 0 or 2) point.x *= -1;
        if (i / 8 < 2) point.y *= -1;
        return point;
    }

    private Vector2 At(int i) => board.contentRect.center + Vector2.Scale(Position(i), Stretch);
    private Vector2 Stretch => new(board.contentRect.width / 800, board.contentRect.height / 536);
    private float Scale => Mathf.Min(Stretch.x, Stretch.y);
    private float Radius(int i) => (i >= 32 ? 31 : i % 8 == 7 ? 32 : i % 8 == 0 ? 28 : 25) * Scale;

    private void Paint(MeshGenerationContext ctx)
    {
        var p = ctx.painter2D;
        float s = Scale;
        if (!(s > 0)) return;
        var center = board.contentRect.center;
        Color faint = new(.28f,.47f,.59f,.16f);
        Color ink = new(.044f,.113f,.16f);
        void Line(Vector2 a, Vector2 b, Color c, float width)
        {
            p.lineWidth = width; p.strokeColor = c; p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }
        void Disc(Vector2 point, float r, Color c, float width = 0)
        {
            p.BeginPath(); p.Arc(point, r, Angle.Degrees(0), Angle.Degrees(360)); p.ClosePath();
            if (width > 0) { p.lineWidth = width; p.strokeColor = c; p.Stroke(); }
            else { p.fillColor = c; p.Fill(); }
        }
        foreach (float r in new[] { 57f, 90, 158, 234, 339 })
            Disc(center, r * s, faint, 1);
        for (int j = 0; j < 48; j++)
        {
            var axis = new Vector2(Mathf.Sin(j * Mathf.PI / 24), Mathf.Cos(j * Mathf.PI / 24));
            Line(center + axis * 48 * s, center + axis * (j % 4 == 0 ? 55 : 51) * s, new Color(.32f,.66f,.74f,.58f), 1.5f);
        }
        Disc(center, 43*s, ink);
        Disc(center, 43*s, new Color(.41f,.84f,.87f), 2*s);
        for (int i = 0; i < nodes.Length; i++)
        {
            var accent = Colors[i / 8];
            foreach (int previous in Parents(i))
            {
                var a = previous < 0 ? center : At(previous);
                var b = At(i);
                Vector2 dir = (b-a).normalized;
                Vector2 tangent = new(-dir.y,dir.x);
                var start = a + dir * (previous < 0 ? 44*s : Radius(previous));
                var end = b - dir * Radius(i);
                bool open = previous < 0 || Known(previous);
                var color = Known(i) ? accent : open ? Color.Lerp(ink,accent,.8f) :
                    Route(i) ? Color.Lerp(ink,accent,.72f) : new Color(.24f,.39f,.48f);
                if (Known(i) || Route(i)) Line(start,end,new Color(color.r,color.g,color.b,.14f),8*s);
                Line(start,end,color,(Known(i) ? 3f : 2f)*s);
                var tip = Vector2.Lerp(start,end,.58f) + dir*3*s;
                for (int side = -1; side <= 1; side += 2)
                    Line(tip,tip - dir*6*s + tangent*(side*4*s),color,2*s);
            }
        }
        for (int i = 0; i < nodes.Length; i++)
        {
            bool earned = Known(i);
            bool ready = Ready(i);
            var point = At(i);
            float r = Radius(i);
            var accent = Colors[i / 8];
            Color rim = earned || ready || i == selected ? accent : new(.28f,.44f,.53f);
            if (earned || i == selected) Disc(point,r+7*s,new Color(accent.r,accent.g,accent.b,.1f));
            Disc(point,r,ink);
            Disc(point,r-3*s,Color.Lerp(ink,accent,earned ? .36f : i==selected ? .23f : ready ? .1f : .03f));
            Disc(point,r,rim,(earned ? 3 : 1.6f)*s);
            if (i >= 32 || i % 8 == 7) Disc(point,r-5*s,rim,1*s);
            if (i == selected) Disc(point,r+5*s,Color.white,2*s);
            if (i == pulseNode) Disc(point,r+(5+16*wave)*s,new Color(accent.r,accent.g,accent.b,1-wave),3*s);
            if (!ready && !earned)
            {
                var lockPos = point + new Vector2(.70f,.70f)*r;
                Disc(lockPos,8*s,ink);
                Color steel = new(.60f,.76f,.84f);
                Disc(lockPos - Vector2.up*2*s,2.7f*s,steel,1.3f*s);
                Line(lockPos + new Vector2(-4,2)*s,lockPos + new Vector2(4,2)*s,steel,5.5f*s);
            }
            if (earned)
            {
                var tick = point + new Vector2(.72f,.72f)*r;
                Disc(tick,8*s,accent);
                Line(tick+new Vector2(-4,0)*s,tick+new Vector2(-1,3)*s,ink,2*s);
                Line(tick+new Vector2(-1,3)*s,tick+new Vector2(4,-3)*s,ink,2*s);
            }
        }
    }
}
