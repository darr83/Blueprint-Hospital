using System;
using Godot;

namespace BlueprintHospital.UI;

/// <summary>A small "are you sure?" box: a title, a sentence, and a row of choices ending with Cancel.</summary>
public partial class ConfirmPanel : ModalPanel
{
    /// <summary>The choice buttons, in order (Cancel is not included).</summary>
    public Button[] Choices { get; private set; } = Array.Empty<Button>();

    public static ConfirmPanel Create(string title, string message, params (string Text, Action Act)[] choices)
    {
        var panel = new ConfirmPanel();
        panel.Content.AddChild(UiStyle.Heading(title));
        var body = UiStyle.Body(message);
        body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.CustomMinimumSize = new Vector2(440, 0);
        panel.Content.AddChild(body);

        var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        buttons.AddThemeConstantOverride("separation", 10);
        buttons.AddChild(UiStyle.SecondaryButton("Cancel", panel.Close, 110));
        var made = new Button[choices.Length];
        for (var i = choices.Length - 1; i >= 0; i--)
        {
            var (text, act) = choices[i];
            void Choose()
            {
                panel.Close();
                act();
            }

            // The first choice is the main (blue) one; the rest are plain.
            made[i] = i == 0 ? UiStyle.Button(text, Choose) : UiStyle.SecondaryButton(text, Choose);
        }

        for (var i = choices.Length - 1; i >= 0; i--)
        {
            buttons.AddChild(made[i]);
        }

        panel.Content.AddChild(buttons);
        panel.Choices = made;
        return panel;
    }
}
