using System;
using System.Collections.Generic;
using Godot;
using Pfand.Core;
using Pfand.Park;

namespace Pfand.UI;

/// <summary>Der Pfandautomat: zeigt die Tasche, wirft Flaschen ein und druckt einen Bon.</summary>
public partial class AutomatPanel : PanelContainer
{
    Label _display, _status, _bagLabel;
    BagGrid _bag;
    Button _feedButton;
    VBoxContainer _bonLines;
    PanelContainer _bonPanel;

    public Rect2 BagRect => _bag.GetGlobalRect().Merge(_bagLabel.GetGlobalRect());
    public Rect2 FeedRect => _feedButton.GetGlobalRect();
    public Rect2 BonRect => _bonPanel.GetGlobalRect();
    Label _bonTitle, _bonSub;

    bool _feeding;
    double _feedAcc, _feedTotal, _pulse, _bagIdle, _komboBonus;
    int _lastBagCount, _feedCount, _feedTarget;
    readonly Dictionary<BottleType, (int count, double sum)> _receipt = new();
    readonly List<int> _capsFound = new();
    readonly Random _rng = new();

    public override void _Ready()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeStyleboxOverride("panel", PfandTheme.WoodPanel(12));

        var col = new VBoxContainer();
        col.AddThemeConstantOverride("separation", 10);
        AddChild(col);

        var sign = new PanelContainer();
        sign.AddThemeStyleboxOverride("panel", new PixelBox(Palette.Leergut, Wood.Edge, Palette.Leergut.Lightened(0.18f), Palette.Leergut.Darkened(0.25f), 4));
        var signText = PfandTheme.Text("LEERGUT", 24, Palette.PanelLight);
        signText.HorizontalAlignment = HorizontalAlignment.Center;
        sign.AddChild(signText);
        col.AddChild(sign);

        var display = new PanelContainer();
        display.AddThemeStyleboxOverride("panel", new PixelBox(Palette.Display, Wood.Edge, null, null, 8));
        var dcol = new VBoxContainer();
        dcol.AddThemeConstantOverride("separation", 0);
        _display = PfandTheme.Text(GameState.Euro(0), 34, Palette.DisplayText);
        _status = PfandTheme.Text("BEREIT", 20, Palette.Gold);
        dcol.AddChild(_display);
        dcol.AddChild(_status);
        display.AddChild(dcol);
        col.AddChild(display);

        var bagRow = new HBoxContainer();
        bagRow.AddChild(PfandTheme.Text("Tasche", 24, Wood.Ink));
        bagRow.AddChild(PfandTheme.Spacer());
        _bagLabel = PfandTheme.Text("0/8", 24, Wood.Ink);
        bagRow.AddChild(_bagLabel);
        col.AddChild(bagRow);

        _bag = new BagGrid();
        col.AddChild(_bag);

        _feedButton = new Button { Text = "EINWERFEN", CustomMinimumSize = new Vector2(0, 48) };
        _feedButton.Pressed += StartFeeding;
        Sfx.NoClickFor(_feedButton);   // der Einwurf hat seinen eigenen „Bing“
        col.AddChild(_feedButton);

        // Der Bon füllt den Rest der Spalte. Lange Bons scrollen, statt das Layout zu verschieben.
        var bon = _bonPanel = new PanelContainer();
        bon.AddThemeStyleboxOverride("panel", new ReceiptBox());
        bon.SizeFlagsVertical = SizeFlags.ExpandFill;
        bon.CustomMinimumSize = new Vector2(0, 80);
        bon.ClipContents = true;
        var bcol = new VBoxContainer();
        bcol.AddThemeConstantOverride("separation", 2);
        _bonTitle = PfandTheme.Text("PFANDBON", 28, Wood.Print);
        _bonTitle.HorizontalAlignment = HorizontalAlignment.Center;
        bcol.AddChild(_bonTitle);
        _bonSub = PfandTheme.Text("", 18, Wood.PrintSoft);
        _bonSub.HorizontalAlignment = HorizontalAlignment.Center;
        bcol.AddChild(_bonSub);
        bcol.AddChild(new DashLine());
        var scroll = new ScrollContainer
        {
            // ShowNever statt Disabled: sonst gibt der Scroller die Breite seines Inhalts an die Spalte weiter
            HorizontalScrollMode = ScrollContainer.ScrollMode.ShowNever,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        bcol.AddChild(scroll);
        _bonLines = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _bonLines.AddThemeConstantOverride("separation", 0);
        scroll.AddChild(_bonLines);
        bcol.AddChild(new DashLine());
        var thanks = PfandTheme.Text("DANKE FÜRS SAMMELN", 18, Wood.PrintSoft);
        thanks.HorizontalAlignment = HorizontalAlignment.Center;
        bcol.AddChild(thanks);
        bcol.AddChild(new Barcode());
        bon.AddChild(bcol);
        col.AddChild(bon);
        ShowEmptyBon();

        GameState.I.Changed += Refresh;
        Refresh();
    }

