using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AppTrace;

public class MainForm : GlassForm, IMessageFilter
{
	private DropZone _drop;

	private ResultView _view;

	private DiskUsageView _diskView;

	private BatchView _batch;

	private InstalledAppsView _appsView;

	private GlassPanel _header;

	private GlassPanel _home;

	private GlassPanel _viewHost;

	private GlassPanel _appsPage;

	private GlassPanel _bottom;

	private GlassPanel _appsBar;

	private Label _status;

	private Label _appsStatus;

	private RButton _btnCopy;

	private RButton _btnDanger;

	private RButton _btnExport;

	private RButton _btnAppsAnalyze;

	private RButton _btnAppsUninstall;

	private RButton _btnAppsRefresh;

	private RButton _btnAppsBack;

	private RButton _btnHeaderApps;

	private RButton _btnHeaderSettings;

	private RButton _btnHeaderTheme;

	private RButton _btnHeaderTools;

	private GlassPanel _toolsPage;

	private GlassPanel _pageHost;

	private System.Windows.Forms.Timer _pageMotionTimer;

	private Control _pageMotionPage;

	private long _pageMotionStarted;

	private Control _activeTool;

	private AnalysisResult _res;

	private List<AnalysisResult> _batchResults;

	private int _job;

	private int _diskJob;

	private CancellationTokenSource _diskCts;

	private bool _analyzing;
	private bool _uninstallRunning;
	private bool _cleanupRunning;

	private bool _autoUninstallNext;

	private bool _forceExit;

	private bool _appsLoaded;

	private bool _appsLoading;

	private bool _balloonShown;

	private NotifyIcon _tray;

	private ContextMenuStrip _trayMenu;

	private ToolboxMenu _toolsMenu;

	private Icon _trayIcon;

	private FileSystemWatcher _dlWatcher;

	private System.Windows.Forms.Timer _dlTimer;

	private string _pendingDownload = "";

	private string _lastBalloonPath = "";

	private const int TitleBarHeight = 34;

	private const int CaptionButtonWidth = 46;

	private readonly WinCaptionButton _btnWinMin;

	private readonly WinCaptionButton _btnWinMax;

	private readonly WinCaptionButton _btnWinClose;

	private readonly Font _titleFont = Theme.F("Microsoft YaHei UI", 8.5f);

	private Bitmap _titleIcon;

	[StructLayout(LayoutKind.Sequential)]
	private struct MINMAXPOINT
	{
		public int X;

		public int Y;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct MINMAXINFO
	{
		public MINMAXPOINT ptReserved;

		public MINMAXPOINT ptMaxSize;

		public MINMAXPOINT ptMaxPosition;

		public MINMAXPOINT ptMinTrackSize;

		public MINMAXPOINT ptMaxTrackSize;
	}

