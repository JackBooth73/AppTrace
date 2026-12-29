using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AppTrace;

public class SettingsDialog : GlassForm
{
	private const int CaptionHeight = 44;
	private const int CaptionButtonWidth = 46;

	[DllImport("user32.dll")]
	private static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

	private void BeginCaptionDrag(object sender, MouseEventArgs e)
	{
		if (e.Button != MouseButtons.Left) return;
		ReleaseCapture();
		SendMessage(Handle, 0x00A1, (IntPtr)2, IntPtr.Zero);
	}

	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		if (m.Msg != 0x0084 || m.Result != (IntPtr)1) return;
		long position = m.LParam.ToInt64();
		Point point = PointToClient(new Point((short)(position & 0xffff), (short)((position >> 16) & 0xffff)));
		if (point.Y >= 0 && point.Y < CaptionHeight && point.X >= 0 && point.X < ClientSize.Width - CaptionButtonWidth)
			m.Result = (IntPtr)2;
	}
	private readonly GlassCheckBox _c1;

	private readonly GlassCheckBox _c2;

	private readonly GlassCheckBox _c3;

	private readonly GlassCheckBox _c4;

	private readonly GlassCheckBox _c5;

	private readonly RButton[] _themeBtns;

	private readonly RButton[] _scaleBtns;

	private readonly int[] _scales = new int[3] { 100, 115, 130 };

	private string _themeMode = "system";

	private int _uiScale = 100;

	public bool CtxMenu => _c1.Checked;

	public bool SendTo => _c2.Checked;

	public bool Monitor => _c3.Checked;

	public bool MinTray => _c4.Checked;

	public bool Portable => _c5.Checked;

	public string ThemeMode => _themeMode;

	public int UiScale => _uiScale;

	public SettingsDialog()
	{
		Text = "设置 — 溯净";
		ClientSize = new Size(660, 560);
		FormBorderStyle = FormBorderStyle.None;
		StartPosition = FormStartPosition.CenterParent;
		BackColor = Theme.Bg;
		ForeColor = Theme.Text;
		Font = Theme.F("Microsoft YaHei UI", 9.5f);
		ShowInTaskbar = false;
		MaximizeBox = false;
		MinimizeBox = false;
		_themeMode = Settings.ThemeMode;
		_uiScale = Settings.UiScale;
		Label value = new GlassLabel
		{
			Text = "溯净设置",
			Font = Theme.F("Microsoft YaHei UI", 13f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(24, 16)
		};
		Label label = new GlassLabel
		{
			Wrap = true,
			Text = "常规选项只写入当前用户设置（当前用户注册表）；启用绿色便携模式后改为保存在程序目录的「溯净设置.ini」。不会改动其他系统设置。",
			Font = Theme.F("Microsoft YaHei UI", 8.5f),
			ForeColor = Theme.SubText,
			AutoSize = false,
			Location = new Point(26, 50),
			Size = new Size(ClientSize.Width - 52, 36)
		};
		value.MouseDown += BeginCaptionDrag;
		Controls.Add(value);
		Controls.Add(label);

		AddSection("外观", 96);
		Controls.Add(MakeLabel("主题模式", 124, 24));
		_themeBtns = new RButton[3];
		string[] array = new string[3] { "system", "light", "dark" };
		string[] array2 = new string[3] { "跟随系统", "浅色", "暗色" };
		int num = 156;
		for (int i = 0; i < 3; i++)
		{
			string mode = array[i];
			RButton rButton = MakeChoice(array2[i], 84, 32);
			rButton.Location = new Point(num, 118);
			rButton.Click += delegate
			{
				_themeMode = mode;
				UpdateChoices();
			};
			_themeBtns[i] = rButton;
			num += 92;
		}
		Controls.Add(MakeLabel("界面字体缩放", 162, 24));
		_scaleBtns = new RButton[3];
		num = 156;
		for (int j = 0; j < 3; j++)
		{
			int scale = _scales[j];
			RButton rButton2 = MakeChoice(scale + "%", 70, 32);
			rButton2.Location = new Point(num, 156);
			rButton2.Click += delegate
			{
				_uiScale = scale;
				UpdateChoices();
			};
			_scaleBtns[j] = rButton2;
			num += 78;
		}
		Label label2 = new GlassLabel
		{
			Text = "（保存后自动重启生效）",
			Font = Theme.F("Microsoft YaHei UI", 8f),
			ForeColor = Theme.Muted,
			AutoSize = true,
			Location = new Point(400, 164)
		};
		Controls.Add(label2);

		AddSection("功能与集成", 204);
		_c1 = MakeCheck("在文件和文件夹右键菜单中加入「用溯净分析 / 卸载」", Settings.ContextMenu, 232);
		_c2 = MakeCheck("在文件右键「发送到」菜单中加入「用溯净分析」", Settings.SendTo, 270);
		_c3 = MakeCheck("监控下载目录，发现新的安装包时用托盘气泡提醒（只读监视，不改文件）", Settings.MonitorDownloads, 308);
		_c4 = MakeCheck("点击关闭窗口时最小化到系统托盘（不退出程序）", Settings.MinimizeToTray, 346);
		_c5 = MakeCheck("绿色便携模式：设置与数据保存到程序目录（不写注册表、不写 AppData）", Settings.Portable, 384);
		Controls.Add(_c1);
		Controls.Add(_c2);
		Controls.Add(_c3);
		Controls.Add(_c4);
		Controls.Add(_c5);

		AddSection("数据与安全", 432);
		RButton rButton3 = MakeAction("保护名单…", 100, 26);
		RButton rButton4 = MakeAction("导出设置…", 100, 134);
		RButton rButton5 = MakeAction("导入设置…", 100, 242);
		rButton3.Click += delegate
		{
			using ProtectListDialog protectListDialog = new ProtectListDialog();
			protectListDialog.ShowDialog(this);
		};
		rButton4.Click += delegate
		{
			ExportSettings();
		};
		rButton5.Click += delegate
		{
			ImportSettings();
		};
		Controls.Add(rButton3);
		Controls.Add(rButton4);
		Controls.Add(rButton5);

		RButton cancel = new RButton
		{
			Text = "取消",
			Size = new Size(92, 40),
			Location = new Point(ClientSize.Width - 22 - 110 - 10 - 92, ClientSize.Height - 58),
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
			Location = new Point(ClientSize.Width - 22 - 110, ClientSize.Height - 58),
			Fill = Theme.Primary,
			FillHover = Theme.PrimaryHover,
			TextCol = Color.White,
			BorderCol = Color.Empty,
			DialogResult = DialogResult.OK
		};
		Controls.Add(cancel);
		Controls.Add(save);
		AcceptButton = save;
		CancelButton = cancel;
		WinCaptionButton close = new WinCaptionButton(WinCaptionButton.WinCaptionButtonKind.Close)
		{
			Size = new Size(CaptionButtonWidth, 34),
			Location = new Point(ClientSize.Width - CaptionButtonWidth, 0),
			Anchor = AnchorStyles.Top | AnchorStyles.Right,
			AccessibleName = "关闭设置"
		};
		close.Click += delegate
		{
			DialogResult = DialogResult.Cancel;
			Close();
		};
		Controls.Add(close);

		AddDeveloperCredit();
		UpdateChoices();
	}

	private void AddDeveloperCredit()
	{
		Controls.Add(new GlassLabel
		{
			Text = "开发者：JACK",
			Font = Theme.F("Microsoft YaHei UI", 9f, FontStyle.Bold),
			ForeColor = Theme.SubText,
			Location = new Point(26, 500),
			Size = new Size(350, 21)
		});
		Controls.Add(new GlassLabel
		{
			Text = "溯净 · v0.1 测试版",
			Font = Theme.F("Microsoft YaHei UI", 8f),
			ForeColor = Theme.Muted,
			Location = new Point(26, 522),
			Size = new Size(350, 22)
		});
	}
	private void AddSection(string text, int y)
	{
		Label label = new GlassLabel
		{
			Text = text,
			Font = Theme.F("Microsoft YaHei UI", 9.5f, FontStyle.Bold),
			ForeColor = Theme.AccentDim,
			AutoSize = true,
			Location = new Point(26, y)
		};
		Controls.Add(label);
	}

	private Label MakeLabel(string text, int y, int x)
	{
		return new GlassLabel
		{
			Text = text,
			Font = Theme.F("Microsoft YaHei UI", 9.5f),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(x, y)
		};
	}

	private RButton MakeChoice(string text, int w, int h)
	{
		RButton rButton = new RButton
		{
			Text = text,
			Size = new Size(w, h),
			Font = Theme.F("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Theme.Border,
			ShowBorder = false,
			Radius = h / 2
		};
		Controls.Add(rButton);
		return rButton;
	}

	private RButton MakeAction(string text, int w, int x)
	{
		RButton rButton = new RButton
		{
			Text = text,
			Size = new Size(w, 34),
			Location = new Point(x, 462),
			Font = Theme.F("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Theme.Border,
			ShowBorder = false
		};
		return rButton;
	}

	private GlassCheckBox MakeCheck(string text, bool val, int y)
	{
		GlassCheckBox glassCheckBox = new GlassCheckBox
		{
			Text = text,
			Checked = val,
			Location = new Point(20, y),
			Size = new Size(ClientSize.Width - 44, 36),
			BackColor = Color.Transparent,
			ForeColor = Theme.Text,
			Font = Theme.F("Microsoft YaHei UI", 9.25f),
			Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
		};
		return glassCheckBox;
	}

	private void UpdateChoices()
	{
		string[] array = new string[3] { "system", "light", "dark" };
		for (int i = 0; i < _themeBtns.Length; i++)
		{
			SetChoice(_themeBtns[i], _themeMode == array[i]);
		}
		for (int j = 0; j < _scaleBtns.Length; j++)
		{
			SetChoice(_scaleBtns[j], _uiScale == _scales[j]);
		}
	}

	private static void SetChoice(RButton b, bool active)
	{
		b.Fill = (active ? Theme.Primary : Theme.Surface2);
		b.FillHover = (active ? Theme.PrimaryHover : Theme.ButtonHover);
		b.TextCol = (active ? Color.White : Theme.Text);
		b.ForeColor = b.TextCol;
		b.Invalidate();
	}

	private void ExportSettings()
	{
		using SaveFileDialog saveFileDialog = new SaveFileDialog();
		saveFileDialog.Title = "导出溯净设置";
		saveFileDialog.FileName = "溯净设置.ini";
		saveFileDialog.Filter = "溯净设置文件 (*.ini)|*.ini|所有文件 (*.*)|*.*";
		if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
		{
			if (Settings.ExportTo(saveFileDialog.FileName))
			{
				Ui.Info(this, "导出成功", "设置已导出到：" + saveFileDialog.FileName, "可以把这份 ini 文件复制到其他电脑，用「导入设置…」还原。");
			}
			else
			{
				Ui.Info(this, "导出失败", "无法写入该位置", "请换一个可写的位置重试。");
			}
		}
	}

	private void ImportSettings()
	{
		using OpenFileDialog openFileDialog = new OpenFileDialog();
		openFileDialog.Title = "导入溯净设置";
		openFileDialog.Filter = "溯净设置文件 (*.ini;*.txt)|*.ini;*.txt|所有文件 (*.*)|*.*";
		if (openFileDialog.ShowDialog(this) == DialogResult.OK && Settings.ImportFrom(openFileDialog.FileName))
		{
			_themeMode = Settings.ThemeMode;
			_uiScale = Settings.UiScale;
			_c1.Checked = Settings.ContextMenu;
			_c2.Checked = Settings.SendTo;
			_c3.Checked = Settings.MonitorDownloads;
			_c4.Checked = Settings.MinimizeToTray;
			_c5.Checked = Settings.Portable;
			UpdateChoices();
			Ui.Info(this, "导入成功", "设置已从文件载入并保存", "点击「保存」关闭窗口后生效；主题或字体缩放变化会自动重启。");
		}
		else
		{
			Ui.Info(this, "导入失败", "无法读取该文件，或不是有效的溯净设置文件", "请确认文件内容包含 ThemeMode= / UiScale= 等键值。");
		}
	}
}
