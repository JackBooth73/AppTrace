using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace AppTrace;

/// <summary>启动项 / 服务 / 计划任务 管理器页面（工具箱）。</summary>
public class StartupManagerView : Control, IWheelView
{
	private const int ListTop = 108;

	private const int RowH = 64;

	private readonly GlassInput _search;

	private readonly RButton _tabStartup;

	private readonly RButton _tabServices;

	private readonly RButton _tabTasks;

	private readonly RButton _btnBack;

	private readonly RButton _btnRefresh;

	private readonly RButton _btnOpen;

	private readonly RButton _btnDelete;

	private readonly RButton _btnToggle;

	private readonly Font _fTitle = Theme.F("Microsoft YaHei UI", 15f, FontStyle.Bold);

	private readonly Font _fSub = Theme.F("Microsoft YaHei UI", 9f);

	private readonly Font _fName = Theme.F("Microsoft YaHei UI", 9.5f, FontStyle.Bold);

	private readonly Font _fCmd = Theme.F("Consolas", 8.5f);

	private readonly Font _fChip = Theme.F("Microsoft YaHei UI", 7.5f, FontStyle.Bold);

	private readonly Font _fSmall = Theme.F("Microsoft YaHei UI", 8f);

	private List<StartupItem> _all = new List<StartupItem>();

	private readonly List<StartupItem> _shown = new List<StartupItem>();

	private int _tab;

	private int _selected = -1;

	private int _hover = -1;

	private int _scroll;

	private bool _loading = true;

	private string _message = "";

	private Color _messageColor = Theme.SubText;

	private bool _thumbDrag;

	private bool _sbHover;

	private int _dragY;

	private int _dragScroll;

	private bool _busy;

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

	public event Action BackRequested;