	public MainForm()
	{
		Text = "溯净 v0.1 测试版 · 应用溯源与彻底卸载";
		FormBorderStyle = FormBorderStyle.None;
		Padding = new Padding(0, TitleBarHeight, 0, 0);
		ClientSize = new Size(1100, 820 + TitleBarHeight);
		MinimumSize = new Size(940, 680 + TitleBarHeight);
		BackColor = Theme.Bg;
		ForeColor = Theme.Text;
		Font = Theme.F("Microsoft YaHei UI", 9.5f);
		StartPosition = FormStartPosition.CenterScreen;
		try
		{
			using Stream stream = GetType().Assembly.GetManifestResourceStream("app.ico");
			if (stream != null)
			{
				Icon = new Icon(stream);
				using Icon icon = new Icon(Icon, 16, 16);
				_titleIcon = icon.ToBitmap();
			}
		}
		catch
		{
		}
		_header = new GlassPanel();
		_header.Dock = DockStyle.Top;
		_header.Height = 66;
		_header.HeaderBar = true;
		_header.BackColor = Theme.Bg;
		GlassLabel value = new GlassLabel
		{
			Text = "溯净",
			Font = Theme.F("Microsoft YaHei UI", 16.5f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(68, 15)
		};
		GlassLabel value2 = new GlassLabel
		{
			Text = "应用分析与卸载工作台",
			Font = Theme.F("Microsoft YaHei UI", 9.5f),
			ForeColor = Theme.SubText,
			AutoSize = true,
			Location = new Point(130, 26)
		};
		_btnHeaderApps = MakeHeaderButton("已安装应用", 104);
		_btnHeaderTools = MakeHeaderButton("工具箱", 74);
		_btnHeaderTheme = MakeHeaderButton(Theme.Light ? "暗色主题" : "浅色主题", 82);
		_btnHeaderSettings = MakeHeaderButton("设置", 60);
		_header.Controls.Add(value);
		_header.Controls.Add(value2);
		_header.Controls.Add(_btnHeaderApps);
		_header.Controls.Add(_btnHeaderTools);
		_header.Controls.Add(_btnHeaderTheme);
		_header.Controls.Add(_btnHeaderSettings);
		_header.Resize += (object param0, EventArgs param1) =>
		{
			LayoutHeader();
		};
		_header.Layout += (object param0, LayoutEventArgs param1) =>
		{
			LayoutHeader();
		};
		_home = new GlassPanel();
		_home.Dock = DockStyle.Fill;
		_home.BackColor = Theme.Bg;
		GlassPanel glassPanel = new GlassPanel
		{
			Dock = DockStyle.Top,
			Height = 128,
			Padding = new Padding(18, 8, 18, 6),
			BackColor = Theme.Bg
		};
		_drop = new DropZone();
		_drop.Dock = DockStyle.Fill;
		glassPanel.Controls.Add(_drop);
		_viewHost = new GlassPanel();
		_viewHost.Dock = DockStyle.Fill;
		_viewHost.BackColor = Theme.Bg;
		_view = new ResultView();
		_view.Dock = DockStyle.Fill;
		_diskView = new DiskUsageView();
		_diskView.Dock = DockStyle.Fill;
		_diskView.Visible = false;
		_batch = new BatchView();
		_batch.Dock = DockStyle.Fill;
		_batch.Visible = false;
		_viewHost.Controls.Add(_batch);
		_viewHost.Controls.Add(_diskView);
		_viewHost.Controls.Add(_view);
		_view.BringToFront();
		_bottom = new GlassPanel();
		_bottom.Dock = DockStyle.Bottom;
		_bottom.Height = 70;
		_bottom.FloatingDock = false;
		_bottom.BackColor = Theme.Bg;
		_status = new GlassLabel();
		_status.AutoSize = false;
		_status.Location = new Point(28, 23);
		_status.Size = new Size(560, 24);
		_status.ForeColor = Theme.SubText;
		_status.Font = Theme.F("Microsoft YaHei UI", 9.5f);
		_status.AutoEllipsis = true;
		_status.Text = "等待拖入磁盘、文件夹或文件…";
		_btnExport = new RButton();
		_btnExport.Text = "导出报告";
		_btnExport.Size = new Size(96, 38);
		_btnExport.Fill = Theme.Surface2;
		_btnExport.FillHover = Theme.ButtonHover;
		_btnExport.TextCol = Theme.Text;
		_btnExport.ForeColor = Theme.Text;
		_btnExport.BorderCol = Theme.Border;
		_btnExport.ShowBorder = false;
		_btnExport.Enabled = false;
		_btnCopy = new RButton();
		_btnCopy.Text = "复制报告";
		_btnCopy.Size = new Size(96, 38);
		_btnCopy.Fill = Theme.Surface2;
		_btnCopy.FillHover = Theme.ButtonHover;
		_btnCopy.TextCol = Theme.Text;
		_btnCopy.ForeColor = Theme.Text;
		_btnCopy.BorderCol = Theme.Border;
		_btnCopy.ShowBorder = false;
		_btnCopy.Enabled = false;
		_btnDanger = new RButton();
		_btnDanger.Text = "彻底卸载 / 强制删除";
		_btnDanger.Size = new Size(184, 38);
		_btnDanger.Fill = Theme.Danger;
		_btnDanger.FillHover = Theme.DangerHover;
		_btnDanger.TextCol = Color.White;
		_btnDanger.BorderCol = Color.Empty;
		_btnDanger.ShowBorder = false;
		_btnDanger.Enabled = false;
		_bottom.Controls.Add(_status);
		_bottom.Controls.Add(_btnExport);
		_bottom.Controls.Add(_btnCopy);
		_bottom.Controls.Add(_btnDanger);
		_status.SendToBack();
		_bottom.Resize += (object param0, EventArgs param1) =>
		{
			LayoutButtons();
		};
		_home.Controls.Add(_viewHost);
		_home.Controls.Add(glassPanel);
		_home.Controls.Add(_bottom);
		_appsPage = new GlassPanel();
		_appsPage.Dock = DockStyle.Fill;
		_appsPage.BackColor = Theme.Bg;
		_appsPage.Visible = false;
		_toolsPage = new GlassPanel();
		_toolsPage.Dock = DockStyle.Fill;
		_toolsPage.BackColor = Theme.Bg;
		_toolsPage.Visible = false;
		_appsBar = new GlassPanel();
		_appsBar.Dock = DockStyle.Bottom;
		_appsBar.Height = 70;
		_appsBar.FloatingDock = true;
		_appsBar.BackColor = Theme.Bg;
		_appsStatus = new GlassLabel();
		_appsStatus.AutoSize = false;
		_appsStatus.Location = new Point(28, 23);
		_appsStatus.Size = new Size(360, 24);
		_appsStatus.ForeColor = Theme.SubText;
		_appsStatus.Font = Theme.F("Microsoft YaHei UI", 9.5f);
		_appsStatus.AutoEllipsis = true;
		_appsStatus.Text = "选择一项后点击「分析选中」或「彻底卸载选中」，也可以直接双击该项";
		_btnAppsBack = new RButton();
		_btnAppsBack.Text = "返回分析";
		_btnAppsBack.Size = new Size(92, 36);
		StyleNeutral(_btnAppsBack);
		_btnAppsRefresh = new RButton();
		_btnAppsRefresh.Text = "刷新列表";
		_btnAppsRefresh.Size = new Size(92, 36);
		StyleNeutral(_btnAppsRefresh);
		_btnAppsAnalyze = new RButton();
		_btnAppsAnalyze.Text = "分析选中";
		_btnAppsAnalyze.Size = new Size(100, 36);
		_btnAppsAnalyze.Fill = Theme.Primary;
		_btnAppsAnalyze.FillHover = Theme.PrimaryHover;
		_btnAppsAnalyze.TextCol = Color.White;
		_btnAppsAnalyze.BorderCol = Color.Empty;
		_btnAppsAnalyze.Enabled = false;
		_btnAppsUninstall = new RButton();
		_btnAppsUninstall.Text = "彻底卸载选中";
		_btnAppsUninstall.Size = new Size(140, 36);
		_btnAppsUninstall.Fill = Theme.Danger;
		_btnAppsUninstall.FillHover = Theme.DangerHover;
		_btnAppsUninstall.TextCol = Color.White;
		_btnAppsUninstall.BorderCol = Color.Empty;
		_btnAppsUninstall.Enabled = false;
		_appsBar.Controls.Add(_appsStatus);
		_appsBar.Controls.Add(_btnAppsBack);
		_appsBar.Controls.Add(_btnAppsRefresh);
		_appsBar.Controls.Add(_btnAppsAnalyze);
		_appsBar.Controls.Add(_btnAppsUninstall);
		_appsBar.Resize += (object param0, EventArgs param1) =>
		{
			LayoutAppsButtons();
		};
		_appsView = new InstalledAppsView();
		_appsView.Dock = DockStyle.Fill;
		_appsPage.Controls.Add(_appsView);
		_appsPage.Controls.Add(_appsBar);
		_pageHost = new GlassPanel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
		_pageMotionTimer = new System.Windows.Forms.Timer { Interval = 16 };
		_pageMotionTimer.Tick += PageMotionTick;
		_pageHost.SizeChanged += delegate { FinishPageMotion(); };
		_pageHost.Controls.Add(_home);
		_pageHost.Controls.Add(_appsPage);
		_pageHost.Controls.Add(_toolsPage);
		Controls.Add(_pageHost);
		Controls.Add(_header);
		_btnWinMin = new WinCaptionButton(WinCaptionButton.WinCaptionButtonKind.Minimize);
		_btnWinMax = new WinCaptionButton(WinCaptionButton.WinCaptionButtonKind.Maximize);
		_btnWinClose = new WinCaptionButton(WinCaptionButton.WinCaptionButtonKind.Close);
		_btnWinMin.Click += delegate
		{
			WindowState = FormWindowState.Minimized;
		};
		_btnWinMax.Click += delegate
		{
			WindowState = ((WindowState == FormWindowState.Maximized) ? FormWindowState.Normal : FormWindowState.Maximized);
		};
		_btnWinClose.Click += delegate
		{
			Close();
		};
		Controls.Add(_btnWinMin);
		Controls.Add(_btnWinMax);
		Controls.Add(_btnWinClose);
		_btnWinMin.BringToFront();
		_btnWinMax.BringToFront();
		_btnWinClose.BringToFront();
		LayoutCaptionButtons();
		_drop.FilesDropped += (string[] files) =>
		{
			if (files != null && files.Length != 0)
			{
				if (files.Length > 1)
				{
					StartBatch(files);
				}
				else if (Directory.Exists(files[0]))
				{
					StartDiskUsage(files[0]);
				}
				else
				{
					StartAnalysis(files[0]);
				}
			}
		};
		_drop.PickRequested += () =>
		{
			PickFile();
		};
		_btnCopy.Click += (object param0, EventArgs param1) =>
		{
			CopyReport();
		};
		_btnExport.Click += (object param0, EventArgs param1) =>
		{
			ExportReport();
		};
		_btnDanger.Click += (object param0, EventArgs param1) =>
		{
			StartUninstall();
		};
		_btnHeaderApps.Click += (object param0, EventArgs param1) =>
		{
			if (_appsPage.Visible || _toolsPage.Visible)
			{
				ShowHome();
			}
			else
			{
				ShowApps();
			}
		};
		_btnHeaderSettings.Click += (object param0, EventArgs param1) =>
		{
			OpenSettings();
		};
		_btnHeaderTools.Click += (object param0, EventArgs param1) =>
		{
			OpenToolsMenu();
		};
		_btnHeaderTheme.Click += (object param0, EventArgs param1) =>
		{
			ToggleTheme();
		};
		_btnAppsBack.Click += (object param0, EventArgs param1) =>
		{
			ShowHome();
		};
		_btnAppsRefresh.Click += (object param0, EventArgs param1) =>
		{
			LoadInstalledApps();
		};
		_btnAppsAnalyze.Click += (object param0, EventArgs param1) =>
		{
			AnalyzeInstalledApp(_appsView.SelectedApp, autoUninstall: false);
		};
		_btnAppsUninstall.Click += (object param0, EventArgs param1) =>
		{
			AnalyzeInstalledApp(_appsView.SelectedApp, autoUninstall: true);
		};
		_appsView.SelectionChanged += () =>
		{
			UpdateAppsButtons();
		};
		_appsView.AppActivated += (InstalledApp a) =>
		{
			AnalyzeInstalledApp(a, autoUninstall: false);
		};
		_view.UnlockRequested += (string path) =>
		{
			UnlockFile(path);
		};
		_batch.OpenRequested += (AnalysisResult r) =>
		{
			if (r != null)
			{
				StartAnalysis(r.InputPath);
			}
		};
		_diskView.RescanRequested += (string path) =>
		{
			StartDiskUsage(path);
		};
		_diskView.CancelRequested += () =>
		{
			CancelDiskUsage();
		};
		_diskView.OpenRequested += (string path) =>
		{
			OpenDiskLocation(path);
		};
		LayoutHeader();
		LayoutButtons();
		LayoutAppsButtons();
		Application.AddMessageFilter(this);
		try
		{
			QuarantineStore.CleanupOld(30);
		}
		catch
		{
		}
		SetupTray();
		if (Settings.MonitorDownloads)
		{
			StartDownloadMonitor();
		}
	}

	private RButton MakeHeaderButton(string text, int w)
	{
		RButton rButton = new RButton();
		rButton.Text = text;
		rButton.Size = new Size(w, 32);
		rButton.Radius = 9;
		rButton.Font = Theme.F("Microsoft YaHei UI", 8.75f, FontStyle.Bold);
		rButton.Fill = Theme.Surface2;
		rButton.FillHover = Theme.ButtonHover;
		rButton.TextCol = Theme.Text;
		rButton.ForeColor = Theme.Text;
		rButton.BorderCol = Theme.Border;
		return rButton;
	}

	private void StyleNeutral(RButton b)
	{
		b.Fill = Theme.Surface2;
		b.FillHover = Theme.ButtonHover;
		b.TextCol = Theme.Text;
		b.ForeColor = Theme.Text;
		b.BorderCol = Theme.Border;
	}

	private void LayoutHeader()
	{
		int num = _header.ClientSize.Width - 22;
		int num2 = 18;
		_btnHeaderSettings.Location = new Point(num - _btnHeaderSettings.Width, num2);
		num -= _btnHeaderSettings.Width + 8;
		_btnHeaderTheme.Location = new Point(num - _btnHeaderTheme.Width, num2);
		num -= _btnHeaderTheme.Width + 8;
		_btnHeaderApps.Location = new Point(num - _btnHeaderApps.Width, num2);
		num -= _btnHeaderApps.Width + 8;
		_btnHeaderTools.Location = new Point(num - _btnHeaderTools.Width, num2);
	}

	private void AnimatePage(Control page)
	{
		FinishPageMotion();
		if (!Motion.Enabled || _pageHost == null || !_pageHost.Visible || _pageHost.ClientSize.Width < 1 || _pageHost.ClientSize.Height < 1)
			return;
		_pageMotionPage = page;
		page.Dock = DockStyle.None;
		page.Bounds = new Rectangle(0, 8, _pageHost.ClientSize.Width, _pageHost.ClientSize.Height);
		_pageMotionStarted = Stopwatch.GetTimestamp();
		_pageMotionTimer.Start();
	}

	private void PageMotionTick(object sender, EventArgs e)
	{
		if (_pageMotionPage == null || _pageMotionPage.IsDisposed)
		{
			FinishPageMotion();
			return;
		}
		float elapsed = (float)((Stopwatch.GetTimestamp() - _pageMotionStarted) * 1000.0 / Stopwatch.Frequency);
		float progress = Math.Min(1f, Math.Max(0f, elapsed / 190f));
		if (progress >= 1f)
		{
			FinishPageMotion();
			return;
		}
		_pageMotionPage.Top = (int)Math.Round(8 * (1f - Motion.EaseOutCubic(progress)));
	}

	private void FinishPageMotion()
	{
		_pageMotionTimer?.Stop();
		if (_pageMotionPage != null && !_pageMotionPage.IsDisposed)
			_pageMotionPage.Dock = DockStyle.Fill;
		_pageMotionPage = null;
	}

	private void LayoutButtons()
	{
		int num = _bottom.ClientSize.Width - 28 - _btnDanger.Width;
		_btnDanger.Location = new Point(num, 16);
		_btnCopy.Location = new Point(num - 10 - _btnCopy.Width, 16);
		_btnExport.Location = new Point(_btnCopy.Left - 10 - _btnExport.Width, 16);
		_status.Width = Math.Max(120, _btnExport.Left - 16 - _status.Left);
	}

	private void LayoutAppsButtons()
	{
		int num = _appsBar.ClientSize.Width - 28 - _btnAppsUninstall.Width;
		_btnAppsUninstall.Location = new Point(num, 16);
		num -= _btnAppsAnalyze.Width + 10;
		_btnAppsAnalyze.Location = new Point(num, 16);
		num -= _btnAppsRefresh.Width + 10;
		_btnAppsRefresh.Location = new Point(num, 16);
		num -= _btnAppsBack.Width + 10;
		_btnAppsBack.Location = new Point(num, 16);
		_appsStatus.Width = Math.Max(100, num - 16 - _appsStatus.Left);
	}

	private void SetupTray()
	{
		try
		{
			_trayMenu = new ContextMenuStrip();
			ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("打开溯净");
			toolStripMenuItem.Click += (object param0, EventArgs param1) =>
			{
				ShowFromTray();
			};
			ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem("查看已安装应用");
			toolStripMenuItem2.Click += (object param0, EventArgs param1) =>
			{
				ShowFromTray();
				ShowApps();
			};
			ToolStripSeparator value = new ToolStripSeparator();
			ToolStripMenuItem toolStripMenuItem3 = new ToolStripMenuItem("退出");
			toolStripMenuItem3.Click += (object param0, EventArgs param1) =>
			{
				ExitApp();
			};
			_trayMenu.Items.Add(toolStripMenuItem);
			_trayMenu.Items.Add(toolStripMenuItem2);
			_trayMenu.Items.Add(value);
			_trayMenu.Items.Add(toolStripMenuItem3);
			using (Stream stream = GetType().Assembly.GetManifestResourceStream("app.ico"))
			{
				if (stream != null)
				{
					_trayIcon = new Icon(stream);
				}
			}
			_tray = new NotifyIcon();
			if (_trayIcon != null)
			{
				_tray.Icon = _trayIcon;
			}
			else
			{
				_tray.Icon = SystemIcons.Application;
			}
			_tray.Text = "溯净 · 应用溯源与彻底卸载";
			_tray.ContextMenuStrip = _trayMenu;
			_tray.Visible = true;
			_tray.DoubleClick += (object param0, EventArgs param1) =>
			{
				ShowFromTray();
			};
			_tray.BalloonTipClicked += (object param0, EventArgs param1) =>
			{
				string lastBalloonPath = _lastBalloonPath;
				if (!string.IsNullOrEmpty(lastBalloonPath) && (File.Exists(lastBalloonPath) || Directory.Exists(lastBalloonPath)))
				{
					ShowFromTray();
					ShowHome();
					StartAnalysis(lastBalloonPath);
				}
			};
		}
		catch
		{
		}
	}

	private void ShowFromTray()
	{
		try
		{
			if (!Visible)
			{
				Show();
			}
			if (WindowState == FormWindowState.Minimized)
			{
				WindowState = FormWindowState.Normal;
			}
			Activate();
			BringToFront();
		}
		catch
		{
		}
	}

	private void ExitApp()
	{
		_forceExit = true;
		Program.RestartRequested = false;
		try
		{
			if (_tray != null)
			{
				_tray.Visible = false;
			}
		}
		catch
		{
		}
		Close();
	}

	private void OpenSettings()
	{
		using SettingsDialog settingsDialog = new SettingsDialog();
		if (settingsDialog.ShowDialog(this) != DialogResult.OK)
		{
			return;
		}
		bool flag = settingsDialog.CtxMenu != Settings.ContextMenu;
		bool flag2 = settingsDialog.SendTo != Settings.SendTo;
		bool flag3 = settingsDialog.Portable != Settings.Portable;
		bool flag4 = settingsDialog.ThemeMode != Settings.ThemeMode || settingsDialog.UiScale != Settings.UiScale || flag3;
		Settings.ContextMenu = settingsDialog.CtxMenu;
		Settings.SendTo = settingsDialog.SendTo;
		Settings.MonitorDownloads = settingsDialog.Monitor;
		Settings.MinimizeToTray = settingsDialog.MinTray;
		Settings.ThemeMode = settingsDialog.ThemeMode;
		Settings.UiScale = settingsDialog.UiScale;
		if (flag3)
		{
			Settings.SetPortable(settingsDialog.Portable);
		}
		else
		{
			Settings.Light = Settings.ResolveLight();
			Settings.Save();
		}
		if (flag || Settings.ContextMenu)
		{
			ContextMenuIntegration.Apply(Settings.ContextMenu, Application.ExecutablePath);
		}
		if (flag2 || Settings.SendTo)
		{
			ContextMenuIntegration.ApplySendTo(Settings.SendTo, Application.ExecutablePath);
		}
		ApplyMonitorSetting();
		if (flag4)
		{
			Program.RestartRequested = true;
			_forceExit = true;
			Close();
			return;
		}
		SetStatus(Settings.ContextMenu ? "设置已保存 · 右键菜单已启用" : "设置已保存", Theme.Green);
	}

	private void ToggleTheme()
	{
		Settings.ThemeMode = (Theme.Light ? "dark" : "light");
		Settings.Light = Settings.ResolveLight();
		Settings.Save();
		Program.RestartRequested = true;
		_forceExit = true;
		Close();
	}

	private void OpenToolsMenu()
	{
		if (_toolsMenu == null)
		{
			_toolsMenu = new ToolboxMenu(DeviceDpi);
			_toolsMenu.AddTool("启动项 / 服务 / 计划任务", ToolboxIcon.Startup, delegate
			{
				ShowTool(new StartupManagerView());
			});
			_toolsMenu.AddTool("电脑体检 · 清理建议", ToolboxIcon.Checkup, delegate
			{
				ShowTool(new CheckupView());
			});
			_toolsMenu.AddTool("安装包仓库", ToolboxIcon.Package, delegate
			{
				ShowTool(new PackageRepoView());
			});
			_toolsMenu.AddTool("隔离区 · 备份与回滚", ToolboxIcon.Quarantine, delegate
			{
				ShowTool(new QuarantineView());
			});
			_toolsMenu.AddDivider();
			_toolsMenu.AddTool("磁盘增长快照（当前容量分析目录）", ToolboxIcon.Snapshot, delegate
			{
				OpenSnapshotTool();
			});
			_toolsMenu.AddTool("保护名单（永不删除）…", ToolboxIcon.Protection, delegate
			{
				using ProtectListDialog protectListDialog = new ProtectListDialog();
				if (protectListDialog.ShowDialog(this) == DialogResult.OK)
				{
					SetStatus("保护名单已保存 · 命中的路径不会被删除", Theme.Green);
				}
			});
			_toolsMenu.FitItems();
			Disposed += delegate { _toolsMenu.Dispose(); };
		}
		_toolsMenu.Show(_btnHeaderTools, new Point(0, _btnHeaderTools.Height + 4));
	}

	private void OpenSnapshotTool()
	{
		if (_diskView == null || _diskView.CurrentNode == null)
		{
			Ui.Info(this, "磁盘增长快照", "还没有可用的容量分析目录。", "先在首页拖入一个文件夹做容量分析，再回来记录快照、对比增长。\r\n也可以在磁盘容量分析页面右上角直接点击「记录快照 / 增长对比」。");
			return;
		}
		using SnapshotDialog snapshotDialog = new SnapshotDialog(_diskView.CurrentFolderPath, _diskView.CurrentNode);
		snapshotDialog.ShowDialog(this);
	}

	private void ShowTool(Control view)
	{
		if (ToolOperationGate.IsBusy) { view?.Dispose(); return; }
		if (view == null)
		{
			return;
		}
		_home.Visible = false;
		_appsPage.Visible = false;
		_toolsPage.Visible = true;
		_toolsPage.BringToFront();
		_toolsPage.Controls.Clear();
		view.Dock = DockStyle.Fill;
		_toolsPage.Controls.Add(view);
		_activeTool = view;
		if (view is StartupManagerView)
		{
			((StartupManagerView)view).BackRequested += ShowHome;
		}
		else if (view is CheckupView)
		{
			((CheckupView)view).BackRequested += ShowHome;
		}
		else if (view is PackageRepoView)
		{
			((PackageRepoView)view).BackRequested += ShowHome;
		}
		else if (view is QuarantineView)
		{
			((QuarantineView)view).BackRequested += ShowHome;
		}
		if (_btnHeaderApps != null)
		{
			_btnHeaderApps.Text = "分析工作台";
			_btnHeaderApps.Selected = false;
			_btnHeaderTools.Selected = true;
		}
		AnimatePage(_toolsPage);
	}
	private void ApplyMonitorSetting()
	{
		try
		{
			if (_dlWatcher != null)
			{
				_dlWatcher.EnableRaisingEvents = false;
				_dlWatcher.Dispose();
				_dlWatcher = null;
			}
			if (_dlTimer != null)
			{
				_dlTimer.Stop();
				_dlTimer.Dispose();
				_dlTimer = null;
			}
		}
		catch
		{
		}
		if (Settings.MonitorDownloads)
		{
			StartDownloadMonitor();
		}
	}

	private void StartDownloadMonitor()
	{
		try
		{
			string downloadsDir = DownloadsMonitor.DownloadsDir;
			if (!string.IsNullOrEmpty(downloadsDir) && Directory.Exists(downloadsDir))
			{
				_dlTimer = new System.Windows.Forms.Timer();
				_dlTimer.Interval = 2200;
				_dlTimer.Tick += (object param0, EventArgs param1) =>
				{
					_dlTimer.Stop();
					FireDownloadBalloon(_pendingDownload);
				};
				_dlWatcher = new FileSystemWatcher(downloadsDir);
				_dlWatcher.IncludeSubdirectories = false;
				_dlWatcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite;
				_dlWatcher.Created += (object s, FileSystemEventArgs e) =>
				{
					QueueDownload(e.FullPath);
				};
				_dlWatcher.Renamed += (object s, RenamedEventArgs e) =>
				{
					QueueDownload(e.FullPath);
				};
				_dlWatcher.EnableRaisingEvents = true;
			}
		}
		catch
		{
		}
	}

	private void QueueDownload(string path)
	{
		try
		{
			if (!DownloadsMonitor.Interesting(path) || !IsHandleCreated || IsDisposed)
			{
				return;
			}
			BeginInvoke((Action)(() =>
			{
				if (_dlTimer != null)
				{
					_pendingDownload = path;
					_dlTimer.Stop();
					_dlTimer.Start();
				}
			}));
		}
		catch
		{
		}
	}

	private void FireDownloadBalloon(string path)
	{
		try
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
			{
				return;
			}
			long num = 0L;
			try
			{
				num = new FileInfo(path).Length;
			}
			catch
			{
			}
			if (num > 0)
			{
				_lastBalloonPath = path;
				if (_tray != null)
				{
					_tray.ShowBalloonTip(5000, "发现新下载：" + Path.GetFileName(path), "点击这里查看它是从哪个链接下载的、有哪些路径与占用空间", ToolTipIcon.Info);
				}
			}
		}
		catch
		{
		}
	}

