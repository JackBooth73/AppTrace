using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AppTrace;

public class InstalledAppsView : Control
{
	private const int RowH = 72;

	private const int ListTop = 84;

	private List<InstalledApp> _all = new List<InstalledApp>();

	private List<InstalledApp> _shown = new List<InstalledApp>();

	private bool _loading = true;

	private string _loadingText = "正在扫描已安装应用…";

	private GlassInput _searchBox;

	private RButton _btnResidual;

	private bool _onlyResidual;

	private int _selected = -1;

	private int _hover = -1;

	private int _scroll;

	private int _contentH;

	private bool _sbHover;

	private bool _thumbDrag;

	private int _dragY;

	private int _dragScroll;

	private readonly Font _fName = Theme.F("Microsoft YaHei UI", 10.5f, FontStyle.Bold);

	private readonly Font _fSub = Theme.F("Microsoft YaHei UI", 8.5f);

	private readonly Font _fSmall = Theme.F("Microsoft YaHei UI", 8.25f);

	private readonly Font _fSize = Theme.F("Microsoft YaHei UI", 10.5f, FontStyle.Bold);

	private readonly Font _fChip = Theme.F("Microsoft YaHei UI", 8f, FontStyle.Bold);

	private readonly Font _fMono = Theme.F("Consolas", 8.25f);

	public InstalledApp SelectedApp
	{
		get
		{
			if (_selected >= 0 && _selected < _shown.Count)
			{
				return _shown[_selected];
			}
			return null;
		}
	}

	public event Action SelectionChanged;

	public event Action<InstalledApp> AppActivated;

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