    public override void _ExitTree() => GameState.I.Changed -= Refresh;

    void Refresh()
    {
        var gs = GameState.I;
        _bagLabel.Text = $"{gs.Bag.Count}/{gs.BagCapacity}";
        _bagLabel.AddThemeColorOverride("font_color", gs.BagFull ? Color.FromHtml("#f08a6a") : Wood.Ink);
        _feedButton.Disabled = _feeding || gs.Bag.Count == 0;
        _bag.QueueRedraw();
        _bag.UpdateMinSize();
    }

    public void StartFeeding()
    {
        if (_feeding || GameState.I.Bag.Count == 0) return;
        Sfx.Play("einwerfen");
        _feeding = true;
        GameState.I.Feeding = true;
        _feedAcc = 0;
        _feedTotal = 0;
        _feedCount = 0;
        _feedTarget = GameState.I.Bag.Count;   // was währenddessen dazukommt, kommt beim nächsten Einwurf dran
        _komboBonus = 0;
        _receipt.Clear();
        _capsFound.Clear();
        _status.Text = "ZÄHLT …";
        Refresh();
    }

    public override void _Process(double delta)
    {
        var gs = GameState.I;
        _pulse += delta;
        // Einführung: Einwerfen-Knopf pulsiert golden
        _feedButton.Modulate = gs.Tutorial == TutorialStep.Feed && !_feeding
            ? Colors.White.Lerp(Palette.Gold, 0.5f + 0.5f * Mathf.Sin((float)_pulse * 6)) : Colors.White;
        AutoFeed(gs, delta);
        if (!_feeding) return;
        _feedAcc += delta;
        bool changed = false;
        while (_feedAcc >= gs.FeedInterval && gs.Bag.Count > 0 && _feedCount < _feedTarget)
        {
            _feedAcc -= gs.FeedInterval;
            var (type, value, cap) = gs.FeedOne(_rng);
            _feedTotal += value;
            _feedCount++;
            var e = _receipt.TryGetValue(type, out var cur) ? cur : (0, 0.0);
            _receipt[type] = (e.Item1 + 1, e.Item2 + value);
            if (cap >= 0) _capsFound.Add(cap);
            changed = true;
        }
        double kombo = gs.Kombo(_feedCount);
        _display.Text = GameState.Euro(_feedTotal * (1 + kombo));
        if (kombo > 0) _status.Text = $"ZÄHLT … KOMBO +{System.Math.Round(kombo * 100)} %";
        if (gs.Bag.Count == 0 || _feedCount >= _feedTarget)
        {
            _feeding = false;
            gs.Feeding = false;
            _status.Text = "BEREIT";
            // Langer Bon: Kombo-Bonus auf alles, was in diesem Einwurf zusammenkam
            _komboBonus = _feedTotal * kombo;
            if (_komboBonus > 0)
            {
                gs.Money += _komboBonus;
                gs.TotalEarned += _komboBonus;
                gs.KomboSeen = true;
            }
            gs.BestBon = System.Math.Max(gs.BestBon, _feedTotal + _komboBonus);
            ShowBon();
        }
        if (changed || !_feeding) gs.Notify();
    }

    /// <summary>Auto-Einwurf bei voller Tasche, mit Auto-Pause auch nach 4 s ohne neue Flasche.</summary>
    void AutoFeed(GameState gs, double delta)
    {
        if (gs.Bag.Count != _lastBagCount) { _lastBagCount = gs.Bag.Count; _bagIdle = 0; }
        else _bagIdle += delta;
        if (_feeding || !gs.HasSkill("auto") || gs.Bag.Count == 0) return;
        if (gs.BagFull || (gs.HasSkill("auto_pause") && _bagIdle >= 4)) StartFeeding();
    }

    void ShowEmptyBon()
    {
        ClearBon();
        _bonSub.Text = "Leergut-Automat";
        var empty = PfandTheme.Text("Noch nichts eingeworfen.", 20, Wood.PrintSoft);
        empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _bonLines.AddChild(empty);
    }

    void ShowBon()
    {
        ClearBon();
        _bonSub.Text = $"Leergut-Automat  {GameState.I.ClockText()}";
        foreach (var kv in _receipt)
            AddBonLine($"{kv.Value.count}× {BottleInfo.Name(kv.Key)}", Format(kv.Value.sum), Wood.Print);
        if (_komboBonus > 0)
            AddBonLine($"KOMBO {_feedCount}× +{System.Math.Round(GameState.I.Kombo(_feedCount) * 100)} %", Format(_komboBonus), Palette.GoodText);
        else if (_feedCount < Balance.KomboStart && GameState.I.HasSkill("kombo_an"))
            AddBonLine($"Kombo ab {Balance.KomboStart} Flaschen", "", Wood.PrintSoft);
        _bonLines.AddChild(new DashLine());
        AddBonLine("SUMME", GameState.Euro(_feedTotal + _komboBonus), Wood.Print, true);
        // Gleiche Kronkorken in einer Zeile zusammenfassen
        var counted = new Dictionary<int, int>();
        foreach (var cap in _capsFound) counted[cap] = counted.TryGetValue(cap, out var k) ? k + 1 : 1;
        if (counted.Count > 0) _bonLines.AddChild(PfandTheme.Text("Kronkorken:", 20, Palette.GoodText));
        foreach (var kv in counted)
        {
            bool isNew = GameState.I.Caps.TryGetValue(kv.Key, out var n) && n == kv.Value;
            string times = kv.Value > 1 ? $"{kv.Value}× " : "";
            AddBonLine("+ " + times + Capitalize(CapData.All[kv.Key].Name), isNew ? "NEU!" : "", Palette.GoodText);
        }
    }