	private void LayoutCaptionButtons()
	{
		if (_btnWinMin != null)
		{
			int num = ClientSize.Width - CaptionButtonWidth * 3;
			_btnWinMin.Location = new Point(num, 0);
			_btnWinMax.Location = new Point(num + CaptionButtonWidth, 0);
			_btnWinClose.Location = new Point(num + CaptionButtonWidth * 2, 0);
			_btnWinMax.IsRestore = (WindowState == FormWindowState.Maximized);
			_btnWinMax.Invalidate();
		}
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		LayoutCaptionButtons();
	}

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ClassStyle |= 0x20000;
			return createParams;
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
		if (_titleIcon != null)
		{
			graphics.DrawImage(_titleIcon, 12, (TitleBarHeight - _titleIcon.Height) / 2, _titleIcon.Width, _titleIcon.Height);
		}
		int num = ((_titleIcon != null) ? 34 : 14);
		TextRenderer.DrawText(graphics, Text, _titleFont, new Rectangle(num, 0, Math.Max(60, ClientSize.Width - num - CaptionButtonWidth * 3 - 10), TitleBarHeight), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 132)
		{
			base.WndProc(ref m);
			if (WindowState == FormWindowState.Normal)
			{
				long num = (long)m.LParam;
				int x = (short)(num & 0xFFFF);
				int y = (short)((num >> 16) & 0xFFFF);
				Point point = PointToClient(new Point(x, y));
				bool flag = point.X < 6;
				bool flag2 = point.X >= ClientSize.Width - 6;
				bool flag3 = point.Y < 6;
				bool flag4 = point.Y >= ClientSize.Height - 6;
				if (flag || flag2 || flag3 || flag4)
				{
					if (flag && flag3)
					{
						m.Result = (IntPtr)13;
					}
					else if (flag2 && flag3)
					{
						m.Result = (IntPtr)14;
					}
					else if (flag && flag4)
					{
						m.Result = (IntPtr)16;
					}
					else if (flag2 && flag4)
					{
						m.Result = (IntPtr)17;
					}
					else if (flag)
					{
						m.Result = (IntPtr)10;
					}
					else if (flag2)
					{
						m.Result = (IntPtr)11;
					}
					else if (flag3)
					{
						m.Result = (IntPtr)12;
					}
					else
					{
						m.Result = (IntPtr)15;
					}
					return;
				}
				if (point.Y < TitleBarHeight)
				{
					m.Result = (IntPtr)2;
					return;
				}
			}
			return;
		}
		if (m.Msg == 36)
		{
			base.WndProc(ref m);
			try
			{
				MINMAXINFO minmaxinfo = (MINMAXINFO)Marshal.PtrToStructure(m.LParam, typeof(MINMAXINFO));
				Screen screen = Screen.FromHandle(Handle);
				Rectangle workingArea = screen.WorkingArea;
				Rectangle bounds = screen.Bounds;
				minmaxinfo.ptMaxPosition.X = workingArea.X - bounds.X;
				minmaxinfo.ptMaxPosition.Y = workingArea.Y - bounds.Y;
				minmaxinfo.ptMaxSize.X = workingArea.Width;
				minmaxinfo.ptMaxSize.Y = workingArea.Height;
				minmaxinfo.ptMinTrackSize.X = MinimumSize.Width;
				minmaxinfo.ptMinTrackSize.Y = MinimumSize.Height;
				Marshal.StructureToPtr(minmaxinfo, m.LParam, fDeleteOld: true);
			}
			catch
			{
			}
			return;
		}
		base.WndProc(ref m);
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if ((_uninstallRunning || _cleanupRunning || ToolOperationGate.IsBusy) && e.CloseReason == CloseReason.UserClosing)
		{
			e.Cancel = true;
			SetStatus("正在处理卸载或清理，请等待操作结束", Theme.Orange);
			return;
		}
		if (!_forceExit && Settings.MinimizeToTray && e.CloseReason == CloseReason.UserClosing && !Program.RestartRequested)
		{
			e.Cancel = true;
			Hide();
			if (!_balloonShown && _tray != null)
			{
				_balloonShown = true;
				try
				{
					_tray.ShowBalloonTip(3000, "溯净仍在后台运行", "点击托盘图标可重新打开；右键托盘图标可退出。", ToolTipIcon.Info);
				}
				catch
				{
				}
			}
		}
		else
		{
			base.OnFormClosing(e);
		}
	}

	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		FinishPageMotion();
		_pageMotionTimer?.Dispose();
		Application.RemoveMessageFilter(this);
		_diskJob++;
		CancelDiskUsage();
		if (_diskCts != null)
		{
			try
			{
				_diskCts.Dispose();
			}
			catch
			{
			}
			_diskCts = null;
		}
		if (_dlWatcher != null)
		{
			try
			{
				_dlWatcher.EnableRaisingEvents = false;
				_dlWatcher.Dispose();
			}
			catch
			{
			}
			_dlWatcher = null;
		}
		if (_dlTimer != null)
		{
			try
			{
				_dlTimer.Stop();
				_dlTimer.Dispose();
			}
			catch
			{
			}
			_dlTimer = null;
		}
		if (_tray != null)
		{
			try
			{
				_tray.Visible = false;
				_tray.Dispose();
			}
			catch
			{
			}
			_tray = null;
		}
		if (_trayMenu != null)
		{
			try
			{
				_trayMenu.Dispose();
			}
			catch
			{
			}
			_trayMenu = null;
		}
		if (_trayIcon != null)
		{
			try
			{
				_trayIcon.Dispose();
			}
			catch
			{
			}
			_trayIcon = null;
		}
		try
		{
			Program.SetExternalHandler(null);
		}
		catch
		{
		}
		base.OnFormClosed(e);
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		Program.SetExternalHandler((string msg) =>
		{
			try
			{
				BeginInvoke((Action)(() =>
				{
					ShowFromTray();
					if (msg != null && msg.StartsWith("ANALYZE\t"))
					{
						string text = msg.Substring(8);
						if (!string.IsNullOrEmpty(text) && (File.Exists(text) || Directory.Exists(text)))
						{
							ShowHome();
							StartAnalysis(text);
						}
					}
					else if (msg == "APPS")
					{
						ShowApps();
					}
				}));
			}
			catch
			{
			}
		});
		if (Program.OpenApps)
		{
			ShowApps();
		}
		if (Program.PreviewBatch != null && Program.PreviewBatch.Count > 0)
		{
			string[] files = Program.PreviewBatch.ToArray();
			Program.PreviewBatch = null;
			try
			{
				ShowHome();
				StartBatch(files);
			}
			catch
			{
			}
		}
		if (!string.IsNullOrEmpty(Program.PreviewDiskPath))
		{
			string diskPath = Program.PreviewDiskPath;
			Program.PreviewDiskPath = "";
			ShowHome();
			StartDiskUsage(diskPath);
			return;
		}
		if (string.IsNullOrEmpty(Program.PreviewPath))
		{
			return;
		}
		string previewPath = Program.PreviewPath;
		Program.PreviewPath = "";
		try
		{
			ShowHome();
			if (File.Exists(previewPath) || Directory.Exists(previewPath))
			{
				StartAnalysis(previewPath);
			}
		}
		catch
		{
		}
	}

	private void ShowHome()
	{
		if (ToolOperationGate.IsBusy) return;
		bool animate = !_home.Visible;
		_appsPage.Visible = false;
		if (_toolsPage != null)
		{
			_toolsPage.Visible = false;
			_toolsPage.Controls.Clear();
		}
		_activeTool = null;
		_home.Visible = true;
		_home.BringToFront();
		if (_btnHeaderApps != null)
		{
			_btnHeaderApps.Text = "已安装应用";
			_btnHeaderApps.Selected = false;
			_btnHeaderTools.Selected = false;
		}
		if (animate)
			AnimatePage(_home);
	}

	private void ShowApps()
	{
		if (ToolOperationGate.IsBusy) return;
		bool animate = !_appsPage.Visible;
		_home.Visible = false;
		if (_toolsPage != null)
		{
			_toolsPage.Visible = false;
			_toolsPage.Controls.Clear();
		}
		_activeTool = null;
		_appsPage.Visible = true;
		_appsPage.BringToFront();
		if (_btnHeaderApps != null)
		{
			_btnHeaderApps.Text = "分析工作台";
			_btnHeaderApps.Selected = true;
			_btnHeaderTools.Selected = false;
		}
		if (!_appsLoaded && !_appsLoading)
		{
			LoadInstalledApps();
		}
		else
		{
			UpdateAppsButtons();
		}
		if (animate)
			AnimatePage(_appsPage);
	}

	private void LoadInstalledApps()
	{
		if (_appsLoading)
		{
			return;
		}
		_appsLoading = true;
		_appsView.SetLoading("正在扫描注册表并统计各应用占用空间…");
		_appsStatus.Text = "正在扫描已安装应用…";
		_appsStatus.ForeColor = Theme.Accent;
		UpdateAppsButtons();
		ThreadPool.QueueUserWorkItem((object param0) =>
		{
			List<InstalledApp> list = null;
			try
			{
				list = InstalledApps.Scan();
			}
			catch
			{
			}
			if (list == null)
			{
				list = new List<InstalledApp>();
			}
			try
			{
				if (!IsDisposed && IsHandleCreated)
				{
					BeginInvoke((Action)(() =>
					{
						_appsLoading = false;
						_appsLoaded = true;
						_appsView.SetApps(list);
						_appsStatus.Text = "已加载 " + list.Count + " 个已安装应用 · 数据来自系统卸载登记表，占用空间优先取登记值，缺失时实时统计";
						_appsStatus.ForeColor = Theme.SubText;
						UpdateAppsButtons();
					}));
				}
			}
			catch
			{
			}
		});
	}

	private static bool IsDriveRoot(string p)
	{
		try
		{
			if (string.IsNullOrEmpty(p))
			{
				return false;
			}
			string text = Path.GetFullPath(p).TrimEnd('\\');
			return text.Length == 2 && text[1] == ':';
		}
		catch
		{
			return false;
		}
	}

	private void UpdateAppsButtons()
	{
		InstalledApp installedApp = ((_appsView == null) ? null : _appsView.SelectedApp);
		bool hasTarget = installedApp != null && !string.IsNullOrEmpty(installedApp.TargetPath) && !IsDriveRoot(installedApp.TargetPath) && (File.Exists(installedApp.TargetPath) || Directory.Exists(installedApp.TargetPath));
		bool hasUninstaller = installedApp != null && (!string.IsNullOrWhiteSpace(installedApp.UninstallString) || !string.IsNullOrWhiteSpace(installedApp.QuietUninstallString));
		if (_btnAppsAnalyze != null)
		{
			_btnAppsAnalyze.Enabled = hasTarget;
		}
		if (_btnAppsUninstall != null)
		{
			_btnAppsUninstall.Enabled = hasTarget || hasUninstaller;
		}
	}

	private void AnalyzeInstalledApp(InstalledApp a, bool autoUninstall)
	{
		if (a == null)
		{
			return;
		}
		bool hasTarget = !string.IsNullOrEmpty(a.TargetPath) && !IsDriveRoot(a.TargetPath) && (File.Exists(a.TargetPath) || Directory.Exists(a.TargetPath));
		string uninstallCommand = !string.IsNullOrWhiteSpace(a.UninstallString) ? a.UninstallString : a.QuietUninstallString;
		if (autoUninstall && !hasTarget && !string.IsNullOrWhiteSpace(uninstallCommand))
		{
			UninstallWithoutAnalysis(a, uninstallCommand);
			return;
		}
		if (IsDriveRoot(a.TargetPath))
		{
			Ui.Info(this, "无法分析整个磁盘", "「" + a.Name + "」登记的可分析路径是磁盘根目录（" + a.TargetPath + "），为避免长时间扫描整个磁盘，已跳过。", "这通常是软件卸载登记信息不规范导致的，可以拖入该软件的具体安装目录或主程序 .exe。");
		}
		else if (!hasTarget)
		{
			Ui.Info(this, "找不到可分析的路径", "「" + a.Name + "」没有可用的安装目录、卸载程序或图标路径。", "该条目可能是已卸载应用的注册表残留，可以在注册表编辑器中检查：\r\n" + a.KeyPath);
		}
		else
		{
			ShowHome();
			StartAnalysis(a.TargetPath);
			_autoUninstallNext = autoUninstall;
		}
	}

	private async void UninstallWithoutAnalysis(InstalledApp app, string command)
	{
		if (_uninstallRunning || _cleanupRunning) return;
		if (!ConfirmDialog.Ask(this, "运行官方卸载程序", "「" + app.Name + "」没有登记可分析的安装路径。将运行系统登记的官方卸载命令：\r\n\r\n" + command + "\r\n\r\n溯净完成后会刷新应用列表，但无法扫描该应用的文件残留。", "运行卸载程序", danger: true))
		{
			return;
		}
		SetStatus("正在运行官方卸载程序…", Theme.Orange);
		var outcome = await RunUninstallerAsync(command);
		int exitCode = outcome.code;
		if (!outcome.ok)
		{
			Ui.Info(this, "官方卸载未完成", outcome.error, "未继续处理文件或注册表残留。你可以确认卸载程序状态后再刷新列表。");
			SetStatus("官方卸载未完成", Theme.Orange);
			return;
		}
		if (!IsUninstallerExitSuccess(exitCode))
		{
			Ui.Info(this, "官方卸载返回异常", "卸载程序退出代码：" + exitCode, "为避免卸载取消或失败时误删程序文件，溯净未继续清理。你仍可重新分析该应用或手动检查卸载状态。");
			SetStatus("官方卸载返回异常，未清理残留", Theme.Orange);
			return;
		}
		LoadInstalledApps();
		Ui.Info(this, "官方卸载已完成", "已运行「" + app.Name + "」的官方卸载程序。", "这条应用记录没有可供溯净扫描的安装路径，因此本次只运行了官方卸载程序并刷新了应用列表。");
	}

	private static bool IsUninstallerExitSuccess(int exitCode)
	{
		// Reboot-required and "product not installed" codes do not prove that
		// the previously scanned files are safe to remove now.
		return exitCode == 0;
	}

	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if (keyData == (Keys.Control | Keys.F))
		{
			if (_appsPage.Visible)
			{
				_appsView.FocusSearch();
				return true;
			}
			if (_home.Visible && _diskView.Visible)
			{
				_diskView.FocusSearch();
				return true;
			}
		}
		if (keyData == (Keys.Control | Keys.O))
		{
			if (_home.Visible)
			{
				PickFile();
				return true;
			}
		}
		if (keyData == Keys.F5 && _home.Visible && _diskView.Visible && !string.IsNullOrEmpty(_diskView.CurrentFolderPath))
		{
			StartDiskUsage(_diskView.CurrentFolderPath);
			return true;
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}

	public bool PreFilterMessage(ref Message m)
	{
		if (m.Msg != 522)
		{
			return false;
		}
		try
		{
			Point position = Cursor.Position;
			int delta = (short)((long)m.WParam >> 16);
			if (_activeTool != null && _activeTool.Visible && _activeTool.IsHandleCreated && _activeTool is IWheelView && _activeTool.RectangleToScreen(_activeTool.ClientRectangle).Contains(position))
			{
				((IWheelView)_activeTool).DoWheel(delta);
				return true;
			}
			CheckList active = CheckList.Active;
			if (active != null && active.IsHandleCreated && active.Visible && active.RectangleToScreen(active.ClientRectangle).Contains(position))
			{
				active.DoWheel(delta);
				return true;
			}
			if (_view != null && _view.Visible && _view.IsHandleCreated && _view.RectangleToScreen(_view.ClientRectangle).Contains(position))
			{
				_view.DoWheel(delta);
				return true;
			}
			if (_batch != null && _batch.Visible && _batch.IsHandleCreated && _batch.RectangleToScreen(_batch.ClientRectangle).Contains(position))
			{
				_batch.DoWheel(delta);
				return true;
			}
			if (_appsView != null && _appsView.Visible && _appsView.IsHandleCreated && _appsView.RectangleToScreen(_appsView.ClientRectangle).Contains(position))
			{
				_appsView.DoWheel(delta);
				return true;
			}
			if (_diskView != null && _diskView.Visible && _diskView.IsHandleCreated && _diskView.RectangleToScreen(_diskView.ClientRectangle).Contains(position))
			{
				_diskView.DoWheel(delta);
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private void SetStatus(string text, Color c)
	{
		_status.Text = text;
		_status.ForeColor = c;
	}

	private void PickFile()
	{
		using OpenFileDialog openFileDialog = new OpenFileDialog();
		openFileDialog.Title = "选择应用、快捷方式或任意文件（可多选批量分析）";
		openFileDialog.Filter = "程序和快捷方式 (*.exe;*.lnk;*.msi;*.bat)|*.exe;*.lnk;*.msi;*.bat|所有文件 (*.*)|*.*";
		openFileDialog.CheckFileExists = true;
		openFileDialog.Multiselect = true;
		if (openFileDialog.ShowDialog(this) == DialogResult.OK)
		{
			if (openFileDialog.FileNames.Length > 1)
			{
				StartBatch(openFileDialog.FileNames);
			}
			else if (openFileDialog.FileNames.Length == 1)
			{
				StartAnalysis(openFileDialog.FileNames[0]);
			}
		}
	}

	private void CancelDiskUsage()
	{
		try
		{
			if (_diskCts != null)
			{
				_diskCts.Cancel();
			}
		}
		catch
		{
		}
	}

	private void OpenDiskLocation(string path)
	{
		try
		{
			if (Directory.Exists(path))
			{
				Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"")
				{
					UseShellExecute = true
				});
			}
			else if (File.Exists(path))
			{
				Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"")
				{
					UseShellExecute = true
				});
			}
		}
		catch (Exception ex)
		{
			SetStatus("无法打开位置：" + ex.Message, Theme.Orange);
		}
	}

	private void StartDiskUsage(string path)
	{
		if (_uninstallRunning || _cleanupRunning || ToolOperationGate.IsBusy) return;
		if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
		{
			SetStatus("找不到要分析的磁盘或文件夹", Theme.Orange);
			return;
		}
		_job++;
		_diskJob++;
		int job = _diskJob;
		CancelDiskUsage();
		try
		{
			if (_diskCts != null)
			{
				_diskCts.Dispose();
			}
		}
		catch
		{
		}
		_diskCts = new CancellationTokenSource();
		CancellationToken token = _diskCts.Token;
		_analyzing = true;
		_res = null;
		_batchResults = null;
		_autoUninstallNext = false;
		ShowHome();
		_view.Visible = false;
		_batch.Visible = false;
		_diskView.Visible = true;
		_diskView.BringToFront();
		_btnCopy.Enabled = false;
		_btnExport.Enabled = false;
		_btnDanger.Enabled = false;
		_btnDanger.Text = "容量分析 · 只读模式";
		_drop.Busy = true;
		_drop.BusyText = "正在统计 " + path;
		_diskView.ShowLoading(path);
		SetStatus("正在只读统计磁盘 / 文件夹占用…", Theme.SubText);
		Stopwatch watch = Stopwatch.StartNew();
		ThreadPool.QueueUserWorkItem(delegate
		{
			try
			{
				DiskUsageEntry root = DiskUsageScanner.Scan(path, delegate(DiskScanProgress progress)
				{
					if (job != _diskJob || IsDisposed)
					{
						return;
					}
					try
					{
						BeginInvoke((Action)(() =>
						{
							if (job == _diskJob)
							{
								_drop.BusyText = $"{progress.Files:N0} 文件 · {Gfx.FormatSize(progress.Bytes)}";
								_diskView.UpdateProgress(progress);
							}
						}));
					}
					catch
					{
					}
				}, token);
				watch.Stop();
				BeginInvoke((Action)(() =>
				{
					if (job == _diskJob)
					{
						_analyzing = false;
						_drop.Busy = false;
						_diskView.ShowResult(root, watch.Elapsed);
						SetStatus($"容量分析完成 · {root.FileCount:N0} 个文件 · {Gfx.FormatSize(root.Size)} · 已标注删除建议 · 只读模式", Theme.Green);
					}
				}));
			}
			catch (OperationCanceledException)
			{
				if (job != _diskJob || IsDisposed)
				{
					return;
				}
				try
				{
					BeginInvoke((Action)(() =>
					{
						_analyzing = false;
						_drop.Busy = false;
						_diskView.ShowError("扫描已由用户取消", cancelled: true);
						SetStatus("已取消容量分析 · 未修改任何文件", Theme.SubText);
					}));
				}
				catch
				{
				}
			}
			catch (Exception ex)
			{
				if (job != _diskJob || IsDisposed)
				{
					return;
				}
				try
				{
					BeginInvoke((Action)(() =>
					{
						_analyzing = false;
						_drop.Busy = false;
						_diskView.ShowError(ex.Message);
						SetStatus("容量分析失败：" + ex.Message, Theme.Orange);
					}));
				}
				catch
				{
				}
			}
		});
	}

	private void StartAnalysis(string path)
	{
		if (_uninstallRunning || _cleanupRunning || ToolOperationGate.IsBusy) return;
		if (IsDriveRoot(path))
		{
			StartDiskUsage(path);
			return;
		}
		_diskJob++;
		CancelDiskUsage();
		_diskView.Visible = false;
		_job++;
		int job = _job;
		_analyzing = true;
		_res = null;
		_batchResults = null;
		_autoUninstallNext = false;
		ShowHome();
		_batch.Visible = false;
		_view.Visible = true;
		_view.BringToFront();
		_btnCopy.Enabled = false;
		_btnExport.Enabled = false;
		_btnDanger.Enabled = false;
		_btnDanger.Text = "彻底卸载 / 强制删除";
		string fname = path;
		try
		{
			fname = Path.GetFileName(path);
		}
		catch
		{
		}
		_drop.Busy = true;
		_drop.BusyText = "读取 " + fname;
		_view.ShowLoading("正在分析：" + fname);
		SetStatus("正在分析…", Theme.SubText);
		try
		{
			ThreadPool.QueueUserWorkItem((object state) =>
			{
				RunAnalysis(job, path, fname);
			});
		}
		catch
		{
		}
	}

	private void RunAnalysis(int job, string path, string fname)
	{
		try
		{
			AnalysisResult r = Analyzer.Analyze(path, (string msg) =>
			{
				if (job != _job)
				{
					return;
				}
				try
				{
					BeginInvoke((Action)(() =>
					{
						if (job == _job)
						{
							_drop.BusyText = msg;
							_view.ShowLoading("正在分析：" + fname + "  ·  " + msg);
						}
					}));
				}
				catch
				{
				}
			});
			if (job != _job)
			{
				return;
			}
			try
			{
				BeginInvoke((Action)(() =>
				{
					if (job == _job)
					{
						FinishAnalysis(r);
					}
				}));
			}
			catch
			{
			}
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			if (job != _job)
			{
				return;
			}
			try
			{
				BeginInvoke((Action)(() =>
				{
					if (job == _job)
					{
						FailAnalysis(ex2.Message);
					}
				}));
			}
			catch
			{
			}
		}
	}

	private Bitmap LoadIconFor(AnalysisResult r)
	{
		string[] array = new string[2] { r.IconPath, r.InputPath };
		string[] array2 = array;
		foreach (string text in array2)
		{
			try
			{
				if (string.IsNullOrEmpty(text) || !File.Exists(text))
				{
					continue;
				}
				string text2 = Path.GetExtension(text).ToLowerInvariant();
				if (!(text2 != ".exe") || !(text2 != ".lnk") || !(text2 != ".ico") || !(text2 != ".msi"))
				{
					Icon icon = Icon.ExtractAssociatedIcon(text);
					if (icon != null)
					{
						Bitmap result = icon.ToBitmap();
						icon.Dispose();
						return result;
					}
				}
			}
			catch
			{
			}
		}
		return null;
	}

	private void FinishAnalysis(AnalysisResult r)
	{
		_res = r;
		_analyzing = false;
		_drop.Busy = false;
		Bitmap bitmap = LoadIconFor(r);
		_view.ShowResult(r, bitmap);
		_btnCopy.Enabled = true;
		_btnExport.Enabled = true;
		List<PathEntry> list = Cleaner.BuildDeletePlan(r);
		if (r.SystemProtected)
		{
			_btnDanger.Enabled = false;
			_btnDanger.Text = "系统目录 · 禁止删除";
		}
		else if (list.Count > 0)
		{
			_btnDanger.Enabled = true;
			bool flag = r.UninstallKeyPath != "" || r.InstallLocationFromReg != "" || r.IsDir || r.Category.StartsWith("便携程序");
			_btnDanger.Text = (flag ? "彻底卸载 / 强制删除" : "强制删除此文件…");
		}
		else
		{
			_btnDanger.Enabled = false;
			_btnDanger.Text = "无可删除项";
		}
		SetStatus($"分析完成 · 用时 {r.ElapsedSeconds:0.0} 秒 · {r.Entries.Count} 条相关路径 · 合计 {Gfx.FormatSize(r.TotalBytes)} · 删除建议：{DeletionAdvisor.Label(r.TopAdvice)}", Theme.Green);
		if (Program.AutoUninstall || _autoUninstallNext)
		{
			Program.AutoUninstall = false;
			_autoUninstallNext = false;
			BeginInvoke((Action)(() =>
			{
				StartUninstall();
			}));
		}
	}

	private void FailAnalysis(string msg)
	{
		_res = null;
		_analyzing = false;
		_drop.Busy = false;
		_view.ShowEmpty();
		_btnCopy.Enabled = false;
		_btnExport.Enabled = false;
		_btnDanger.Enabled = false;
		_btnDanger.Text = "彻底卸载 / 强制删除";
		SetStatus("分析失败：" + msg, Theme.Red);
	}

	private void UnlockFile(string path)
	{
		if (_uninstallRunning || _cleanupRunning || ToolOperationGate.IsBusy) return;
		List<string> lockers = FileLocker.GetLockers(path, out List<int> pids, out Dictionary<int, long> approved);
		if (pids.Count == 0) { SetStatus("当前没有可处理的占用进程", Theme.SubText); return; }
		if (!ConfirmDialog.Ask(this, "结束占用进程", "以下进程可能有未保存的数据：\r\n" + string.Join("\r\n", lockers) +
			"\r\n\r\n建议先保存工作并手动关闭程序。确定强制结束这些进程吗？", "结束进程", danger: true)) return;
		int num = FileLocker.KillLockers(path, approved);
		if (num > 0)
		{
			SetStatus("已结束 " + num + " 个占用进程，正在刷新分析结果…", Theme.Green);
			if (_res != null)
			{
				string inputPath = _res.InputPath;
				StartAnalysis(inputPath);
			}
		}
		else
		{
			SetStatus("没有可结束的占用进程（或该进程受系统保护）", Theme.SubText);
		}
	}

	private void StartBatch(string[] files)
	{
		if (_uninstallRunning || _cleanupRunning || ToolOperationGate.IsBusy) return;
		_diskJob++;
		CancelDiskUsage();
		_diskView.Visible = false;
		_job++;
		int job = _job;
		_analyzing = true;
		_res = null;
		_batchResults = null;
		_autoUninstallNext = false;
		ShowHome();
		_view.Visible = false;
		_batch.Visible = true;
		_batch.BringToFront();
		_btnCopy.Enabled = false;
		_btnExport.Enabled = false;
		_btnDanger.Enabled = false;
		_btnDanger.Text = "彻底卸载 / 强制删除";
		_drop.Busy = true;
		_drop.BusyText = "批量分析 " + files.Length + " 个项目…";
		_batch.ShowLoading("正在批量分析 " + files.Length + " 个项目…");
		SetStatus("批量分析中…", Theme.SubText);
		List<string> paths = new List<string>(files);
		ThreadPool.QueueUserWorkItem((object param0) =>
		{
			List<AnalysisResult> results = new List<AnalysisResult>();
			for (int i = 0; i < paths.Count; i++)
			{
				if (job != _job)
				{
					return;
				}
				string nm;
				string text = (nm = paths[i]);
				try
				{
					nm = Path.GetFileName(text);
				}
				catch
				{
				}
				int cur = i + 1;
				try
				{
					BeginInvoke((Action)(() =>
					{
						if (job == _job)
						{
							_drop.BusyText = "批量分析 " + cur + "/" + paths.Count + "：" + nm;
							_batch.ShowLoading("正在批量分析 " + cur + "/" + paths.Count + "：" + nm);
						}
					}));
				}
				catch
				{
				}
				try
				{
					AnalysisResult item = Analyzer.Analyze(text, null);
					results.Add(item);
				}
				catch
				{
				}
			}
			if (job != _job)
			{
				return;
			}
			results.Sort((AnalysisResult a, AnalysisResult b) => b.TotalBytes.CompareTo(a.TotalBytes));
			try
			{
				BeginInvoke((Action)(() =>
				{
					if (job == _job)
					{
						FinishBatch(results);
					}
				}));
			}
			catch
			{
			}
		});
	}

	private void FinishBatch(List<AnalysisResult> results)
	{
		_analyzing = false;
		_drop.Busy = false;
		_batchResults = results;
		_batch.ShowBatch(results);
		_btnCopy.Enabled = false;
		_btnDanger.Enabled = false;
		_btnExport.Enabled = results.Count > 0;
		long num = 0L;
		foreach (AnalysisResult result in results)
		{
			num += result.TotalBytes;
		}
		SetStatus("批量分析完成 · " + results.Count + " 项 · 合计 " + Gfx.FormatSize(num) + " · 点击任意一行查看详情", Theme.Green);
	}

	private void CopyReport()
	{
		if (_res == null || !_view.Visible)
		{
			return;
		}
		try
		{
			Clipboard.SetText(Formatter.Report(_res));
			SetStatus("分析报告已复制到剪贴板", Theme.Green);
		}
		catch
		{
		}
	}

	private static string SafeFileName(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "报告";
		}
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in s)
		{
			if (c < ' ' || "<>:\"/\\|?*".IndexOf(c) >= 0)
			{
				stringBuilder.Append('_');
			}
			else
			{
				stringBuilder.Append(c);
			}
		}
		string text = stringBuilder.ToString().Trim();
		if (!(text == ""))
		{
			return text;
		}
		return "报告";
	}

	private void ExportReport()
	{
		try
		{
			if (_view.Visible && _res != null)
			{
				using (SaveFileDialog saveFileDialog = new SaveFileDialog())
				{
					saveFileDialog.Title = "导出分析报告";
					saveFileDialog.FileName = SafeFileName(_res.DisplayName) + "_溯净报告.txt";
					saveFileDialog.Filter = "文本报告 (*.txt)|*.txt|Markdown 报告 (*.md)|*.md|网页报告 (*.html)|*.html|界面截图 (*.png)|*.png";
					saveFileDialog.FilterIndex = 1;
					if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
					{
						switch (Path.GetExtension(saveFileDialog.FileName).ToLowerInvariant())
						{
						case ".png":
						{
							SetStatus("正在生成界面截图…", Theme.SubText);
							_home.Refresh();
							using (Bitmap bitmap = new Bitmap(_home.Width, _home.Height))
							{
								_home.DrawToBitmap(bitmap, new Rectangle(0, 0, _home.Width, _home.Height));
								bitmap.Save(saveFileDialog.FileName, ImageFormat.Png);
							}
							break;
						}
						case ".md":
							File.WriteAllText(saveFileDialog.FileName, Formatter.ReportMarkdown(_res), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
							break;
						case ".html":
						case ".htm":
							File.WriteAllText(saveFileDialog.FileName, Formatter.ReportHtml(_res), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
							break;
						default:
							File.WriteAllText(saveFileDialog.FileName, Formatter.Report(_res), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
							break;
						}
						SetStatus("报告已导出：" + saveFileDialog.FileName, Theme.Green);
					}
					return;
				}
			}
			if (!_batch.Visible || _batchResults == null)
			{
				return;
			}
			using SaveFileDialog saveFileDialog2 = new SaveFileDialog();
			saveFileDialog2.Title = "导出批量占用排行";
			saveFileDialog2.FileName = "溯净_批量占用排行.txt";
			saveFileDialog2.Filter = "文本报告 (*.txt)|*.txt";
			if (saveFileDialog2.ShowDialog(this) == DialogResult.OK)
			{
				File.WriteAllText(saveFileDialog2.FileName, Formatter.BatchText(_batchResults), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				SetStatus("批量排行已导出：" + saveFileDialog2.FileName, Theme.Green);
			}
		}
		catch (Exception ex)
		{
			Ui.Info(this, "导出失败", ex.Message, "");
		}
	}

	private async void StartUninstall()
	{
		if (_analyzing || _uninstallRunning || _cleanupRunning || ToolOperationGate.IsBusy) return;
		if (_res == null)
		{
			return;
		}
		AnalysisResult res = _res;
		string uninstallCommand = !string.IsNullOrWhiteSpace(res.UninstallString) ? res.UninstallString : res.QuietUninstallString;
		List<PathEntry> list = Cleaner.BuildDeletePlan(res);
		if (list.Count == 0 && string.IsNullOrWhiteSpace(uninstallCommand))
		{
			return;
		}
		int num = 2;
		if (!string.IsNullOrWhiteSpace(uninstallCommand))
		{
			using ChoiceDialog choiceDialog = new ChoiceDialog(res.DisplayName, uninstallCommand);
			if (choiceDialog.ShowDialog(this) != DialogResult.OK || choiceDialog.Choice == 0)
			{
				return;
			}
			num = choiceDialog.Choice;
		}
		if (num != 1 && list.Count == 0)
		{
			Ui.Info(this, "没有可清理项目", "没有找到可安全处理的残留项目。", "可以运行官方卸载程序，或检查该应用登记的安装路径是否正确。");
			return;
		}
		List<PathEntry> list2 = list;
		string note = "";
		if (num == 1)
		{
			SetStatus("正在运行官方卸载程序，请在弹出的窗口中完成卸载…", Theme.Orange);
			List<PathEntry> listBefore = Cleaner.FilterExisting(Cleaner.BuildDialogItems(res));
			int numBefore = listBefore.Count;
			long bytesBefore = 0L;
			foreach (PathEntry item in listBefore)
			{
				bytesBefore += item.Bytes;
			}
			var outcome = await RunUninstallerAsync(uninstallCommand);
			int exitCode = outcome.code;
			if (!outcome.ok)
			{
				Ui.Info(this, "官方卸载未完成", outcome.error, "未继续清理剩余项目。请确认卸载程序状态后，再重新分析并处理残留。");
				SetStatus("官方卸载未完成，未清理残留", Theme.Orange);
				return;
			}
			if (!IsUninstallerExitSuccess(exitCode))
			{
				Ui.Info(this, "官方卸载返回异常", "卸载程序退出代码：" + exitCode, "为避免卸载取消或失败时误删程序文件，溯净未继续清理。你仍可重新分析该应用或手动检查卸载状态。");
				SetStatus("官方卸载返回异常，未清理残留", Theme.Orange);
				return;
			}
			SetStatus("官方卸载程序已结束，正在对比卸载前后…", Theme.SubText);
			List<PathEntry> listAfter = Cleaner.FilterExisting(listBefore);
			int numAfter = listAfter.Count;
			long bytesAfter = 0L;
			foreach (PathEntry item in listAfter)
			{
				bytesAfter += item.Bytes;
			}
			long bytesGone = Math.Max(0L, bytesBefore - bytesAfter);
			string diffText = "【卸载前后对比】\r\n卸载前残留：" + numBefore.ToString() + " 项（" + Gfx.FormatSize(bytesBefore) + "）\r\n官方卸载程序清除了：" + (numBefore - numAfter).ToString() + " 项（" + Gfx.FormatSize(bytesGone) + "）\r\n仍未清除：" + numAfter.ToString() + " 项（" + Gfx.FormatSize(bytesAfter) + "）";
			if (numAfter == 0)
			{
				Ui.Info(this, "官方卸载已完成", "官方卸载程序已结束，未发现残留文件或注册表项。", diffText);
				AfterCleanup(res);
				return;
			}
			note = "官方卸载前后对比：卸载前 " + numBefore.ToString() + " 项 → 仍残留 " + numAfter.ToString() + " 项（官方已清除 " + (numBefore - numAfter).ToString() + " 项）。\r\n以下是它留下的残留项，确认后将一并强制清除。";
			list2 = listAfter;
		}
		else
		{
			list2 = Cleaner.BuildDialogItems(res);
			if (list2.Count == 0)
			{
				list2 = list;
			}
		}
		List<PathEntry> list3 = null;
		bool safeDelete = true;
		bool restorePoint = false;
		using (UninstallDialog uninstallDialog = new UninstallDialog(res.DisplayName, list2, note))
		{
			if (uninstallDialog.ShowDialog(this) != DialogResult.OK)
			{
				return;
			}
			list3 = Cleaner.NormalizeSelection(uninstallDialog.SelectedItems);
			safeDelete = uninstallDialog.SafeDelete;
			restorePoint = uninstallDialog.RestorePoint;
		}
		if (list3 != null && list3.Count != 0)
		{
			ExecuteDelete(list3, res, safeDelete, restorePoint);
		}
	}

	private async Task<(bool ok, int code, string error)> RunUninstallerAsync(string command)
	{
		_uninstallRunning = true;
		_btnDanger.Enabled = false;
		try
		{
			return await Task.Run(() =>
			{
				bool ok = RunUninstaller(command, out int code, out string error);
				return (ok, code, error);
			});
		}
		finally
		{
			_uninstallRunning = false;
			if (!IsDisposed) _btnDanger.Enabled = _res != null && !_res.SystemProtected;
		}
	}

	private bool RunUninstaller(string cmdline, out int exitCode, out string error)
	{
		exitCode = -1;
		error = "";
		if (string.IsNullOrWhiteSpace(cmdline))
		{
			error = "没有可运行的卸载命令。";
			return false;
		}
		try
		{
			ProcessStartInfo processStartInfo = UninstallerCommand.Parse(cmdline);
			using Process process = Process.Start(processStartInfo);
			if (process == null)
			{
				error = "Windows 没有启动卸载程序。";
				return false;
			}
			if (!process.WaitForExit(1200000))
			{
				error = "卸载程序运行超过 20 分钟，当前可能仍在运行。溯净已停止后续残留清理。";
				return false;
			}
			exitCode = process.ExitCode;
			return true;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
	}

	private async void ExecuteDelete(List<PathEntry> selected, AnalysisResult r, bool safeDelete, bool restorePoint)
	{
		if (_cleanupRunning) return;
		_cleanupRunning = true;
		_btnDanger.Enabled = false;
		string text = null;
		string text2 = null;
		bool completed = false;
		try
		{
			string text3 = "";
			if (restorePoint)
			{
				SetStatus("正在尝试创建系统还原点…", Theme.Orange);
				string msg = await Task.Run(() => { RestorePointHelper.TryCreate(out string message); return message; });
				text3 = text3 + "系统还原点：" + msg + "\r\n";
			}
			string text4 = "";
			if (safeDelete || selected.Exists(item => item.IsRegistry && !item.IsService && !item.IsTask))
			{
				SetStatus("正在备份注册表…", Theme.Orange);
				text4 = await Task.Run(() => Cleaner.BackupRegistry(selected, AppDomain.CurrentDomain.BaseDirectory));
				bool hasRegistrySelection = false;
				foreach (PathEntry item in selected)
				{
					if (item.IsRegistry && !item.IsService && !item.IsTask)
					{
						hasRegistrySelection = true;
						break;
					}
				}
				if (hasRegistrySelection && text4 == "")
				{
					Ui.Info(this, "注册表备份失败", "没有成功导出任何选中的注册表项。", "为避免在安全删除模式下无备份地移除注册表项，本次没有执行清理。请检查程序目录写入权限，或以管理员身份重新运行后重试。");
					SetStatus("注册表备份失败，未执行清理", Theme.Orange);
					return;
				}
				if (text4 != "")
				{
					text3 = text3 + "注册表已备份到：" + text4 + "\r\n";
				}
			}
			text = Cleaner.WritePlan(selected, safeDelete);
			text2 = Path.Combine(Path.GetTempPath(), "apptrace_result_" + Guid.NewGuid().ToString("N") + ".txt");
			SetStatus("正在删除…", Theme.Orange);
			bool flag = false;
			if (Cleaner.NeedAdmin(selected))
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(Application.ExecutablePath, "--apply-plan \"" + text + "\" \"" + text2 + "\"");
				processStartInfo.UseShellExecute = true;
				processStartInfo.Verb = "runas";
				try
				{
					using Process process = Process.Start(processStartInfo);
					if (process == null)
					{
						throw new InvalidOperationException("Windows 没有启动管理员清理进程。");
					}
					await Task.Run(() => process.WaitForExit());
					if (process.ExitCode != 0)
					{
						throw new InvalidOperationException("管理员清理进程退出代码：" + process.ExitCode);
					}
					flag = true;
				}
				catch (Win32Exception)
				{
					Ui.Info(this, "需要管理员权限", "已取消管理员授权，未执行任何删除。", "删除系统级目录（如 Program Files、ProgramData）、系统服务、计划任务或 HKLM 注册表项需要管理员权限。\r\n\r\n你可以重新点击「彻底卸载 / 强制删除」，在弹出用户账户控制窗口时选择「是」。");
					SetStatus("已取消（需要管理员权限）", Theme.SubText);
					return;
				}
			}
			else
			{
				if (await Task.Run(() => Cleaner.ApplyPlan(text, text2)) != 0)
				{
					throw new InvalidOperationException("清理计划未能完整执行或写入结果。");
				}
				flag = true;
			}
			List<string> list = new List<string>();
			if (flag && File.Exists(text2))
			{
				list.AddRange(File.ReadAllLines(text2, Encoding.UTF8));
			}
			else
			{
				throw new InvalidOperationException("清理进程没有生成结果文件，应用状态保持不变。");
			}
			string text5 = Formatter.FormatResults(list, out var okCount, out var failCount, out var skippedCount);
			List<string> listOk = new List<string>();
			foreach (string item in list)
			{
				string[] array = item.Split('\t');
				if (array.Length >= 3 && array[0] == "OK" && array[1] == "B")
				{
					listOk.Add(array[2]);
				}
			}
			string quarantineTip = "";
			if (listOk.Count > 0 || text4 != "")
			{
				try
				{
					string recordFile = QuarantineStore.WriteRecord(r.DisplayName, text4, listOk);
					if (!string.IsNullOrEmpty(recordFile))
					{
						List<string> recordFeatures = new List<string>();
						if (listOk.Count > 0)
						{
							recordFeatures.Add("移入回收站的文件可还原");
						}
						if (text4 != "")
						{
							recordFeatures.Add("注册表备份可回滚");
						}
						quarantineTip = "\r\n\r\n已记录到「工具箱 → 隔离区 · 备份与回滚」：" + string.Join("；", recordFeatures) + "（保留 30 天）。";
					}
				}
				catch
				{
				}
			}
			string text6 = $"成功 {okCount} 项 · 失败 {failCount} 项 · 跳过 {skippedCount} 项 · 共 {selected.Count} 项";
			if (text4 != "")
			{
				text6 += " · 注册表已备份";
			}
			string resultTitle = (failCount > 0) ? "清理结束（部分失败）" : ((skippedCount > 0) ? "清理结束（有项目跳过）" : "清理完成");
			Ui.Info(this, resultTitle, text6, text3 + text5 + quarantineTip);
			completed = true;
		}
		catch (Exception ex2)
		{
			Ui.Info(this, "执行出错", ex2.Message, "");
		}
		finally
		{
			_cleanupRunning = false;
			if (!IsDisposed) _btnDanger.Enabled = _res != null && !_res.SystemProtected;
			try
			{
				if (text != null)
				{
					File.Delete(text);
				}
			}
			catch
			{
			}
			try
			{
				if (text2 != null)
				{
					File.Delete(text2);
				}
			}
			catch
			{
			}
		}
		if (completed)
		{
			AfterCleanup(r);
		}
	}

	private void AfterCleanup(AnalysisResult r)
	{
		_res = null;
		try
		{
			if (File.Exists(r.InputPath) || Directory.Exists(r.InputPath))
			{
				StartAnalysis(r.InputPath);
				return;
			}
		}
		catch
		{
		}
		_view.ShowEmpty();
		_btnCopy.Enabled = false;
		_btnExport.Enabled = false;
		_btnDanger.Enabled = false;
		_btnDanger.Text = "彻底卸载 / 强制删除";
		_drop.Busy = false;
		SetStatus("已清理 · " + r.DisplayName + " 已删除，可拖入其他文件继续分析", Theme.Green);
	}
}
