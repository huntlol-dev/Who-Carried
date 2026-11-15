using WhoCarried.Tests;
using WhoCarried.Tests.Referee;

// "referee" (exactly, lowercase) prints the open-ground report; anything else is a test filter.
if (args.Length > 0 && string.Equals(args[0], "referee", StringComparison.Ordinal))
{
    Report.Run(Console.Out);
    return 0;
}

return TestRunner.RunAll(typeof(TestRunner).Assembly, args.Length > 0 ? args[0] : null);