    void ClearBon()
    {
        foreach (var c in _bonLines.GetChildren()) c.QueueFree();
    }

    void AddBonLine(string left, string right, Color color, bool bold = false)
    {
        var row = new HBoxContainer();
        var l = PfandTheme.Text(left, bold ? 24 : 20, color);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.ClipText = true;
        row.AddChild(l);
        var r = PfandTheme.Text(right, bold ? 24 : 20, color);
        r.HorizontalAlignment = HorizontalAlignment.Right;
        row.AddChild(r);
        _bonLines.AddChild(row);
    }

    static string Format(double v) => GameState.Euro(v).Replace("€ ", "");

    static string Capitalize(string s) => s.Length == 0 ? s : s[0] + s.Substring(1).ToLowerInvariant();
}

/// <summary>Strichcode unten auf dem Bon (fest, sieht nur aus wie einer).</summary>
public partial class Barcode : Control
{
    public Barcode() { CustomMinimumSize = new Vector2(0, 26); MouseFilter = MouseFilterEnum.Ignore; }

    public override void _Draw()
    {
        int[] w = { 2, 1, 1, 3, 1, 2, 2, 1, 3, 1, 1, 2, 1, 1, 3, 2, 1, 2, 1, 3, 1, 1, 2, 1, 2, 3, 1, 1, 2, 1, 3, 1, 2, 1 };
        float total = 0;
        foreach (var k in w) total += k * 2;
        float x = Mathf.Round((Size.X - total) / 2), h = Size.Y - 6;
        for (int i = 0; i < w.Length; i++)
        {
            if (i % 2 == 0) DrawRect(new Rect2(x, 4, w[i] * 2, h), Wood.Print);
            x += w[i] * 2;
        }
    }
}

/// <summary>
/// Raster der Taschenplätze mit kleinen Flaschen. Die Fläche ist fest begrenzt:
/// wird die Tasche größer, werden die Plätze kleiner, statt die Spalte zu verlängern.
/// </summary>
public partial class BagGrid : Control
{
    const int Cols = 6, Slot = 26, Gap = 4, MaxRows = 8;
    const int BoxW = Cols * (Slot + Gap) - Gap, BoxH = MaxRows * (Slot + Gap) - Gap;

    /// <summary>Größter Platz, bei dem alle Plätze in die Fläche passen.</summary>
    static (int cols, int slot, int gap) Layout(int cap)
    {
        for (int slot = Slot; slot > 8; slot--)
        {
            int gap = Math.Max(2, (int)Mathf.Round(slot * Gap / (float)Slot));
            int cols = (BoxW + gap) / (slot + gap);
            int rows = (cap + cols - 1) / cols;
            if (rows * (slot + gap) - gap <= BoxH) return (cols, slot, gap);
        }
        return ((BoxW + 2) / 10, 8, 2);
    }

    public void UpdateMinSize()
    {
        int cap = GameState.I.BagCapacity;
        var (cols, slot, gap) = Layout(cap);
        int rows = (cap + cols - 1) / cols;
        CustomMinimumSize = new Vector2(BoxW, rows * (slot + gap) - gap);
    }

    public override void _Ready() => UpdateMinSize();

    public override void _Draw()
    {
        var gs = GameState.I;
        var (cols, slot, gap) = Layout(gs.BagCapacity);
        int inset = Math.Max(2, slot * 3 / Slot);
        float offsetX = Mathf.Floor((Size.X - (cols * (slot + gap) - gap)) / 2);
        for (int i = 0; i < gs.BagCapacity; i++)
        {
            var pos = new Vector2(offsetX + i % cols * (slot + gap), i / cols * (slot + gap));
            var r = new Rect2(pos, slot, slot);
            DrawRect(r, Wood.SlotEdge);
            DrawRect(r.Grow(-inset), Wood.Slot);
            DrawRect(new Rect2(r.Position.X + inset, r.End.Y - inset * 2, r.Size.X - inset * 2, inset), Wood.SlotLow);
            if (i < gs.Bag.Count)
                Sprites.Bottle(this, r.GetCenter(), gs.Bag[i], 0, i, 0.7f * slot / Slot);
        }
    }
}
