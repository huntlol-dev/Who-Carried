using WhoCarried.Tests;
using WhoCarried.Tests.Referee;

if (args.Length > 0 && string.Equals(args[0], "referee", StringComparison.Ordinal))
{
    Report.Run(Console.Out);
    return 0;
}

if (args.Length > 0 && string.Equals(args[0], "comments", StringComparison.Ordinal))
    return WhoCarried.Tests.Comments.CommentCommand.Run(args.Skip(1).ToArray(), Console.Out);

return TestRunner.RunAll(typeof(TestRunner).Assembly, args.Length > 0 ? args[0] : null);
