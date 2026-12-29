using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AppTrace;

/// <summary>编辑「永不删除」保护名单：路径（支持通配符）与进程名。</summary>
public class ProtectListDialog : BorderlessDialog
{
	private readonly TextBox _paths;

	private readonly TextBox _procs;

	public ProtectListDialog()
	{
		Text = "保护名单 — 溯净";
		ClientSize = new Size(680, 560);
		MinimumSize = new Size(560, 460);
		StartPosition = FormStartPosition.CenterParent;
		BackColor = Theme.Bg;
		ForeColor = Theme.Text;
		Font = Theme.F("Microsoft YaHei UI", 9.5f);
		ShowInTaskbar = false;
		MaximizeBox = false;
		MinimizeBox = false;
		Label value = new GlassLabel
		{
			Text = "保护名单（永不删除）",
			Font = Theme.F("Microsoft YaHei UI", 12.5f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(24, 16)
		};
		Label value2 = new GlassLabel
		{
			Wrap = true,
			Text = "每行一条，留空表示不启用。命中的路径不会被删除计划包含，清理 / 卸载 / 体检时会自动跳过；命中的进程不会被「结束占用进程」关闭。\n路径支持通配符 * 和 ?，填文件夹即保护整个目录（含子目录），例如 %USERPROFILE%\\Documents 或 D:\\重要资料\\*。进程名不用写 .exe。",
			Font = Theme.F("Microsoft YaHei UI", 8.5f),
			ForeColor = Theme.SubText,
			AutoSize = false,
			Location = new Point(26, 50),
			Size = new Size(ClientSize.Width - 52, 62),
			Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
		};
		Label value3 = new GlassLabel
		{
			Text = "受保护的路径（每行一条）：",
			Font = Theme.F("Microsoft YaHei UI", 9f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(26, 124)
		};
		GlassCardPanel glassCardPanel = new GlassCardPanel
		{
			Radius = 14,
			BackColor = Theme.Bg,
			Location = new Point(16, 148),
			Size = new Size(ClientSize.Width - 32, 162),
			Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
			Padding = new Padding(14, 12, 10, 10)
		};
		_paths = new TextBox
		{
			Multiline = true,
			BorderStyle = BorderStyle.None,
			BackColor = Theme.FieldBg,
			ForeColor = Theme.Text,
			Font = Theme.F("Consolas", 9.5f),
			Dock = DockStyle.Fill,
			ScrollBars = ScrollBars.Vertical,
			WordWrap = false,
			AcceptsReturn = true
		};
		_paths.Text = string.Join("\r\n", Settings.ProtectPaths.ToArray());
		glassCardPanel.Controls.Add(_paths);
		Label value4 = new GlassLabel
		{
			Text = "受保护的进程名（每行一条）：",
			Font = Theme.F("Microsoft YaHei UI", 9f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(26, 316)
		};
		GlassCardPanel glassCardPanel2 = new GlassCardPanel
		{
			Radius = 14,
			BackColor = Theme.Bg,
			Location = new Point(16, 340),
			Size = new Size(ClientSize.Width - 32, 116),
			Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
			Padding = new Padding(14, 12, 10, 10)
		};
		_procs = new TextBox
		{
			Multiline = true,
			BorderStyle = BorderStyle.None,
			BackColor = Theme.FieldBg,
			ForeColor = Theme.Text,
			Font = Theme.F("Consolas", 9.5f),
			Dock = DockStyle.Fill,
			ScrollBars = ScrollBars.Vertical,
			WordWrap = false,
			AcceptsReturn = true
		};
		_procs.Text = string.Join("\r\n", Settings.ProtectProcesses.ToArray());
		glassCardPanel2.Controls.Add(_procs);
		RButton cancel = new RButton
		{
			Text = "取消",
			Size = new Size(92, 40),
			Location = new Point(ClientSize.Width - 22 - 110 - 10 - 92, ClientSize.Height - 56),
			Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Theme.Border,
			DialogResult = DialogResult.Cancel
		};
		RButton save = new RButton
		{
			Text = "保存",
			Size = new Size(110, 40),
			Location = new Point(ClientSize.Width - 22 - 110, ClientSize.Height - 56),
			Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
			Fill = Theme.Primary,
			FillHover = Theme.PrimaryHover,
			TextCol = Color.White,
			BorderCol = Color.Empty,
			DialogResult = DialogResult.OK
		};
		save.Click += delegate
		{
			Settings.ProtectPaths = ParseLines(_paths.Text);
			Settings.ProtectProcesses = ParseLines(_procs.Text);
			Settings.Save();
		};
		AttachDialogChrome(value);
		Controls.Add(value);
		Controls.Add(value2);
		Controls.Add(value3);
		Controls.Add(glassCardPanel);
		Controls.Add(value4);
		Controls.Add(glassCardPanel2);
		Controls.Add(cancel);
		Controls.Add(save);
		AcceptButton = save;
		CancelButton = cancel;
	}

	private static List<string> ParseLines(string text)
	{
		List<string> list = new List<string>();
		foreach (string text2 in (text ?? "").Replace("\r\n", "\n").Split('\n'))
		{
			string text3 = text2.Trim();
			if (text3.Length > 0 && !list.Contains(text3))
			{
				list.Add(text3);
			}
		}
		return list;
	}
}