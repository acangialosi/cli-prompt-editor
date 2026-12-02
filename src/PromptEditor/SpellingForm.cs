namespace PromptEditor;

internal sealed class SpellingForm : Form
{
    private readonly RichTextBox editor;
    private readonly ISpellingService service;
    private readonly Label current = new() { AutoSize = true, MaximumSize = new Size(440, 0) };
    private readonly TextBox replacement = new() { Dock = DockStyle.Fill, AccessibleName = "Replacement" };
    private readonly ListBox suggestions = new() { Dock = DockStyle.Fill, AccessibleName = "Suggestions" };
    private readonly Button change = new() { Text = "Change", AutoSize = true };
    private readonly Button ignore = new() { Text = "Ignore once", AutoSize = true };
    private SpellingIssue? issue;
    private int offset;

    public SpellingForm(RichTextBox editor, ISpellingService service)
    {
        this.editor = editor;
        this.service = service;
        Text = $"Spelling ({service.Language})";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(480, 350);
        MinimumSize = new Size(480, 350);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 5
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(current, 0, 0);
        layout.Controls.Add(new Label { Text = "Suggestions (or type a replacement):", AutoSize = true }, 0, 1);
        layout.Controls.Add(suggestions, 0, 2);
        layout.Controls.Add(replacement, 0, 3);
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var close = new Button { Text = "Close", DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.AddRange([change, ignore, close]);
        layout.Controls.Add(buttons, 0, 4);
        Controls.Add(layout);
        CancelButton = close;
        AcceptButton = change;
        suggestions.SelectedIndexChanged += (_, _) =>
        {
            if (suggestions.SelectedItem is string value)
                replacement.Text = value;
        };
        change.Click += (_, _) =>
        {
            if (issue is null)
                return;
            editor.Select(issue.Start, issue.Length);
            editor.SelectedText = replacement.Text;
            offset = issue.Start + replacement.Text.Length;
            NextIssue();
        };
        ignore.Click += (_, _) =>
        {
            if (issue is null)
                return;
            offset = issue.Start + issue.Length;
            NextIssue();
        };
        NextIssue();
    }

    private void NextIssue()
    {
        try
        {
            var prose = SpellingText.Prose(editor.Text);
            var next = service.Check(prose[offset..]);
            issue = next is null ? null : next with { Start = next.Start + offset };
            suggestions.Items.Clear();
            change.Enabled = ignore.Enabled = replacement.Enabled = issue is not null;
            if (issue is null)
            {
                current.Text = "Spelling check complete.";
                replacement.Clear();
                return;
            }
            editor.Select(issue.Start, issue.Length);
            editor.ScrollToCaret();
            current.Text = $"Not in dictionary: {editor.SelectedText}";
            foreach (var suggestion in issue.Suggestions)
                suggestions.Items.Add(suggestion);
            replacement.Text = editor.SelectedText;
            if (suggestions.Items.Count > 0)
                suggestions.SelectedIndex = 0;
        }
        catch (System.Runtime.InteropServices.COMException error)
        {
            issue = null;
            change.Enabled = ignore.Enabled = replacement.Enabled = false;
            current.Text = $"Windows could not check spelling: {error.Message}";
        }
    }
}
