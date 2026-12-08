using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Life.Cli;

/// <summary>The headless run: parses the command line, computes the inputs in parallel, reports.</summary>
public static class App
{
    public const int Success = 0;
    public const int SomeFailed = 1;
    public const int BadUsage = 2;
    public const int Interrupted = 130;

    public static int Run(
        IReadOnlyList<string> args,
        TextWriter output,
        TextWriter errors,
        CancellationToken cancellationToken = default)
    {
        if (args.Count == 0)
        {
            errors.WriteLine(Options.Usage);
            return BadUsage;
        }
        if (args[0] == DigitsCommand.Name) return DigitsCommand.Run([.. args.Skip(1)], output, errors);
        if (!Options.TryParse(args, out var options, out var error))
        {
            errors.WriteLine($"error: {error}");
            errors.WriteLine("Run with --help to see the options.");
            return BadUsage;
        }
        if (options.Help)
        {
            output.WriteLine(Options.Usage);
            return Success;
        }
        if (!InputResolver.TryResolve(options, out var plans, out error))
        {
            errors.WriteLine($"error: {error}");
            return BadUsage;
        }

        var results = new JobResult[plans.Count];
        var report = new object();
        Parallel.For(0, plans.Count, new ParallelOptions { MaxDegreeOfParallelism = options.Jobs }, i =>
        {
            var result = Job.Run(plans[i], options, cancellationToken);
            results[i] = result;
            lock (report)
            {
                (result.Stop == Job.Failed ? errors : output).WriteLine(Summary.Line(result));
            }
        });

        var exitCode = cancellationToken.IsCancellationRequested ? Interrupted
            : results.Any(result => result.Stop == Job.Failed) ? SomeFailed
            : Success;

        if (options.SummaryPath != null)
        {
            try
            {
                Summary.Write(options.SummaryPath, results);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                errors.WriteLine($"error: cannot write the summary '{options.SummaryPath}': {e.Message}");
                if (exitCode == Success) exitCode = SomeFailed;
            }
        }
        return exitCode;
    }
}
