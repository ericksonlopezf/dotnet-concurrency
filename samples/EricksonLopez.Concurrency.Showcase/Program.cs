// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using EricksonLopez.Concurrency.Showcase.Levels;

namespace EricksonLopez.Concurrency.Showcase;

public static class Program
{
    private static readonly ILevel[] s_levels =
    [
        new Level00_Conceptual(),
        new Level01_QuickStart(),
        new Level02_FullConfiguration(),
        new Level03_RealWorldUseCases(),
        new Level04_AdvancedIntegration(),
        new Level05_ProcessingAndConcurrency(),
        new Level06_ErrorHandlingAndClassification(),
        new Level07_ScalabilityAndThroughput(),
        new Level08_CustomizationAndExtensibility(),
        new Level09_SpecializedTokensAndLocking(),
        new Level10_EnterpriseArchitecture(),
        new Level11_ComprehensiveApiCoverageDemo()
    ];

    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        if (!Console.IsOutputRedirected && args.Contains("--clear", StringComparer.OrdinalIgnoreCase))
        {
            Console.Clear();
        }

        PrintBanner();

        bool forceAll = args.Contains("--all", StringComparer.OrdinalIgnoreCase)
            || args.Contains("-a", StringComparer.OrdinalIgnoreCase)
            || args.Contains("--run-all", StringComparer.OrdinalIgnoreCase);

        bool runInteractive = !forceAll && (args.Contains("--menu", StringComparer.OrdinalIgnoreCase)
            || args.Contains("-i", StringComparer.OrdinalIgnoreCase));

        if (forceAll || !runInteractive || Console.IsInputRedirected || !Environment.UserInteractive)
        {
            Console.WriteLine("Executing full Progressive Showcase suite (Levels 00 to 11)...\n");
            return await RunAllLevelsAsync().ConfigureAwait(false);
        }

        while (true)
        {
            Console.WriteLine("\nSelect the level you wish to execute:");
            foreach (ILevel level in s_levels)
            {
                Console.WriteLine($" [{level.LevelNumber,2}] Level {level.LevelNumber:D2}: {level.Title}");
            }

            Console.WriteLine("  [A] Run ALL levels sequentially");
            Console.WriteLine("  [Q] Quit");
            Console.Write("\nOption: ");

            string? input = Console.ReadLine()?.Trim().ToUpperInvariant();

            if (input is null or "Q")
            {
                break;
            }

            if (input == "A")
            {
                int exitCode = await RunAllLevelsAsync().ConfigureAwait(false);
                if (exitCode != 0)
                {
                    return exitCode;
                }

                continue;
            }

            if (int.TryParse(input, NumberStyles.Integer, CultureInfo.InvariantCulture, out int selectedNumber))
            {
                ILevel? selectedLevel = s_levels.FirstOrDefault(l => l.LevelNumber == selectedNumber);
                if (selectedLevel is not null)
                {
                    try
                    {
                        await selectedLevel.RunAsync().ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"\n[ERROR] An exception occurred during level execution:\n{ex}");
                        Console.ResetColor();
                    }

                    continue;
                }
            }

            Console.WriteLine("Invalid option. Please try again.");
        }

        return 0;
    }

    private static async Task<int> RunAllLevelsAsync()
    {
        long suiteStart = Stopwatch.GetTimestamp();

        try
        {
            foreach (ILevel level in s_levels)
            {
                long levelStart = Stopwatch.GetTimestamp();
                await level.RunAsync().ConfigureAwait(false);
                TimeSpan levelElapsed = Stopwatch.GetElapsedTime(levelStart);
                Console.WriteLine($"[TIMING] Level {level.LevelNumber:D2} ({level.Title}) completed in {levelElapsed.TotalMilliseconds:F2} ms.");
            }

            TimeSpan totalElapsed = Stopwatch.GetElapsedTime(suiteStart);
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("\n===============================================================================");
            Console.WriteLine($" ALL {s_levels.Length} SHOWCASE LEVELS EXECUTED SUCCESSFULLY in {totalElapsed.TotalMilliseconds:F2} ms.");
            Console.WriteLine("===============================================================================");
            Console.ResetColor();
            return 0;
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n[FATAL] Showcase suite aborted with unhandled exception:\n{ex}");
            Console.ResetColor();
            return 1;
        }
    }

    private static void PrintBanner()
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine(@"
╔═══════════════════════════════════════════════════════════════════════════════╗
║                   ERICKSONLOPEZ.CONCURRENCY SHOWCASE                          ║
║         Official Reference Implementation and Executable Documentation        ║
╚═══════════════════════════════════════════════════════════════════════════════╝");
        Console.ResetColor();
    }
}
