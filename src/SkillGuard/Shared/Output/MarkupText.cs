namespace SkillGuard.Shared.Output;

public static class MarkupText
{
    // in XenoAtom markup `[` and `]` are doubled. only for text concatenated into markup: the interpolated
    // WriteMarkup overloads already escape their holes, and escaping twice prints [[x]].
    // control bytes are cleaned here too, so raw user text never reaches the terminal
    public static string Escape(string text) =>
        ControlChars.Clean(text).Replace("[", "[[", StringComparison.Ordinal).Replace("]", "]]", StringComparison.Ordinal);
}
