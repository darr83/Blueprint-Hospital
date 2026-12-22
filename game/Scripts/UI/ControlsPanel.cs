using Godot;

namespace BlueprintHospital.UI;

/// <summary>Every key and mouse control in the game, on one page (F1, or Controls on the pause menu).</summary>
public partial class ControlsPanel : ModalPanel
{
    /// <summary>The sections of the page: a heading and its (keys, what they do) rows.</summary>
    public static readonly (string Heading, (string Keys, string Action)[] Rows)[] Sections =
    {
        ("Camera", new[]
        {
            ("W A S D / arrow keys", "Move the camera"),
            ("Mouse wheel", "Zoom in and out"),
            ("Middle mouse drag", "Drag the view"),
            ("Q / E", "Turn the view"),
            ("Page Up / Page Down", "Show the floor above or below"),
            ("X", "Lower or raise the walls"),
        }),
        ("Time", new[]
        {
            ("Space", "Pause or carry on"),
            ("1 / 2 / 3 / 4", "Normal, fast, very fast, fastest"),
        }),
        ("Building", new[]
        {
            ("B", "Switch between Play and Build"),
            ("Left drag", "Draw a room or corridor to size"),
            ("Z", "Turn the door wall, desk, chair or decoration"),
            ("Right click", "Cancel what you are placing"),
            ("G", "Show or hide the building grid"),
        }),
        ("Panels", new[]
        {
            ("H", "Recruitment"),
            ("T", "Staff rota"),
            ("P", "Patients and staff lists"),
            ("F", "Finances"),
            ("I", "Statistics"),
            ("C", "Clinics"),
            ("U", "Surgery"),
            ("K", "Calendar"),
            ("J", "Illness journal"),
            ("L", "Patient feedback"),
            ("O", "Be A Doctor"),
            ("R", "Show everyone's walking routes"),
        }),
        ("Be A Doctor", new[]
        {
            ("W A S D + mouse", "Walk and look (3D)"),
            ("E", "Start the job in front of you"),
            ("G", "Walk to the next job"),
            ("H", "Hint"),
            ("Tab", "Free the mouse pointer (3D)"),
            ("Esc", "Back to running the hospital"),
        }),
        ("Game", new[]
        {
            ("Esc", "Close a panel, or open the pause menu"),
            ("F5", "Quick save"),
            ("F9", "Load the quick save"),
            ("F1", "This page"),
        }),
    };

    public ControlsPanel()
    {
        Content.AddChild(UiStyle.Heading("Controls"));
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 36);
        Content.AddChild(columns);

        // Three columns of two sections each, so the page fits a 900-pixel-high screen.
        VBoxContainer? column = null;
        for (var i = 0; i < Sections.Length; i++)
        {
            if (i % 2 == 0)
            {
                column = new VBoxContainer { CustomMinimumSize = new Vector2(380, 0) };
                column.AddThemeConstantOverride("separation", 4);
                columns.AddChild(column);
            }

            var (heading, rows) = Sections[i];
            if (i % 2 == 1)
            {
                column!.AddChild(new Control { CustomMinimumSize = new Vector2(0, 12) });
            }

            column!.AddChild(UiStyle.Caption(heading.ToUpperInvariant(), 12));
            foreach (var (keys, action) in rows)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 10);
                var key = new Label { Text = keys, CustomMinimumSize = new Vector2(150, 0), SizeFlagsVertical = SizeFlags.ShrinkBegin };
                key.AddThemeColorOverride("font_color", UiStyle.Blue);
                key.AddThemeFontSizeOverride("font_size", 14);
                var what = new Label { Text = action, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(220, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
                what.AddThemeFontSizeOverride("font_size", 14);
                row.AddChild(key);
                row.AddChild(what);
                column.AddChild(row);
            }
        }

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddChild(UiStyle.Button("Close", Close, 120));
        Content.AddChild(buttons);
    }
}
