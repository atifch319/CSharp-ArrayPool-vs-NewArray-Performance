using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;

namespace ArrayPoolPerformance.Benchmarks;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Any(static arg => string.Equals(arg, "--diagnostics", StringComparison.OrdinalIgnoreCase)))
        {
#if DEBUG
            Console.WriteLine("Diagnostics are running in Debug. Allocation totals include debug overhead. Use -c Release for comparable numbers.");
#endif
            PoolTemperatureDiagnostics.Run();
            return 0;
        }

#if DEBUG
        Console.Error.WriteLine("Benchmarks must be run with: dotnet run -c Release --project benchmarks/ArrayPoolPerformance.Benchmarks");
        return 1;
#else
        BenchmarkSwitcher switcher = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly);
        Summary[] summaries = (args.Length == 0 ? switcher.RunAll() : switcher.Run(args)).ToArray();
        bool failed = summaries.Length == 0
            || summaries.Any(summary => summary.HasCriticalValidationErrors || summary.Reports.Any(report => !report.Success));
        return failed ? 1 : 0;
#endif
    }
}
