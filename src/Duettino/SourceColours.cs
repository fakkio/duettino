using Duettino.Engine;

namespace Duettino;

/// <summary>
/// Each Source's colour, the pair the README and the site give "what you say" and "what you hear":
/// <c>--c1</c> and <c>--c2</c> in <c>site/src/styles/duettino.css</c>. This is the site's light pair, made for a light
/// ground: each keeps 3:1 contrast against the meter's track (<see cref="SystemColors.ControlLight"/>). The site's dark
/// pair (#e67e22, #1abc9c) is for a dark ground, should the window ever follow Windows' dark mode.
/// </summary>
static class SourceColours
{
    static readonly Color Input = ColorTranslator.FromHtml("#d35400"); // orange, what you say
    static readonly Color Output = ColorTranslator.FromHtml("#138d75"); // teal, what you hear

    public static Color For(Source source) => source == Source.Input ? Input : Output;
}
