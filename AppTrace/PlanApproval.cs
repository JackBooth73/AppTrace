using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AppTrace;

internal static class PlanApproval
{
	internal static bool IsResultPath(string path)
	{
		try
		{
			string full = Path.GetFullPath(path);
			return string.Equals(Path.GetDirectoryName(full), Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
				&& Regex.IsMatch(Path.GetFileName(full), @"^apptrace_(result|checkup|pkg)_[0-9a-f]{32}\.txt$", RegexOptions.IgnoreCase)
				&& !File.Exists(full) && !Directory.Exists(full);
		}
		catch { return false; }
	}

	internal static bool Confirm(string[] lines)
	{
		using Form form = new Form
		{
			Text = "确认管理员清理计划 · 溯净",
			StartPosition = FormStartPosition.CenterScreen,
			ClientSize = new Size(740, 480),
			MinimizeBox = false,
			MaximizeBox = false
		};
		Label label = new Label { Text = "管理员进程将执行以下操作。请核对所有目标，取消可停止执行。", Dock = DockStyle.Top, Height = 38, Padding = new Padding(8) };
		TextBox details = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Text = string.Join(Environment.NewLine, lines) };
		Panel footer = new Panel { Dock = DockStyle.Bottom, Height = 48 };
		Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Size = new Size(90, 30), Location = new Point(530, 8) };
		Button confirm = new Button { Text = "执行清理", DialogResult = DialogResult.OK, Size = new Size(100, 30), Location = new Point(630, 8) };
		footer.Controls.Add(cancel);
		footer.Controls.Add(confirm);
		form.Controls.Add(details);
		form.Controls.Add(footer);
		form.Controls.Add(label);
		form.CancelButton = cancel;
		form.ActiveControl = cancel;
		return form.ShowDialog() == DialogResult.OK;
	}
}
