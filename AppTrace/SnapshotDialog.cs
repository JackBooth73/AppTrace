using System;
using System.Drawing;
using System.Windows.Forms;

namespace AppTrace;

/// <summary>磁盘增长快照对话框：查看历史快照、记录新快照、对比两次快照的增减。</summary>
public class SnapshotDialog : BorderlessDialog
{
	private readonly string _folder;

	private readonly DiskUsageEntry _current;

	private readonly TextBox _box;

	private readonly RButton _btnSnap;

	private readonly RButton _btnClear;

	public SnapshotDialog(string folder, DiskUsageEntry current)
	{
		_folder = folder ?? "";
		_current = current;
		Text = "磁盘增长快照 — 溯净";
		ClientSize = new Size(780, 580);
		MinimumSize = new Size(640, 440);
		StartPosition = FormStartPosition.CenterParent;
		BackColor = Theme.Bg;
		ForeColor = Theme.Text;
		Font = Theme.F("Microsoft YaHei UI", 9.5f);
		ShowInTaskbar = false;
		MinimizeBox = false;
		Label value = new GlassLabel
		{
			Text = "磁盘增长快照",
			Font = Theme.F("Microsoft YaHei UI", 12.5f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(24, 16)
		};
		Label value2 = new GlassLabel
		{
			Text = _folder,
			Font = Theme.F("Microsoft YaHei UI", 8.5f),
			ForeColor = Theme.SubText,
			AutoSize = false,
			Location = new Point(26, 52),
			Size = new Size(ClientSize.Width - 52, 22),
			Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
			AutoEllipsis = true
		};
		GlassCardPanel glassCardPanel = new GlassCardPanel
		{
			Radius = 16,
			BackColor = Theme.Bg,
			Location = new Point(16, 84),
			Size = new Size(ClientSize.Width - 32, ClientSize.Height - 84 - 74),
			Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
			Padding = new Padding(16, 14, 10, 12)
		};
		_box = new TextBox
		{
			Multiline = true,
			ReadOnly = true,
			TabStop = false,
			BorderStyle = BorderStyle.None,
			BackColor = Theme.FieldBg,
			ForeColor = Theme.Text,
			Font = Theme.F("Microsoft YaHei UI", 9.5f),
			Dock = DockStyle.Fill,
			ScrollBars = ScrollBars.Vertical,
			WordWrap = false
		};
		glassCardPanel.Controls.Add(_box);
		_btnSnap = new RButton
		{
			Text = "记录新快照",
			Size = new Size(120, 40),
			Location = new Point(ClientSize.Width - 22 - 104 - 10 - 120 - 10 - 140, ClientSize.Height - 58),
			Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
			Fill = Theme.Primary,
			FillHover = Theme.PrimaryHover,
			TextCol = Color.White,
			BorderCol = Color.Empty,
			Enabled = _current != null
		};
		_btnClear = new RButton
		{
			Text = "清空该文件夹快照",
			Size = new Size(140, 40),
			Location = new Point(ClientSize.Width - 22 - 104 - 10 - 140, ClientSize.Height - 58),
			Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Theme.Border
		};
		RButton close = new RButton
		{
			Text = "关闭",
			Size = new Size(104, 40),
			Location = new Point(ClientSize.Width - 22 - 104, ClientSize.Height - 58),
			Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Theme.Border,
			DialogResult = DialogResult.Cancel
		};
		_btnSnap.Click += delegate
		{
			if (_current == null)
			{
				return;
			}
			string text = SnapshotStore.Save(_current);
			if (text == "")
			{
				Ui.Info(this, "记录失败", "无法写入快照文件", "可以检查数据目录权限：" + SnapshotStore.Dir);
			}
			RefreshText();
		};
		_btnClear.Click += delegate
		{
			_btnClear.Text = SnapshotStore.DeleteAll(_folder);
			RefreshText();
			_btnClear.Text = "清空该文件夹快照";
		};
		AttachDialogChrome(value);
		Controls.Add(value);
		Controls.Add(value2);
		Controls.Add(glassCardPanel);
		Controls.Add(_btnSnap);
		Controls.Add(_btnClear);
		Controls.Add(close);
		CancelButton = close;
		RefreshText();
		if (_current == null)
		{
			_btnSnap.Enabled = false;
		}
	}

	private void RefreshText()
	{
		_box.Text = SnapshotStore.BuildReport(_folder).Replace("\r\n", "\r\n").Replace("\n", "\r\n");
		_box.SelectionStart = 0;
		_box.SelectionLength = 0;
	}
}