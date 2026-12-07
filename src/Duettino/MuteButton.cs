using Duettino.Engine;
using Duettino.Resources;

namespace Duettino;

/// <summary>
/// A Source's "Don't record" toggle: pressed, the Source is left out of the Recording, as silence, while its capture,
/// the call and Windows carry on as usual. Its pressed look, its label and the checked state screen readers announce
/// all say which way it is. The window lets it be pressed only while a Recording runs, and unpresses it at each Record.
/// </summary>
sealed class MuteButton : CheckBox
{
    public MuteButton(Source source)
    {
        Source = source;
        Appearance = Appearance.Button;
        AutoSize = true;
        FlatStyle = FlatStyle.System;
        Anchor = AnchorStyles.Left;
        Enabled = false;
        AccessibleDescription = source == Source.Input ? Strings.InputMuteTip : Strings.OutputMuteTip;
        ShowState();
    }

    public Source Source { get; }

    string RecordedText => Source == Source.Input ? Strings.DontRecordInputButton : Strings.DontRecordOutputButton;

    string NotRecordedText => Source == Source.Input ? Strings.InputNotRecordedButton : Strings.OutputNotRecordedButton;

    /// <summary>
    /// As wide as the longer of its two labels whichever it shows, so pressing it doesn't resize the window under
    /// the pointer.
    /// </summary>
    public override Size GetPreferredSize(Size proposedSize)
    {
        var size = base.GetPreferredSize(proposedSize);
        int widest = Math.Max(TextWidth(RecordedText), TextWidth(NotRecordedText));
        return size with { Width = size.Width + widest - TextWidth(Text) };
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        ShowState();
        base.OnCheckedChanged(e);
    }

    void ShowState() => Text = Checked ? NotRecordedText : RecordedText;

    int TextWidth(string text) => TextRenderer.MeasureText(text, Font).Width;
}
