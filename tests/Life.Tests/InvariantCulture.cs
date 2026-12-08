using System.Globalization;
using System.Runtime.CompilerServices;

namespace Life.Tests;

/// <summary>
/// Messages of Life.Core follow the UI language; the tests check them in English,
/// whatever the language of the machine they run on.
/// </summary>
internal static class InvariantCulture
{
    [ModuleInitializer]
    internal static void Set()
    {
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
    }
}
