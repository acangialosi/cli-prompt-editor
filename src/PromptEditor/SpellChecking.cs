using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace PromptEditor;

internal sealed record SpellingIssue(int Start, int Length, IReadOnlyList<string> Suggestions);

internal interface ISpellingService : IDisposable
{
    string Language { get; }
    SpellingIssue? Check(string text);
}

internal static class SpellingText
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation().Build();

    public static string Prose(string source)
    {
        var text = source.ToCharArray();
        void Hide(int start, int end)
        {
            for (var i = Math.Max(0, start); i <= end && i < text.Length; i++)
                if (text[i] != '\n')
                    text[i] = ' ';
        }

        foreach (var node in Markdig.Markdown.Parse(source, Pipeline).Descendants())
        {
            if (node is CodeBlock or CodeInline or HtmlBlock or HtmlInline or AutolinkInline)
                Hide(node.Span.Start, node.Span.End);
            else if (node is LinkInline link)
            {
                if (link.IsImage || link.IsAutoLink || link.FirstChild is null || link.LastChild is null)
                    Hide(link.Span.Start, link.Span.End);
                else
                {
                    Hide(link.Span.Start, link.FirstChild.Span.Start - 1);
                    Hide(link.LastChild.Span.End + 1, link.Span.End);
                }
            }
        }
        foreach (Match match in Regex.Matches(source, """@"[^"\r\n]*"|(?:https?://|www\.)[^\s<>]+"""))
            Hide(match.Index, match.Index + match.Length - 1);
        return new string(text);
    }
}

internal sealed class WindowsSpellingService : ISpellingService
{
    private readonly ISpellChecker checker;
    public string Language { get; }

    public WindowsSpellingService() : this(CultureInfo.CurrentCulture.Name) { }

    internal WindowsSpellingService(string language)
    {
        var type = Type.GetTypeFromCLSID(new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC"), true)!;
        var factory = (ISpellCheckerFactory)Activator.CreateInstance(type)!;
        try
        {
            if (!factory.IsSupported(language))
                throw new NotSupportedException(
                    $"Windows has no spelling dictionary for {language}. Install its Basic typing language feature in Windows Settings.");
            checker = factory.CreateSpellChecker(language);
            Language = checker.GetLanguageTag();
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    public SpellingIssue? Check(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var errors = checker.Check(text);
        try
        {
            var error = errors.Next();
            if (error is null)
                return null;
            try
            {
                var start = checked((int)error.GetStartIndex());
                var length = checked((int)error.GetLength());
                var suggestions = new List<string>();
                switch (error.GetCorrectiveAction())
                {
                    case 2:
                        suggestions.Add(error.GetReplacement());
                        break;
                    case 3:
                        suggestions.Add("");
                        break;
                    default:
                        var values = checker.Suggest(text.Substring(start, length));
                        try
                        {
                            var value = new string[1];
                            int result;
                            while ((result = values.Next(1, value, 0)) == 0)
                                suggestions.Add(value[0]);
                            Marshal.ThrowExceptionForHR(result);
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(values);
                        }
                        break;
                }
                return new SpellingIssue(start, length, suggestions);
            }
            finally
            {
                Marshal.ReleaseComObject(error);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(errors);
        }
    }

    public void Dispose() => Marshal.ReleaseComObject(checker);

    // Only the leading slots used here are declared; order follows spellcheck.h.
    [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellCheckerFactory
    {
        IEnumString GetSupportedLanguages();
        [return: MarshalAs(UnmanagedType.Bool)]
        bool IsSupported([MarshalAs(UnmanagedType.LPWStr)] string language);
        ISpellChecker CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string language);
    }

    [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellChecker
    {
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetLanguageTag();
        IEnumSpellingError Check([MarshalAs(UnmanagedType.LPWStr)] string text);
        IEnumString Suggest([MarshalAs(UnmanagedType.LPWStr)] string word);
    }

    [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumSpellingError
    {
        ISpellingError? Next();
    }

    [ComImport, Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISpellingError
    {
        uint GetStartIndex();
        uint GetLength();
        int GetCorrectiveAction();
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetReplacement();
    }
}
