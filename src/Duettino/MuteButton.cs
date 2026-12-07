using Duettino.Engine;
using Duettino.Resources;

namespace Duettino;

/// <summary>
/// A Source's "Don't record" toggle, shown as an icon: pressed, the Source is left out of the Recording, as silence,
/// while its capture, the call and Windows carry on as usual. A microphone for the Input, a speaker for the Output,
/// struck through while pressed; its pressed look says so too, and so does its name, in words, which screen readers
/// announce with its checked state and the tooltip shows. The window lets it be pressed before a Recording too, to
/// leave its Source out from the start, and unpresses it at Stop.
/// </summary>
/// <remarks>
/// The icons are glyphs of Windows' own icon font, so they stay sharp at any display scaling: Segoe Fluent Icons on
/// Windows 11, Segoe MDL2 Assets, with the same code points, on Windows 10.
/// </remarks>
sealed class MuteButton : CheckBox
{
    const string Microphone = "", MicrophoneOff = "", Speaker = "", SpeakerOff = "";

    static readonly string IconFont =
        FontFamily.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

    public MuteButton(Source source)
    {
        Source = source;
        Appearance = Appearance.Button;
        FlatStyle = FlatStyle.System;
        Font = new Font(IconFont, 12F);
        TextAlign = ContentAlignment.MiddleCenter; // a CheckBox's is MiddleLeft
        AutoSize = true;
        Anchor = AnchorStyles.Left;
        AccessibleDescription = source == Source.Input ? Strings.InputMuteTip : Strings.OutputMuteTip;
        ShowState();
    }

    public Source Source { get; }

    /// <summary>What the tooltip shows: the toggle's name, then what it does.</summary>
    public string ToolTipText => AccessibleName + Environment.NewLine + AccessibleDescription;

    /// <summary>Square, the icon in the middle.</summary>
    public override Size GetPreferredSize(Size proposedSize)
    {
        var size = base.GetPreferredSize(proposedSize);
        int side = Math.Max(size.Width, size.Height);
        return new Size(side, side);
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        ShowState();
        base.OnCheckedChanged(e);
    }

    void ShowState()
    {
        bool input = Source == Source.Input;
        Text = (input, Checked) switch
        {
            (true, false) => Microphone,
            (true, true) => MicrophoneOff,
            (false, false) => Speaker,
            (false, true) => SpeakerOff,
        };
        AccessibleName = (input, Checked) switch
        {
            (true, false) => Strings.DontRecordInputButton,
            (true, true) => Strings.InputNotRecordedButton,
            (false, false) => Strings.DontRecordOutputButton,
            (false, true) => Strings.OutputNotRecordedButton,
        };
    }
}