	public StartupManagerView()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Theme.Bg;
		_search = new GlassInput();
		_search.Box.TextChanged += delegate
		{
			Refilter();
		};
		_search.Box.HandleCreated += delegate
		{
			try
			{
				SendMessage(_search.Box.Handle, 5377, IntPtr.Zero, "搜索名称 / 命令 / 路径…");
			}
			catch
			{
			}
		};
		Controls.Add(_search);
		_tabStartup = MakeTab();
		_tabServices = MakeTab();
		_tabTasks = MakeTab();
		_tabStartup.Click += delegate
		{
			SetTab(0);
		};
		_tabServices.Click += delegate
		{
			SetTab(1);
		};
		_tabTasks.Click += delegate
		{
			SetTab(2);
		};
		Controls.Add(_tabStartup);
		Controls.Add(_tabServices);
		Controls.Add(_tabTasks);
		_btnBack = MakeButton("← 返回", 76);
		_btnRefresh = MakeButton("刷新", 64);
		_btnOpen = MakeButton("打开位置", 88);
		_btnDelete = MakeButton("删除", 64);
		_btnToggle = MakeButton("禁用", 72);
		_btnBack.Click += delegate
		{
			BackRequested?.Invoke();
		};
		_btnRefresh.Click += delegate
		{
			Reload();
		};
		_btnOpen.Click += delegate
		{
			OpenSelected();
		};
		_btnDelete.Click += delegate
		{
			DeleteSelected();
		};
		_btnToggle.Click += delegate
		{
			ToggleSelected();
		};
		Controls.Add(_btnBack);
		Controls.Add(_btnRefresh);
		Controls.Add(_btnOpen);
		Controls.Add(_btnDelete);
		Controls.Add(_btnToggle);
		LayoutControls();
		Reload();
	}

	private RButton MakeTab()
	{
		return new RButton
		{
			Text = "标签",
			Size = new Size(120, 30),
			Font = Theme.F("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Theme.Border,
			ShowBorder = false,
			Radius = 15
		};
	}

	private RButton MakeButton(string text, int width)
	{
		return new RButton
		{
			Text = text,
			Size = new Size(width, 34),
			Font = Theme.F("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Color.Empty,
			ShowBorder = false
		};
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		LayoutControls();
		ClampScroll();
		Invalidate();
	}

	private void LayoutControls()
	{
		if (_search == null)
		{
			return;
		}
		_search.Location = new Point(Math.Max(300, Width - 24 - 240), 68);
		_search.Size = new Size(240, 34);
		int x = 26;
		PlaceTab(_tabStartup, ref x, 70);
		PlaceTab(_tabServices, ref x, 70);
		PlaceTab(_tabTasks, ref x, 70);
		int right = Width - 24;
		int y = Height - 46;
		foreach (RButton b in new RButton[5] { _btnToggle, _btnDelete, _btnOpen, _btnRefresh, _btnBack })
		{
			b.Location = new Point(right - b.Width, y);
			right = b.Left - 8;
		}
	}

	private static void PlaceTab(RButton b, ref int x, int y)
	{
		b.Location = new Point(x, y);
		x += b.Width + 8;
	}

	public void DoWheel(int delta)
	{
		_scroll -= (int)Math.Round(delta / 120.0 * RowH * 2);
		ClampScroll();
		Invalidate();
	}

	private int MaxScroll()
	{
		int viewport = Math.Max(20, Height - 56 - ListTop - 8);
		return Math.Max(0, (_shown?.Count ?? 0) * RowH - viewport);
	}

	private void ClampScroll()
	{
		_scroll = Math.Max(0, Math.Min(MaxScroll(), _scroll));
	}

	protected override void OnMouseWheel(MouseEventArgs e)
	{
		base.OnMouseWheel(e);
		DoWheel(e.Delta);
	}

	private StartupItem SelectedItem
	{
		get
		{
			if (_selected < 0 || _selected >= _shown.Count)
			{
				return null;
			}
			return _shown[_selected];
		}
	}

	private void Reload()
	{
		_loading = true;
		_busy = false;
		_all = new List<StartupItem>();
		_shown.Clear();
		_selected = -1;
		_hover = -1;
		Invalidate();
		UpdateTabTexts();
		UpdateButtons();
		ThreadPool.QueueUserWorkItem(delegate
		{
			List<StartupItem> list = null;
			try
			{
				list = StartupManager.Scan();
			}
			catch
			{
			}
			if (list == null)
			{
				list = new List<StartupItem>();
			}
			try
			{
				if (!IsDisposed && IsHandleCreated)
				{
					BeginInvoke((Action)(() =>
					{
						_all = list;
						_loading = false;
						UpdateTabTexts();
						Refilter();
					}));
				}
			}
			catch
			{
			}
		});
	}

	private void UpdateTabTexts()
	{
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		foreach (StartupItem item in _all)
		{
			switch (item.Kind)
			{
			case "启动项":
				num++;
				break;
			case "服务":
				num2++;
				break;
			case "计划任务":
				num3++;
				break;
			}
		}
		_tabStartup.Text = ((_loading && _all.Count == 0) ? "启动项" : ("启动项 " + num));
		_tabServices.Text = ((_loading && _all.Count == 0) ? "服务" : ("服务 " + num2));
		_tabTasks.Text = ((_loading && _all.Count == 0) ? "计划任务" : ("计划任务 " + num3));
		_tabStartup.Width = Math.Max(84, TextRenderer.MeasureText(_tabStartup.Text, _tabStartup.Font, new Size(400, 40), TextFormatFlags.NoPadding).Width + 34);
		_tabServices.Width = Math.Max(72, TextRenderer.MeasureText(_tabServices.Text, _tabServices.Font, new Size(400, 40), TextFormatFlags.NoPadding).Width + 34);
		_tabTasks.Width = Math.Max(84, TextRenderer.MeasureText(_tabTasks.Text, _tabTasks.Font, new Size(400, 40), TextFormatFlags.NoPadding).Width + 34);
		UpdateTabStyles();
		LayoutControls();
	}

	private void UpdateTabStyles()
	{
		RButton[] array = new RButton[3] { _tabStartup, _tabServices, _tabTasks };
		for (int i = 0; i < array.Length; i++)
		{
			bool flag = i == _tab;
			array[i].Fill = (flag ? Theme.Primary : Theme.Surface2);
			array[i].FillHover = (flag ? Theme.PrimaryHover : Theme.ButtonHover);
			array[i].TextCol = (flag ? Color.White : Theme.Text);
			array[i].ForeColor = array[i].TextCol;
			array[i].Invalidate();
		}
	}

	private void SetTab(int tab)
	{
		if (_tab != tab)
		{
			_tab = tab;
			UpdateTabStyles();
			Refilter();
		}
	}

	private void Refilter()
	{
		string text = (_search.Box.Text ?? "").Trim().ToLowerInvariant();
		string kind = ((_tab == 0) ? "启动项" : ((_tab == 1) ? "服务" : "计划任务"));
		_shown.Clear();
		foreach (StartupItem item in _all)
		{
			if (item.Kind != kind)
			{
				continue;
			}
			if (text == "" || (item.Name ?? "").ToLowerInvariant().IndexOf(text) >= 0 || (item.Command ?? "").ToLowerInvariant().IndexOf(text) >= 0 || (item.Location ?? "").ToLowerInvariant().IndexOf(text) >= 0)
			{
				_shown.Add(item);
			}
		}
		_selected = -1;
		_hover = -1;
		_scroll = 0;
		UpdateButtons();
		Invalidate();
	}

	private void UpdateButtons()
	{
		StartupItem startupItem = SelectedItem;
		_btnToggle.Enabled = startupItem != null && !_busy;
		_btnDelete.Enabled = startupItem != null && !startupItem.System && !_busy;
		bool flag = false;
		if (startupItem != null)
		{
			if (startupItem.Kind == "计划任务")
			{
				flag = File.Exists(startupItem.Location);
			}
			else if (startupItem.Kind == "启动项" && startupItem.ValueName == "")
			{
				flag = File.Exists(startupItem.Enabled ? startupItem.Location : (startupItem.Location + ".disabled"));
			}
		}
		_btnOpen.Enabled = flag;
		if (startupItem != null)
		{
			_btnToggle.Text = (startupItem.Enabled ? "禁用" : "启用");
		}
		else
		{
			_btnToggle.Text = "禁用";
		}
		_btnToggle.Invalidate();
	}

	private void ToggleSelected()
	{
		StartupItem startupItem = SelectedItem;
		if (startupItem == null || _busy)
		{
			return;
		}
		bool flag = startupItem.Enabled;
		if (flag && startupItem.System && !ConfirmDialog.Ask(this, "禁用系统组件", "「" + startupItem.Name + "」标有系统组件标识。\n禁用它可能导致部分系统功能不可用，确定仍然禁用吗？", "仍然禁用", danger: true))
		{
			return;
		}
		string text = "";
		bool flag2 = (flag ? StartupManager.Disable(startupItem, out text) : StartupManager.Enable(startupItem, out text));
		_message = (flag2 ? ((flag ? "已禁用：" : "已启用：") + startupItem.Name) : ("操作失败：" + text));
		_messageColor = (flag2 ? Theme.Green : Theme.Orange);
		Reload();
	}

	private void DeleteSelected()
	{
		StartupItem startupItem = SelectedItem;
		if (startupItem == null || _busy || startupItem.System)
		{
			return;
		}
		if (!ConfirmDialog.Ask(this, "删除确认", "确定要永久删除「" + startupItem.Name + "」吗？\n" + startupItem.Command + "\n\n删除后无法通过溯净恢复（推荐使用「禁用」）。", "删除", danger: true))
		{
			return;
		}
		string text = "";
		bool flag = StartupManager.Delete(startupItem, out text);
		_message = (flag ? ("已删除：" + startupItem.Name) : ("删除失败：" + text));
		_messageColor = (flag ? Theme.Green : Theme.Orange);
		Reload();
	}

	private void OpenSelected()
	{
		StartupItem startupItem = SelectedItem;
		if (startupItem == null)
		{
			return;
		}
		string text = ((startupItem.Kind == "计划任务") ? startupItem.Location : ((startupItem.Enabled || startupItem.Kind != "启动项") ? startupItem.Location : (startupItem.Location + ".disabled")));
		try
		{
			if (File.Exists(text))
			{
				Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + text + "\"")
				{
					UseShellExecute = true
				});
			}
		}
		catch
		{
		}
	}

	private Rectangle RowRect(int i)
	{
		int num = Math.Max(200, Width - 12);
		return new Rectangle(16, ListTop + i * RowH - _scroll, num - 32, RowH - 6);
	}

	private int RowAt(Point pt)
	{
		if (pt.Y < ListTop || pt.Y >= Height - 56)
		{
			return -1;
		}
		for (int i = 0; i < _shown.Count; i++)
		{
			if (RowRect(i).Contains(pt))
			{
				return i;
			}
		}
		return -1;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Liquid.Fill(this, graphics);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		int num = Width;
		if (num < 160)
		{
			return;
		}
		TextRenderer.DrawText(graphics, "启动项 / 服务 / 计划任务", _fTitle, new Rectangle(26, 12, num - 60, 30), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		string text = (_loading && _all.Count == 0) ? "正在扫描启动项、Windows 服务与计划任务…" : ("共 " + _all.Count + " 项 · 标有「系统组件」的条目禁止删除，建议仅禁用；修改系统级项目需要管理员权限");
		TextRenderer.DrawText(graphics, text, _fSub, new Rectangle(26, 42, num - 60, 22), (_loading && _all.Count == 0) ? Theme.Accent : Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		int listBottom = Math.Max(ListTop + 80, Height - 56);
		Rectangle listRect = new Rectangle(22, ListTop, Math.Max(100, Width - 44), listBottom - ListTop);
		using (GraphicsPath listPath = Gfx.RoundRect(listRect, 16))
		using (SolidBrush listBrush = new SolidBrush(Theme.Light ? Color.FromArgb(58, 255, 255, 255) : Color.FromArgb(18, 7, 12, 24)))
		{
			graphics.FillPath(listBrush, listPath);
		}
		if (_loading)
		{
			TextRenderer.DrawText(graphics, "正在读取注册表、服务与计划任务…", _fName, listRect, Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		}
		else if (_shown.Count == 0)
		{
			string text2 = (_all.Count == 0) ? "没有找到任何项目" : "没有符合条件的项目";
			TextRenderer.DrawText(graphics, text2, _fName, listRect, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		}
		else
		{
			GraphicsState gstate = graphics.Save();
			graphics.SetClip(new Rectangle(2, ListTop, num - 4, listBottom - ListTop), CombineMode.Intersect);
			for (int i = 0; i < _shown.Count; i++)
			{
				Rectangle r = RowRect(i);
				if (r.Bottom < ListTop || r.Top > listBottom)
				{
					continue;
				}
				StartupItem startupItem = _shown[i];
				bool selected = i == _selected;
				bool hover = i == _hover;
				Liquid.Card(graphics, r, 14, hover, selected, selected);
				int num2 = r.Right - 16;
				string text3 = (startupItem.Enabled ? "已启用" : "已禁用");
				int num3 = 62;
				Rectangle rectangle = new Rectangle(num2 - num3, r.Y + (r.Height - 22) / 2, num3, 22);
				Liquid.Chip(graphics, rectangle, startupItem.Enabled ? Theme.Green : Theme.ChipGray);
				TextRenderer.DrawText(graphics, text3, _fChip, rectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
				int num4 = rectangle.X - 8;
				string text4 = ((startupItem.Kind == "服务") ? "系统服务" : ((startupItem.Kind == "计划任务") ? "计划任务" : startupItem.Scope));
				int num5 = Math.Max(54, TextRenderer.MeasureText(text4, _fChip, new Size(300, 40), TextFormatFlags.NoPadding).Width + 16);
				Rectangle rectangle2 = new Rectangle(num4 - num5, rectangle.Y, num5, 22);
				Liquid.Chip(graphics, rectangle2, startupItem.System ? Theme.Orange : Theme.Teal);
				TextRenderer.DrawText(graphics, text4, _fChip, rectangle2, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
				if (startupItem.System)
				{
					int num6 = num5;
					Rectangle rectangle3 = new Rectangle(rectangle2.X - 8 - 72, rectangle.Y, 72, 22);
					Liquid.Chip(graphics, rectangle3, Color.FromArgb(196, 122, 34));
					TextRenderer.DrawText(graphics, "系统组件", _fChip, rectangle3, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
					num4 = rectangle3.X - 8;
				}
				int num7 = num4 - (r.X + 16);
				TextRenderer.DrawText(graphics, startupItem.Name, _fName, new Rectangle(r.X + 16, r.Y + 8, Math.Max(60, num7), 22), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				TextRenderer.DrawText(graphics, startupItem.Command, _fCmd, new Rectangle(r.X + 16, r.Y + 32, Math.Max(60, r.Width - 32), 18), Theme.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			}
			graphics.Restore(gstate);
			DrawScrollbar(graphics, num, listBottom);
		}
		Color color = ((_messageColor == Theme.Green) ? Theme.Green : Theme.Orange);
		TextRenderer.DrawText(graphics, _message, _fSmall, new Rectangle(24, Height - 42, Math.Max(80, num - 24 - 440), 24), color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
	}

	private void DrawScrollbar(Graphics g, int width, int listBottom)
	{
		if (GetScrollbar(out Rectangle track, out Rectangle thumb))
		{
			Gfx.FillRound(g, Theme.ScrollTrack, track, 3);
			Gfx.FillRound(g, Liquid.ThumbColor(_thumbDrag || _sbHover), thumb, 3);
		}
	}

	private bool GetScrollbar(out Rectangle track, out Rectangle thumb)
	{
		int trackHeight = Math.Max(20, Height - 56 - ListTop - 8);
		track = new Rectangle(Width - 15, ListTop + 4, 6, trackHeight);
		thumb = Rectangle.Empty;
		int maxScroll = MaxScroll();
		if (maxScroll <= 2 || trackHeight < 30)
			return false;
		int thumbHeight = Math.Min(trackHeight, Math.Max(30, (int)((long)(trackHeight - 8) * trackHeight / Math.Max(1, _shown.Count * RowH))));
		int travel = Math.Max(1, trackHeight - thumbHeight);
		thumb = new Rectangle(track.X, track.Y + (int)((long)travel * _scroll / maxScroll), track.Width, thumbHeight);
		return true;
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (_thumbDrag && GetScrollbar(out Rectangle dragTrack, out Rectangle dragThumb))
		{
			int travel = Math.Max(1, dragTrack.Height - dragThumb.Height);
			_scroll = _dragScroll + (int)((long)(e.Y - _dragY) * MaxScroll() / travel);
			ClampScroll();
			Invalidate();
			return;
		}
		bool overScrollbar = GetScrollbar(out Rectangle track, out _) && e.X >= track.Left - 7 && e.Y >= track.Top && e.Y <= track.Bottom;
		if (_sbHover != overScrollbar)
		{
			_sbHover = overScrollbar;
			Invalidate();
		}
		int num = overScrollbar ? -1 : RowAt(e.Location);
		if (num != _hover)
		{
			_hover = num;
			Invalidate();
		}
		Cursor = overScrollbar ? Cursors.Default : ((num >= 0) ? Cursors.Hand : Cursors.Default);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		_hover = -1;
		_sbHover = false;
		Cursor = Cursors.Default;
		Invalidate();
		base.OnMouseLeave(e);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button == MouseButtons.Left)
		{
			if (GetScrollbar(out Rectangle track, out Rectangle thumb) && e.X >= track.Left - 7 && e.Y >= track.Top && e.Y <= track.Bottom)
			{
				if (!thumb.Contains(e.Location))
				{
					int travel = Math.Max(1, track.Height - thumb.Height);
					_scroll = (int)((long)(e.Y - track.Top - thumb.Height / 2) * MaxScroll() / travel);
					ClampScroll();
				}
				_thumbDrag = true;
				_dragY = e.Y;
				_dragScroll = _scroll;
				Capture = true;
				Invalidate();
				return;
			}
			int num = RowAt(e.Location);
			if (num >= 0 && num != _selected)
			{
				_selected = num;
				UpdateButtons();
				Invalidate();
			}
		}
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		base.OnMouseUp(e);
		if (_thumbDrag)
		{
			_thumbDrag = false;
			Capture = false;
			Invalidate();
		}
	}

	protected override void OnMouseCaptureChanged(EventArgs e)
	{
		base.OnMouseCaptureChanged(e);
		if (!Capture && _thumbDrag)
		{
			_thumbDrag = false;
			Invalidate();
		}
	}

	protected override void OnMouseDoubleClick(MouseEventArgs e)
	{
		base.OnMouseDoubleClick(e);
		int num = RowAt(e.Location);
		if (num >= 0)
		{
			_selected = num;
			UpdateButtons();
			Invalidate();
			ToggleSelected();
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_fTitle.Dispose();
			_fSub.Dispose();
			_fName.Dispose();
			_fCmd.Dispose();
			_fChip.Dispose();
			_fSmall.Dispose();
		}
		base.Dispose(disposing);
	}
}
