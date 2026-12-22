using System.Text;
using Godot;
using Godot.Collections;

namespace BlueprintHospital.UI;

/// <summary>
/// Who and what made the game, and the licence notices that ship with it: the Godot engine's own licence and the
/// third-party parts inside it (which its MIT licence asks every released game to show), and the Inter font's
/// Open Font License.
/// </summary>
public partial class CreditsPanel : ModalPanel
{
    private const string InterLicencePath = "res://Fonts/Inter-LICENSE.txt";

    public CreditsPanel()
    {
        Content.AddChild(UiStyle.Heading("Credits"));

        var text = new RichTextLabel
        {
            BbcodeEnabled = true,
            CustomMinimumSize = new Vector2(760, 560),
            ScrollActive = true,
            SelectionEnabled = true,
            FocusMode = FocusModeEnum.Click,
        };
        text.AddThemeFontSizeOverride("normal_font_size", 14);
        text.AddThemeFontSizeOverride("bold_font_size", 15);
        text.AddThemeColorOverride("default_color", UiStyle.TextDark);
        text.Text = Build();
        Content.AddChild(text);
        Text = text;

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddChild(UiStyle.Button("Close", Close, 120));
        Content.AddChild(buttons);
    }

    /// <summary>The scrolling credits text.</summary>
    public RichTextLabel Text { get; }

    private static string Build()
    {
        var b = new StringBuilder();
        b.Append("[b]Blueprint Hospital[/b]  ·  version ").Append(ProjectSettings.GetSetting("application/config/version")).Append("\n\n");
        b.Append("[b]Game design[/b]\nDarren\n\n");
        b.Append("[b]Programming, art and sound production[/b]\nMade with Claude Code\n\n");
        b.Append("[b]Typeface[/b]\nInter, by Rasmus Andersson and the Inter project authors (SIL Open Font License 1.1, below)\n\n");
        b.Append("[b]Ambulance model[/b]\nBased on a model by Kenney (kenney.nl), CC0 public domain\n\n");
        b.Append("[b]Sound effects and announcements[/b]\nGenerated with ElevenLabs\n\n");
        b.Append("[b]Medical content[/b]\nInformed by UK clinical practice. This is a game, not clinical guidance: always follow your own clinician's advice.\n\n");
        b.Append("Blueprint Hospital is not connected with or endorsed by the NHS.\n\n");

        b.Append("[b]Made with the Godot Engine[/b] (godotengine.org)\n");
        b.Append(Escape(Engine.GetLicenseText())).Append("\n\n");

        b.Append("[b]Third-party parts of the Godot Engine[/b]\n");
        foreach (var entry in Engine.GetCopyrightInfo())
        {
            var name = entry["name"].AsString();
            var lines = new StringBuilder();
            foreach (var part in entry["parts"].AsGodotArray<Dictionary>())
            {
                foreach (var copyright in part["copyright"].AsStringArray())
                {
                    lines.Append("  © ").Append(copyright).Append('\n');
                }

                lines.Append("  Licence: ").Append(part["license"].AsString()).Append('\n');
            }

            b.Append(Escape(name)).Append('\n').Append(Escape(lines.ToString()));
        }

        b.Append("\n[b]Licence texts[/b]\n");
        var licences = Engine.GetLicenseInfo();
        foreach (var key in licences.Keys)
        {
            b.Append("[b]").Append(Escape(key.AsString())).Append("[/b]\n").Append(Escape(licences[key].AsString())).Append("\n\n");
        }

        if (FileAccess.FileExists(InterLicencePath))
        {
            b.Append("[b]Inter font licence[/b]\n").Append(Escape(FileAccess.GetFileAsString(InterLicencePath))).Append('\n');
        }

        return b.ToString();
    }

    /// <summary>Stops square brackets in licence text being read as formatting.</summary>
    private static string Escape(string text) => text.Replace("[", "[lb]");
}
