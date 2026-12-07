using System.Runtime.InteropServices;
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
/// <para>
/// The icons are glyphs of Windows' own icon font, so they stay sharp at any display scaling: Segoe Fluent Icons on
/// Windows 11, Segoe MDL2 Assets, with the same code points, on Windows 10.
/// </para>
/// <para>
/// The toggle has no font of its own as far as WinForms knows: it keeps the window's, and the icon font, a third
/// larger, goes straight to the native button. A control with a font of its own gets it rescaled by WinForms as soon
/// as Windows announces another DPI, before the window itself moves: the toggles grew on the spot, the window with
/// them, and Win+Right left it zoomed where it was instead of moving it to the next screen. Following the window's
/// font, the icon grows only when the whole window does.
/// </para>
/// </remarks>
sealed class MuteButton : CheckBox
{
    const int WM_SETFONT = 0x0030;
    const string Microphone = "", MicrophoneOff = "", Speaker = "", SpeakerOff = "";

    static readonly string IconFamily =
        FontFamily.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";

    Font iconFont = null!; // set by FollowWindowFont
    nint iconFontHandle;

    public MuteButton(Source source)
    {
        Source = source;
        Appearance = Appearance.Button;
        FlatStyle = FlatStyle.System;
        TextAlign = ContentAlignment.MiddleCenter; // a CheckBox's is MiddleLeft
        AutoSize = true;
        Anchor = AnchorStyles.Left;
        AccessibleDescription = source == Source.Input ? Strings.InputMuteTip : Strings.OutputMuteTip;
        FollowWindowFont();
        ShowState();
    }

    public Source Source { get; }

    /// <summary>What the tooltip shows: the toggle's name, then what it does.</summary>
    public string ToolTipText => AccessibleName + Environment.NewLine + AccessibleDescription;

    /// <summary>The icon's font: a third larger than the window's text, 12 pt beside its 9 pt at 96 DPI.</summary>
    internal Font IconFont => iconFont;

    /// <summary>Square, twice the icon's size, the icon in the middle.</summary>
    public override Size GetPreferredSize(Size proposedSize)
    {
        int side = (int)Math.Round(iconFont.SizeInPoints * 96 / 72 * 2);
        return new Size(side, side);
    }

    /// <summary>The window's font changed (a DPI change, say): the icon's follows.</summary>
    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        FollowWindowFont();
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        ShowState();
        base.OnCheckedChanged(e);
    }

    /// <summary>Whatever font WinForms hands the native button, it draws with the icon's.</summary>
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_SETFONT && iconFontHandle != 0) m.WParam = iconFontHandle;
        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) iconFont.Dispose();
        if (iconFontHandle != 0) DeleteObject(iconFontHandle);
        iconFontHandle = 0;
    }

    void FollowWindowFont()
    {
        float size = Font.Size * 4 / 3;
        if (iconFont is { } current && current.Size == size) return;
        var (oldFont, oldHandle) = (iconFont, iconFontHandle);
        iconFont = new Font(IconFamily, size, Font.Unit);
        iconFontHandle = iconFont.ToHfont();
        if (IsHandleCreated) SendMessage(Handle, WM_SETFONT, iconFontHandle, 1);
        oldFont?.Dispose();
        if (oldHandle != 0) DeleteObject(oldHandle);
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

    [DllImport("user32.dll")]
    static extern nint SendMessage(nint hWnd, int msg, nint wParam, nint lParam);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(nint handle);
}
