using System;
using System.Globalization;
using System.Threading;

namespace Life.Cli;

internal static class Program
{
    private static int Main(string[] args)
    {
        // The tool speaks English: keep the messages of Life.Core in English on any machine.
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        using var cancellation = new CancellationTokenSource();
        // Ctrl+C stops the runs where they are; the states reached are still written.
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };
        return App.Run(args, Console.Out, Console.Error, cancellation.Token);
    }
}