	public InstalledAppsView()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Theme.Bg;
		_searchBox = new GlassInput();
		TextBox box = _searchBox.Box;
		EventHandler value = (object param0, EventArgs param1) =>
		{
			Filter();
		};
		box.TextChanged += value;
		_searchBox.Box.HandleCreated += (object param0, EventArgs param1) =>
		{
			try
			{
				SendMessage(_searchBox.Box.Handle, 5377, IntPtr.Zero, "搜索应用名 / 发行商 / 路径…");
			}
			catch
			{
			}
		};
		Controls.Add(_searchBox);
		_btnResidual = new RButton();
		_btnResidual.Text = "只看疑似残留";
		_btnResidual.Size = new Size(128, 34);
		_btnResidual.Font = Theme.F("Microsoft YaHei UI", 8.75f, FontStyle.Bold);
		_btnResidual.Fill = Theme.Surface2;
		_btnResidual.FillHover = Theme.ButtonHover;
		_btnResidual.TextCol = Theme.Text;
		_btnResidual.ForeColor = Theme.Text;
		_btnResidual.BorderCol = Theme.Border;
		_btnResidual.Click += (object param0, EventArgs param1) =>
		{
			_onlyResidual = !_onlyResidual;
			_btnResidual.Fill = (_onlyResidual ? Theme.Primary : Theme.Surface2);
			_btnResidual.FillHover = (_onlyResidual ? Theme.PrimaryHover : Theme.ButtonHover);
			_btnResidual.TextCol = (_onlyResidual ? Color.White : Theme.Text);
			_btnResidual.ForeColor = _btnResidual.TextCol;
			_btnResidual.BorderCol = (_onlyResidual ? Color.Empty : Theme.Border);
			Filter();
		};
		Controls.Add(_btnResidual);
		LayoutChildren();
	}

	private void LayoutChildren()
	{
		if (_searchBox != null)
		{
			int num = Math.Max(120, Width - 32 - 140);
			_searchBox.Location = new Point(16, 8);
			_searchBox.Size = new Size(num, 34);
			_btnResidual.Location = new Point(Width - 16 - 128, 8);
		}
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		LayoutChildren();
		ClampScroll();
		Invalidate();
	}

	public void SetLoading(string text)
	{
		_loading = true;
		_loadingText = text ?? "正在扫描已安装应用…";
		_all = new List<InstalledApp>();
		_shown = new List<InstalledApp>();
		_selected = -1;
		_hover = -1;
		_scroll = 0;
		Invalidate();
	}

	public void SetApps(List<InstalledApp> apps)
	{
		_loading = false;
		_all = apps ?? new List<InstalledApp>();
		Filter();
	}

	/// <summary>快捷键 Ctrl+F：聚焦到搜索框。</summary>
	public void FocusSearch()
	{
		try
		{
			_searchBox.Box.Focus();
			_searchBox.Box.SelectAll();
		}
		catch
		{
		}
	}

	private void Filter()
	{
		string text = (_searchBox.Box.Text ?? "").Trim().ToLowerInvariant();
		_shown = new List<InstalledApp>();
		foreach (InstalledApp item in _all)
		{
			if ((!_onlyResidual || item.Residual) && (!(text != "") || (item.Name ?? "").ToLowerInvariant().IndexOf(text) >= 0 || (item.Publisher ?? "").ToLowerInvariant().IndexOf(text) >= 0 || (item.InstallLocation ?? "").ToLowerInvariant().IndexOf(text) >= 0 || (item.ResidualReason ?? "").ToLowerInvariant().IndexOf(text) >= 0))
			{
				_shown.Add(item);
			}
		}
		_selected = -1;
		_hover = -1;
		_scroll = 0;
		_contentH = _shown.Count * 80 + 8;
		ClampScroll();
		Invalidate();
		if (SelectionChanged != null)
		{
			SelectionChanged();
		}
	}

	private void ClampScroll()
	{
		int num = Math.Max(0, Height - 84 - 6);
		int num2 = _contentH - num;
		if (num2 < 0)
		{
			num2 = 0;
		}
		if (_scroll > num2)
		{
			_scroll = num2;
		}
		if (_scroll < 0)
		{
			_scroll = 0;
		}
	}

	public void DoWheel(int delta)
	{
		_scroll -= delta / 120 * 80 * 2;
		ClampScroll();
		Invalidate();
	}

	protected override void OnMouseWheel(MouseEventArgs e)
	{
		base.OnMouseWheel(e);
		DoWheel(e.Delta);
	}

	private Rectangle RowRect(int i)
	{
		return new Rectangle(16, 84 + i * 80 - _scroll, Math.Max(160, Width - 32), 80);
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
		int num2 = num - 12;
		new Rectangle(18, 58, num2 - 36, 20);
		string text;
		if (_loading)
		{
			text = _loadingText;
		}
		else
		{
			int num3 = 0;
			foreach (InstalledApp item in _all)
			{
				if (item.Residual)
				{
					num3++;
				}
			}
			text = "共 " + _all.Count + " 个已安装应用" + ((num3 > 0) ? (" · 疑似残留 " + num3 + " 个") : " · 未发现疑似残留") + ((_shown.Count != _all.Count) ? (" · 当前显示 " + _shown.Count + " 个") : "");
		}
		TextRenderer.DrawText(graphics, text, _fSub, new Rectangle(20, 58, num2 - 44, 20), _loading ? Theme.Accent : Theme.SubText, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		if (!_loading && _shown.Count > 0)
			TextRenderer.DrawText(graphics, "双击应用查看详情", _fSmall, new Rectangle(num - 180, 58, 160, 20), Theme.Muted,
				TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
		if (_loading)
		{
			int num4 = Math.Max(124, Height / 2 - 20);
			TextRenderer.DrawText(graphics, _loadingText, _fName, new Rectangle(0, num4, num2, 30), Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			return;
		}
		if (_shown.Count == 0)
		{
			TextRenderer.DrawText(graphics, (_all.Count == 0) ? "没有扫描到已安装应用" : "没有符合条件的应用", _fName, new Rectangle(0, Height / 2 - 20, num2, 30), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			return;
		}
		Rectangle listSurface = new Rectangle(16, 84, Math.Max(1, num - 32), Math.Max(1, Math.Min(Height - 90, _contentH)));
		Gfx.FillRound(graphics, Theme.Surface, listSurface, 15);
		Gfx.DrawRound(graphics, Theme.Border, listSurface, 15, 1f);
		GraphicsState gstate = graphics.Save();
		graphics.SetClip(new Rectangle(0, 82, num, Height - 84 + 2), CombineMode.Intersect);
		for (int i = 0; i < _shown.Count; i++)
		{
			Rectangle r = RowRect(i);
			int num5 = 84;
			int num6 = Height - 6;
			if (r.Bottom >= num5 && r.Top <= num6)
			{
				InstalledApp installedApp = _shown[i];
				bool flag = i == _selected;
				bool hover = i == _hover;
				Rectangle rowBackground = Rectangle.Inflate(r, -4, -3);
				if (flag || hover)
				{
					Gfx.FillRound(graphics, flag ? Liquid.Mix(Theme.Surface, Theme.Accent, 0.15f) : Theme.SurfaceHover, rowBackground, 11);
					if (flag)
						Gfx.FillRound(graphics, Theme.Accent, new Rectangle(r.Left + 5, r.Top + 18, 3, 44), 2);
				}
				else if (i > 0)
				{
					using Pen divider = new Pen(Theme.Line, 1f);
					graphics.DrawLine(divider, r.Left + 66, r.Top, r.Right - 18, r.Top);
				}
				Color[] iconColors = { Theme.Accent, Theme.Purple, Theme.Teal, Theme.Orange };
				int iconIndex = 0;
				foreach (char ch in installedApp.Name ?? "")
					iconIndex = (iconIndex * 31 + ch) & 3;
				Color iconColor = iconColors[iconIndex];
				Rectangle iconRect = new Rectangle(r.Left + 16, r.Top + 19, 42, 42);
				Gfx.FillRound(graphics, Liquid.Mix(Theme.Surface2, iconColor, 0.20f), iconRect, 13);
				string initial = string.IsNullOrWhiteSpace(installedApp.Name) ? "?" : installedApp.Name.Trim().Substring(0, 1).ToUpperInvariant();
				TextRenderer.DrawText(graphics, initial, _fSize, iconRect, iconColor,
					TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
				int textLeft = r.X + 70;
				int num7 = Math.Max(40, r.Width - 70 - 128 - 36);
				TextRenderer.DrawText(graphics, installedApp.Name, _fName, new Rectangle(textLeft, r.Y + 9, num7, 24), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				string text2 = "";
				if (installedApp.Publisher != "")
				{
					text2 += installedApp.Publisher;
				}
				if (installedApp.Version != "")
				{
					text2 = text2 + ((text2 != "") ? " · " : "") + "v" + installedApp.Version;
				}
				if (installedApp.InstallDate != "")
				{
					text2 = text2 + ((text2 != "") ? " · " : "") + "安装于 " + installedApp.InstallDate;
				}
				TextRenderer.DrawText(graphics, (text2 == "") ? "（无发行商信息）" : text2, _fSub, new Rectangle(textLeft, r.Y + 34, num7, 18), Theme.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				string text3;
				if (installedApp.InstallLocation != "")
				{
					text3 = installedApp.InstallLocation;
				}
				else
				{
					text3 = ((installedApp.ResidualReason != "") ? installedApp.ResidualReason : "安装位置未登记");
				}
				if (installedApp.Residual)
				{
					Rectangle rectangle = new Rectangle(textLeft, r.Y + 54, 70, 18);
					Gfx.FillRound(graphics, Liquid.Mix(Theme.Surface2, Theme.Orange, 0.17f), rectangle, 9);
					TextRenderer.DrawText(graphics, "疑似残留", _fChip, rectangle, Theme.Orange, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
					TextRenderer.DrawText(graphics, "安装目录或卸载程序缺失：" + installedApp.ResidualReason, _fSmall, new Rectangle(rectangle.Right + 8, r.Y + 53, Math.Max(20, num7 - 80), 20), Theme.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
				else
				{
					TextRenderer.DrawText(graphics, text3, _fMono, new Rectangle(textLeft, r.Y + 53, num7, 18), Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
				TextRenderer.DrawText(graphics, (installedApp.EstimatedBytes > 0) ? Gfx.FormatSize(installedApp.EstimatedBytes) : "大小未知", _fSize, new Rectangle(r.Right - 18 - 128, r.Y + 12, 128, 24), Theme.Accent, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
				TextRenderer.DrawText(graphics, "占用空间", _fSmall, new Rectangle(r.Right - 18 - 128, r.Y + 41, 128, 18), Theme.Muted, TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
			}
		}
		graphics.Restore(gstate);
		DrawScrollbar(graphics);
	}

	private void DrawScrollbar(Graphics g)
	{
		int num = 84;
		int num2 = Height - 84 - 6;
		if (num2 >= 20 && _contentH > num2 + 2)
		{
			int num3 = Width - 9;
			Gfx.FillRound(r: new Rectangle(num3, num + 4, 6, num2 - 8), g: g, c: Theme.ScrollTrack, radius: 3);
			int num4 = _contentH - num2;
			if (num4 < 1)
			{
				num4 = 1;
			}
			int num5 = Math.Max(30, (int)((long)(num2 - 8) * (long)num2 / _contentH));
			if (num5 > num2 - 8)
			{
				num5 = num2 - 8;
			}
			int num6 = Math.Max(1, num2 - 8 - num5);
			int num7 = num + 4 + (int)((long)num6 * (long)_scroll / num4);
			Gfx.FillRound(g, Liquid.ThumbColor(_thumbDrag || _sbHover), new Rectangle(num3, num7, 6, num5), 3);
		}
	}

	private int RowAt(Point pt)
	{
		if (pt.Y < 84)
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

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (_thumbDrag)
		{
			int num = Height - 84 - 6;
			int num2 = _contentH - num;
			if (num2 > 0)
			{
				int num3 = Math.Max(30, (int)((long)(num - 8) * (long)num / _contentH));
				int num4 = Math.Max(1, num - 8 - num3);
				_scroll = _dragScroll + (int)((long)(e.Y - _dragY) * (long)num2 / num4);
				ClampScroll();
				Invalidate();
			}
			return;
		}
		int num5 = Height - 84 - 6;
		bool flag = num5 > 20 && _contentH > num5 + 2 && e.X >= Width - 14 && e.Y >= 84;
		if (flag != _sbHover)
		{
			_sbHover = flag;
			Invalidate();
		}
		int num6 = (flag ? (-1) : RowAt(e.Location));
		if (num6 != _hover)
		{
			_hover = num6;
			Invalidate();
		}
		Cursor = ((num6 >= 0) ? Cursors.Hand : Cursors.Default);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		_hover = -1;
		_sbHover = false;
		Invalidate();
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button != MouseButtons.Left)
		{
			return;
		}
		int num = 84;
		int num2 = Height - 84 - 6;
		if (num2 > 20 && _contentH > num2 + 2 && e.X >= Width - 14 && e.Y >= num)
		{
			int num3 = _contentH - num2;
			int num4 = Math.Max(30, (int)((long)(num2 - 8) * (long)num2 / _contentH));
			int num5 = Math.Max(1, num2 - 8 - num4);
			int num6 = e.Y - num - 4 - num4 / 2;
			if (num6 < 0)
			{
				num6 = 0;
			}
			if (num6 > num5)
			{
				num6 = num5;
			}
			_scroll = (int)((long)num3 * (long)num6 / num5);
			ClampScroll();
			_thumbDrag = true;
			_dragY = e.Y;
			_dragScroll = _scroll;
			Invalidate();
			return;
		}
		int num7 = RowAt(e.Location);
		if (num7 >= 0 && num7 != _selected)
		{
			_selected = num7;
			Invalidate();
			if (SelectionChanged != null)
			{
				SelectionChanged();
			}
		}
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		base.OnMouseUp(e);
		if (_thumbDrag)
		{
			_thumbDrag = false;
			Invalidate();
		}
	}

	protected override void OnMouseDoubleClick(MouseEventArgs e)
	{
		base.OnMouseDoubleClick(e);
		int num = RowAt(e.Location);
		if (num >= 0 && num < _shown.Count)
		{
			_selected = num;
			Invalidate();
			if (SelectionChanged != null)
			{
				SelectionChanged();
			}
			if (AppActivated != null)
			{
				AppActivated(_shown[num]);
			}
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_fName.Dispose();
			_fSub.Dispose();
			_fSmall.Dispose();
			_fSize.Dispose();
			_fChip.Dispose();
			_fMono.Dispose();
		}
		base.Dispose(disposing);
	}
}
