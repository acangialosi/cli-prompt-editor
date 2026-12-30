using System.Runtime.ExceptionServices;
using Xunit;

namespace PromptEditor.Tests;

// WinForms tests share process-wide framework state and the Windows desktop.
[Collection("Windows UI")]
public sealed class SpellingTests
{
    [Fact]
    public void ProseKeepsOffsetsAndSkipsCodeDestinationsAndAttachments()
    {
        const string source = "# wrng \ud83d\ude80\n`codde` [labell](https://examplle.test)\n" +
            "```cs\ncodde\n```\n    indentedd\n" +
            "\nhttps://examplle.test @\"C:\\synthetic\\screenn.png\" ![altt](imagge.png)\n";
        var prose = SpellingText.Prose(source);
        Assert.Equal(source.Length, prose.Length);
        Assert.Equal(source.IndexOf("wrng", StringComparison.Ordinal), prose.IndexOf("wrng", StringComparison.Ordinal));
        Assert.Equal(source.IndexOf("labell", StringComparison.Ordinal), prose.IndexOf("labell", StringComparison.Ordinal));
        foreach (var excluded in new[] { "codde", "examplle", "indentedd", "screenn", "altt", "imagge" })
            Assert.DoesNotContain(excluded, prose);
        Assert.Equal(source.Count(c => c == '\n'), prose.Count(c => c == '\n'));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReviewChangesOnlyChosenWordsPreservesMarkdownAndSupportsUndo(bool richText) => OnUiThread(() =>
    {
        using var editor = new MarkdownRichTextBox { Text = "**wrng** `wrng` wrng", RichTextMode = richText };
        editor.CreateControl();
        editor.ClearUndo();
        using var service = new FakeSpellingService();
        using var dialog = new SpellingForm(editor, service);
        dialog.Show();
        Assert.Equal("wrng", editor.SelectedText);
        Button(dialog, "Change").PerformClick();
        Assert.Equal("**wrong** `wrng` wrng", editor.Text);
        Assert.Equal("wrng", editor.SelectedText);
        Button(dialog, "Ignore once").PerformClick();
        Assert.Contains(Controls(dialog).OfType<Label>(), label => label.Text == "Spelling check complete.");
        Assert.False(Button(dialog, "Change").Enabled);
        editor.RefreshPresentation();
        editor.Undo();
        Assert.Equal("**wrng** `wrng` wrng", editor.Text);
        editor.Redo();
        Assert.Equal("**wrong** `wrng` wrng", editor.Text);
    });

    [Theory]
    [InlineData("")]
    [InlineData("a longer replacement")]
    public void CustomReplacementsKeepLaterIssueOffsetsCorrect(string replacement) => OnUiThread(() =>
    {
        using var editor = new MarkdownRichTextBox { Text = "wrng and wrng" };
        editor.CreateControl();
        using var service = new FakeSpellingService();
        using var dialog = new SpellingForm(editor, service);
        dialog.Show();
        Controls(dialog).OfType<TextBox>().Single().Text = replacement;
        Button(dialog, "Change").PerformClick();
        Assert.Equal(replacement + " and wrng", editor.Text);
        Assert.Equal(replacement.Length + 5, editor.SelectionStart);
        Assert.Equal("wrng", editor.SelectedText);
    });

    [Fact]
    public void ClosingReviewDoesNotApplySuggestedChanges() => OnUiThread(() =>
    {
        using var editor = new MarkdownRichTextBox { Text = "wrng" };
        editor.CreateControl();
        using var service = new FakeSpellingService();
        using (var dialog = new SpellingForm(editor, service))
            dialog.Close();
        Assert.Equal("wrng", editor.Text);
    });

    [Fact]
    public void WindowsDictionaryFindsSyntheticMisspellingAndSuggestions() => OnUiThread(() =>
    {
        using var service = new WindowsSpellingService("en-US");
        var issue = Assert.IsType<SpellingIssue>(service.Check("hello speling world"));
        Assert.Equal(6, issue.Start);
        Assert.Equal(7, issue.Length);
        Assert.Contains("spelling", issue.Suggestions, StringComparer.OrdinalIgnoreCase);
        Assert.Null(service.Check("hello world"));
        Assert.Null(service.Check(""));
    });

    [Fact]
    public void MissingWindowsDictionaryIsReportedExplicitly() => OnUiThread(() =>
    {
        var error = Assert.Throws<NotSupportedException>(() => new WindowsSpellingService("zz-ZZ"));
        Assert.Contains("Basic typing", error.Message);
    });

    [Fact]
    public void DictionaryFailureIsNotReportedAsSuccessfulCompletion() => OnUiThread(() =>
    {
        using var editor = new MarkdownRichTextBox { Text = "wrng" };
        editor.CreateControl();
        using var service = new FailingSpellingService();
        using var dialog = new SpellingForm(editor, service);
        Assert.Contains(Controls(dialog).OfType<Label>(),
            label => label.Text.Contains("Windows could not check spelling: synthetic failure"));
        Assert.False(Button(dialog, "Change").Enabled);
        Assert.Equal("wrng", editor.Text);
    });

    private sealed class FailingSpellingService : ISpellingService
    {
        public string Language => "en-US";
        public SpellingIssue? Check(string text) =>
            throw new System.Runtime.InteropServices.COMException("synthetic failure");
        public void Dispose() { }
    }

    private sealed class FakeSpellingService : ISpellingService
    {
        public string Language => "en-US";
        public SpellingIssue? Check(string text)
        {
            var start = text.IndexOf("wrng", StringComparison.Ordinal);
            return start < 0 ? null : new SpellingIssue(start, 4, ["wrong"]);
        }
        public void Dispose() { }
    }

    private static Button Button(Control parent, string text) =>
        Controls(parent).OfType<Button>().Single(button => button.Text == text);

    private static IEnumerable<Control> Controls(Control parent) =>
        parent.Controls.Cast<Control>().SelectMany(child => new[] { child }.Concat(Controls(child)));

    private static void OnUiThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Spelling test did not finish.");
        if (failure is not null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
