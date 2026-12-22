using System.Collections.Generic;
using System.Linq;
using BlueprintHospital.Simulation.Simulation;
using Godot;

namespace BlueprintHospital.UI;

/// <summary>
/// A slim news strip under the top bar: storms and heatwaves on the way, outbreaks going round, the hospital next
/// door on divert. Shows one headline at a time, changing every few seconds; hidden when there is no news.
/// Clicking it opens the Calendar (K).
/// </summary>
public partial class NewsTicker : PanelContainer
{
    /// <summary>Seconds each headline stays up.</summary>
    private const double HeadlineSeconds = 7;

    private readonly Label _tag = new() { Text = "NEWS" };
    private readonly Label _text = new() { ClipText = true, SizeFlagsHorizontal = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
    private HospitalSimulation _sim = null!;
    private IReadOnlyList<string> _news = new List<string>();
    private int _index;
    private double _shown;
    private double _check;

    /// <summary>Clicked: open the Calendar.</summary>
    public event System.Action? Clicked;

    /// <summary>The headline showing now (for the smoke test).</summary>
    public string Headline => _text.Text;

    public void Initialise(HospitalSimulation simulation)
    {
        _sim = simulation;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = "The news. Click for the Calendar and surge actions (K)";
        var style = UiStyle.Box(new Color("#17232E"), 8);
        style.ContentMarginLeft = 6;
        style.ContentMarginRight = 14;
        style.ContentMarginTop = style.ContentMarginBottom = 4;
        AddThemeStyleboxOverride("panel", style);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var tagBox = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var tagStyle = UiStyle.Box(UiStyle.Red, 5);
        tagStyle.ContentMarginLeft = tagStyle.ContentMarginRight = 7;
        tagStyle.ContentMarginTop = tagStyle.ContentMarginBottom = 1;
        tagBox.AddThemeStyleboxOverride("panel", tagStyle);
        _tag.AddThemeColorOverride("font_color", Colors.White);
        _tag.AddThemeFontSizeOverride("font_size", 11);
        tagBox.AddChild(_tag);
        row.AddChild(tagBox);
        _text.AddThemeColorOverride("font_color", Colors.White);
        _text.AddThemeFontSizeOverride("font_size", 14);
        row.AddChild(_text);
        AddChild(row);
        Visible = false;
    }

    private bool _toTop;

    /// <summary>
    /// Fetches the news now instead of at the next check; if it changed (the player just did something
    /// newsworthy, like asking for a divert), the most important headline is shown straight away.
    /// </summary>
    public void Refresh()
    {
        _check = 0;
        _toTop = true;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            Clicked?.Invoke();
            AcceptEvent();
        }
    }

    public override void _Process(double delta)
    {
        if (_sim is null)
        {
            return;
        }

        // Real seconds, so headlines can be read at any game speed.
        _check -= delta;
        _shown += delta;
        if (_check <= 0)
        {
            _check = 2;
            var news = _sim.News();
            var toTop = _toTop;
            _toTop = false;
            if (!news.SequenceEqual(_news))
            {
                var current = _text.Text;
                _news = news;
                var keep = toTop ? -1 : _news.ToList().IndexOf(current);
                _index = keep >= 0 ? keep : 0;
                if (keep < 0)
                {
                    _shown = 0;
                }
            }
        }

        if (_news.Count == 0)
        {
            Visible = false;
            return;
        }

        if (_shown >= HeadlineSeconds)
        {
            _shown = 0;
            _index = (_index + 1) % _news.Count;
        }

        _index = Mathf.Clamp(_index, 0, _news.Count - 1);
        _text.Text = _news[_index];
        _tag.Text = _news.Count > 1 ? $"NEWS {_index + 1}/{_news.Count}" : "NEWS";
        Visible = true;
    }
}
