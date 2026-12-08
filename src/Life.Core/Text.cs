using System.Globalization;

namespace Life.Core;

/// <summary>Fills in the messages of <see cref="Messages"/>, in the language of <see cref="CultureInfo.CurrentUICulture"/>.</summary>
internal static class Text
{
    public static string Format(string format, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);
}
