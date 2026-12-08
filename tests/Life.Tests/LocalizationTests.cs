using System;
using System.Globalization;
using Life.Core;

namespace Life.Tests;

public class LocalizationTests
{
    private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru");

    [Fact]
    public void Messages_InRussian_WhenUiLanguageIsRussian()
    {
        var state = TestField.Of(2, 2).GetState();
        state.Generation = -5;

        var error = InCulture(Russian, () => state.IsValid(out var message) ? null : message);

        Assert.Equal("неверное поколение -5", error);
    }

    [Fact]
    public void ParseErrors_InRussian_WhenUiLanguageIsRussian()
    {
        var exception = InCulture(Russian,
            () => Assert.Throws<FormatException>(() => Rle.ParseFile("x = 3, y = 1, rule = B3/S23\n3o", "a")));

        Assert.Contains("«!»", exception.Message);
    }

    [Fact]
    public void Messages_InEnglish_ForOtherLanguages()
    {
        var state = TestField.Of(2, 2).GetState();
        state.Generation = -5;

        var error = InCulture(CultureInfo.GetCultureInfo("de"), () => state.IsValid(out var message) ? null : message);

        Assert.Equal("invalid generation -5", error);
    }

    [Fact]
    public void WithName_KeepsCells()
    {
        var glider = Presets.Get("glider").Rotate();

        var renamed = glider.WithName("глайдер");

        Assert.Equal("глайдер", renamed.Name);
        Assert.Equal("glider", glider.Name);
        Assert.Equal(glider.AliveCells(), renamed.AliveCells());
    }

    private static T InCulture<T>(CultureInfo culture, Func<T> action)
    {
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = culture;
        try
        {
            return action();
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
