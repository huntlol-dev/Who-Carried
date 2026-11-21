namespace WhoCarried.Tests.Comments;

public static class CommentRatchetTests
{
    [Test]
    public static void NoFileHasMoreCommentLinesThanTheBaseline()
    {
        string root = SourceComments.RepoRoot();
        Dictionary<string, int> allowed = CommentCommand.Allowed(root);
        List<string> over = CommentCommand.Current(root)
            .Where(c => c.Value > allowed.GetValueOrDefault(c.Key))
            .Select(c => $"{c.Key} has {c.Value} comment lines, baseline allows {allowed.GetValueOrDefault(c.Key)}")
            .ToList();
        Check.True(over.Count == 0, "no new comments (see docs/adr/0001-no-code-comments.md): " + string.Join("; ", over));
    }

    [Test]
    public static void TheBaselineIsTight()
    {
        string root = SourceComments.RepoRoot();
        Dictionary<string, int> current = CommentCommand.Current(root);
        List<string> slack = CommentCommand.Allowed(root)
            .Where(a => a.Value > current.GetValueOrDefault(a.Key))
            .Select(a => $"{a.Key} allows {a.Value}, has {current.GetValueOrDefault(a.Key)}")
            .ToList();
        Check.True(slack.Count == 0, "baseline lowered after deleting comments (run: dotnet run --project tests/WhoCarried.Tests -- comments baseline): " + string.Join("; ", slack));
    }

    [Test]
    public static void LexerSkipsSlashesInsideStrings()
    {
        string code = "var a = \"http://x\"; var b = @\"c:\\//\"; var c = $\"{(d ? \"//\" : \"\")}\"; var e = \"\"\"\n// raw\n\"\"\"; char f = '/'; // real\n/* block */ int g;";
        List<CommentSpan> spans = CommentLexer.Find(code);
        Check.Equal(2, spans.Count, "comments found");
        Check.Equal("// real", code[spans[0].Start..spans[0].End], "line comment");
        Check.Equal("/* block */", code[spans[1].Start..spans[1].End], "block comment");
    }

    [Test]
    public static void StripRemovesWholeLineCommentsAndTheGapTheyLeave()
    {
        string code = "class A\n{\n    // why\n\n    int x; // trailing\n    void F() { /* none */ }\n}\n";
        string stripped = SourceComments.Strip("a.cs", code, _ => true);
        Check.Equal("class A\n{\n    int x;\n    void F() { }\n}\n", stripped, "stripped");
    }
}
