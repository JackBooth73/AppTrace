using System;
using System.Drawing;
using System.Windows.Forms;

namespace AppTrace;

public class ChoiceDialog : GlassForm
{
	public int Choice;

	public ChoiceDialog(string appName, string uninstallString)
	{
		Text = "选择卸载方式 — 溯净";
		ClientSize = new Size(620, 360);
		StartPosition = FormStartPosition.CenterParent;
		BackColor = Theme.Bg;
		ForeColor = Theme.Text;
		Font = Theme.F("Microsoft YaHei UI", 9.5f);
		ShowInTaskbar = false;
		MaximizeBox = false;
		MinimizeBox = false;
		Label value = new GlassLabel
		{
			Text = "「" + appName + "」带有官方卸载程序",
			Font = Theme.F("Microsoft YaHei UI", 12.5f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(26, 20)
		};
		Label label = new GlassLabel();
		((GlassLabel)label).Wrap = true;
		label.Text = "官方卸载程序：\r\n" + uninstallString + "\r\n\r\n推荐先运行官方卸载程序，再由溯净清理它留下的残留文件、缓存与注册表项。";
		label.Font = Theme.F("Microsoft YaHei UI", 9f);
		label.ForeColor = Theme.SubText;
		label.AutoSize = false;
		label.Location = new Point(26, 60);
		label.Size = new Size(568, 112);
		RButton rButton = new RButton
		{
			Text = "① 运行官方卸载，再清理残留（推荐）",
			Location = new Point(26, 184),
			Size = new Size(568, 44),
			Fill = Theme.Primary,
			FillHover = Theme.PrimaryHover,
			TextCol = Color.White,
			BorderCol = Color.Empty
		};
		EventHandler value2 = (object param0, EventArgs param1) =>
		{
			Choice = 1;
			DialogResult = DialogResult.OK;
		};
		rButton.Click += value2;
		RButton rButton2 = new RButton();
		rButton2.Text = "② 跳过官方卸载，直接选择要清理的项目";
		rButton2.Location = new Point(26, 238);
		rButton2.Size = new Size(568, 44);
		rButton2.Fill = Theme.Surface2;
		rButton2.FillHover = Theme.ButtonHover;
		rButton2.TextCol = Theme.Text;
		rButton2.ForeColor = Theme.Text;
		rButton2.BorderCol = Theme.Border;
		rButton2.Click += (object param0, EventArgs param1) =>
		{
			Choice = 2;
			DialogResult = DialogResult.OK;
		};
		RButton rButton3 = new RButton
		{
			Text = "取消",
			Location = new Point(26, 294),
			Size = new Size(110, 38),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Theme.Border,
			DialogResult = DialogResult.Cancel
		};
		Controls.Add(value);
		Controls.Add(label);
		Controls.Add(rButton);
		Controls.Add(rButton2);
		Controls.Add(rButton3);
		CancelButton = rButton3;
	}
}
