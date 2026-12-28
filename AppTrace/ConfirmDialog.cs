using System;
using System.Drawing;
using System.Windows.Forms;

namespace AppTrace;

public interface IWheelView
{
	void DoWheel(int delta);
}

/// <summary>通用确认框：标题 + 说明 + 取消 / 确定（危险操作确定按钮为红色）。</summary>
public class ConfirmDialog : GlassForm
{
	public ConfirmDialog(string title, string message, string okText = "确定", bool danger = false)
	{
		Text = title + " — 溯净";
		ClientSize = new Size(560, 280);
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		BackColor = Theme.Bg;
		ForeColor = Theme.Text;
		Font = Theme.F("Microsoft YaHei UI", 9.5f);
		GlassLabel value = new GlassLabel
		{
			Text = title,
			Font = Theme.F("Microsoft YaHei UI", 12.5f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(24, 18)
		};
		GlassLabel value2 = new GlassLabel
		{
			Wrap = true,
			Text = message ?? "",
			Font = Theme.F("Microsoft YaHei UI", 9.5f),
			ForeColor = Theme.SubText,
			AutoSize = false,
			Location = new Point(26, 62),
			Size = new Size(ClientSize.Width - 52, ClientSize.Height - 62 - 74)
		};
		RButton cancel = new RButton
		{
			Text = "取消",
			Size = new Size(96, 40),
			Location = new Point(ClientSize.Width - 22 - 110 - 10 - 96, ClientSize.Height - 58),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Theme.Border,
			DialogResult = DialogResult.Cancel
		};
		RButton ok = new RButton
		{
			Text = okText,
			Size = new Size(110, 40),
			Location = new Point(ClientSize.Width - 22 - 110, ClientSize.Height - 58),
			Fill = (danger ? Theme.Danger : Theme.Primary),
			FillHover = (danger ? Theme.DangerHover : Theme.PrimaryHover),
			TextCol = Color.White,
			BorderCol = Color.Empty,
			DialogResult = DialogResult.OK
		};
		Controls.Add(value);
		Controls.Add(value2);
		Controls.Add(cancel);
		Controls.Add(ok);
		AcceptButton = ok;
		CancelButton = cancel;
	}

	public static bool Ask(IWin32Window owner, string title, string message, string okText = "确定", bool danger = false)
	{
		using ConfirmDialog confirmDialog = new ConfirmDialog(title, message, okText, danger);
		return confirmDialog.ShowDialog(owner) == DialogResult.OK;
	}
}