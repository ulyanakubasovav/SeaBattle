using System.Drawing;

namespace SeaBattle;

public static class NamePrompt
{
    public static string? Ask(IWin32Window owner, string title, string text)
    {
        using var f = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(320, 110),
            MaximizeBox = false,
            MinimizeBox = false
        };
        var label = new Label { Text = text, Left = 12, Top = 12, Width = 296 };
        var box = new TextBox { Left = 12, Top = 38, Width = 296, MaxLength = 20, Text = "Игрок" };
        var ok = new Button { Text = "OK", Left = 152, Top = 72, Width = 75, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Отмена", Left = 233, Top = 72, Width = 75, DialogResult = DialogResult.Cancel };
        f.Controls.AddRange(new Control[] { label, box, ok, cancel });
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        return f.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
    }
}

public sealed class RecordsForm : Form
{
    public RecordsForm(IEnumerable<RecordEntry> entries)
    {
        Text = "Таблица рекордов";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(480, 320);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        list.Columns.Add("№", 40);
        list.Columns.Add("Игрок", 150);
        list.Columns.Add("Выстрелов", 80);
        list.Columns.Add("Время, с", 70);
        list.Columns.Add("Дата", 120);

        int n = 1;
        foreach (var e in entries)
            list.Items.Add(new ListViewItem(new[]
            {
                n++.ToString(), e.Name, e.Shots.ToString(),
                e.Seconds.ToString("F1"), e.Date.ToString("dd.MM.yyyy HH:mm")
            }));
        Controls.Add(list);
    }
}
