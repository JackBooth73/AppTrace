using System;
using System.Drawing;
using System.Windows.Forms;

namespace AppTrace;

public class InfoDialog : GlassForm
{
	public InfoDialog(string title, string summary, string details)
	{
		Text = title + " — 溯净";
		ClientSize = new Size(700, 500);
		MinimumSize = new Size(520, 360);
		StartPosition = FormStartPosition.CenterParent;
		BackColor = Theme.Bg;
		ForeColor = Theme.Text;
		Font = Theme.F("Microsoft YaHei UI", 9.5f);
		ShowInTaskbar = false;
		MinimizeBox = false;
		Label value = new GlassLabel
		{
			Text = title,
			Font = Theme.F("Microsoft YaHei UI", 12.5f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(24, 18)
		};
		Label value2 = new GlassLabel
		{
			Text = (summary ?? ""),
			Font = Theme.F("Microsoft YaHei UI", 9.5f),
			ForeColor = Theme.SubText,
			AutoSize = false,
			Location = new Point(26, 54),
			Size = new Size(ClientSize.Width - 52, 26),
			Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right),
			AutoEllipsis = true
		};
		GlassCardPanel glassCardPanel = new GlassCardPanel
		{
			Radius = 16,
			BackColor = Theme.Bg,
			Location = new Point(16, 92),
			Size = new Size(ClientSize.Width - 32, ClientSize.Height - 92 - 74),
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
			Padding = new Padding(16, 14, 10, 12)
		};
		TextBox value3 = new TextBox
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
			WordWrap = true,
			Text = (details ?? "")
		};
		glassCardPanel.Controls.Add(value3);
		RButton ok = new RButton();
		ok.Text = "确定";
		ok.Size = new Size(104, 40);
		ok.Location = new Point(ClientSize.Width - 22 - 104, ClientSize.Height - 58);
		ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
		ok.Fill = Theme.Primary;
		ok.FillHover = Theme.PrimaryHover;
		ok.TextCol = Color.White;
		ok.BorderCol = Color.Empty;
		ok.DialogResult = DialogResult.OK;
		Controls.Add(value);
		Controls.Add(value2);
		Controls.Add(glassCardPanel);
		Controls.Add(ok);
		AcceptButton = ok;
		CancelButton = ok;
		Shown += (object param0, EventArgs param1) =>
		{
			try
			{
				ok.Focus();
			}
			catch
			{
			}
		};
	}
}
