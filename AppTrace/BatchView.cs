using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

public class BatchView : Control
{
	private List<AnalysisResult> _items = new List<AnalysisResult>();

	private bool _loading;

	private string _loadingText = "正在批量分析…";

	private int _scroll;

	private int _contentH;

	private int _hover = -1;

	private int _hoverUnlock = -1;

	private bool _sbHover;

	private bool _thumbDrag;

	private int _dragY;

	private int _dragScroll;

	private readonly List<Rectangle> _rowRects = new List<Rectangle>();

	private readonly List<Rectangle> _unlockRects = new List<Rectangle>();

	private readonly Font _fTitle = Theme.F("Microsoft YaHei UI", 13f, FontStyle.Bold);

	private readonly Font _fName = Theme.F("Microsoft YaHei UI", 10.5f, FontStyle.Bold);

	private readonly Font _fSub = Theme.F("Microsoft YaHei UI", 8.5f);

	private readonly Font _fSmall = Theme.F("Microsoft YaHei UI", 8.25f);

	private readonly Font _fSize = Theme.F("Microsoft YaHei UI", 11f, FontStyle.Bold);

	private readonly Font _fRank = Theme.F("Microsoft YaHei UI", 12f, FontStyle.Bold);

	private readonly Font _fMono = Theme.F("Consolas", 8.5f);

	private long _total;

	private long _max;

	public event Action<AnalysisResult> OpenRequested;

	public BatchView()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Theme.Bg;
	}

	public void ShowLoading(string text)
	{
		_loading = true;
		_loadingText = text ?? "正在批量分析…";
		_items = new List<AnalysisResult>();
		_scroll = 0;
		_hover = -1;
		_hoverUnlock = -1;
		Rebuild();
		Invalidate();
	}

	public void ShowBatch(List<AnalysisResult> items)
	{
		_loading = false;
		_items = items ?? new List<AnalysisResult>();
		_scroll = 0;
		_hover = -1;
		_hoverUnlock = -1;
		Rebuild();
		Invalidate();
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		Rebuild();
		Invalidate();
	}

	private void Rebuild()
	{
		_rowRects.Clear();
		_unlockRects.Clear();
		_total = 0L;
		_max = 1L;
		foreach (AnalysisResult item2 in _items)
		{
			_total += item2.TotalBytes;
			if (item2.TotalBytes > _max)
			{
				_max = item2.TotalBytes;
			}
		}
		int num = 104;
		int num2 = Math.Max(200, Width - 12);
		int num3 = num2 - 32;
		foreach (AnalysisResult item3 in _items)
		{
			int num4 = 88;
			if (item3.Lockers != null && item3.Lockers.Count > 0)
			{
				num4 = 104;
			}
			Rectangle item = new Rectangle(16, num, num3, num4);
			_rowRects.Add(item);
			_unlockRects.Add(new Rectangle(item.X + 70, num + 66, Math.Max(40, item.Width - 70 - 150 - 24), 26));
			num += num4 + 10;
		}
		_contentH = num + 20;
		ClampScroll();
	}

	private void ClampScroll()
	{
		int num = _contentH - Height;
		if (num < 0)
		{
			num = 0;
		}
		if (_scroll > num)
		{
			_scroll = num;
		}
		if (_scroll < 0)
		{
			_scroll = 0;
		}
	}

	public void DoWheel(int delta)
	{
		_scroll -= delta / 120 * 96;
		ClampScroll();
		Invalidate();
	}

	protected override void OnMouseWheel(MouseEventArgs e)
	{
		base.OnMouseWheel(e);
		DoWheel(e.Delta);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Liquid.Fill(this, graphics);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		int num = Width;
		if (num < 120)
		{
			return;
		}
		int num2 = num - 12;
		if (_loading || _items.Count == 0)
		{
			int num3 = Math.Max(30, Height / 2 - 30);
			TextRenderer.DrawText(graphics, _loading ? _loadingText : "拖入多个文件即可生成批量占用排行", _fTitle, new Rectangle(0, num3, num2, 34), Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			if (_loading)
			{
				TextRenderer.DrawText(graphics, "按顺序逐个分析，请稍候…", _fSub, new Rectangle(0, num3 + 40, num2, 24), Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			}
			return;
		}
		Rectangle r = new Rectangle(16, 18 - _scroll, num2 - 32, 76);
		if (r.Bottom > 0 && r.Top < Height)
		{
			Liquid.Card(graphics, r, 18, hover: false, selected: false, accentBorder: false);
			TextRenderer.DrawText(graphics, "批量分析 · 占用排行", _fTitle, new Rectangle(r.X + 22, r.Y + 11, 360, 30), Theme.Text, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			TextRenderer.DrawText(graphics, "共 " + _items.Count + " 项 · 合计 " + Gfx.FormatSize(_total) + "  ·  按占用从大到小排序，点击任意一行查看详情与卸载", _fSub, new Rectangle(r.X + 22, r.Y + 44, num2 - 86, 22), Theme.SubText, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
			TextRenderer.DrawText(graphics, Gfx.FormatSize(_total), _fSize, new Rectangle(r.Right - 222, r.Y + 18, 200, 30), Theme.Accent, TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
		}
		for (int i = 0; i < _items.Count; i++)
		{
			AnalysisResult analysisResult = _items[i];
			Rectangle r2 = _rowRects[i];
			r2.Offset(0, -_scroll);
			if (r2.Bottom >= 0 && r2.Top <= Height)
			{
				bool flag = i == _hover;
				Liquid.Card(graphics, r2, 18, flag, selected: false, flag);
				int num4 = i + 1;
				Rectangle rectangle = new Rectangle(r2.X + 20, r2.Y + 19, 38, 38);
				Color baseCol = num4 switch
				{
					3 => Color.FromArgb(206, 132, 86), 
					2 => Color.FromArgb(156, 170, 194), 
					1 => Color.FromArgb(240, 178, 48), 
					_ => Theme.Surface2, 
				};
				if (num4 <= 3)
				{
					Liquid.Orb(graphics, rectangle, baseCol, filled: true);
				}
				else
				{
					Liquid.Orb(graphics, rectangle, baseCol, filled: false);
				}
				TextRenderer.DrawText(graphics, num4.ToString(), _fRank, rectangle, (num4 <= 3) ? Color.White : Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				int num5 = r2.X + 72;
				int num6 = 150;
				int num7 = r2.Width - 72 - num6 - 26;
				string text = analysisResult.Category + ((analysisResult.VersionText != "") ? (" · v" + analysisResult.VersionText) : "") + ((analysisResult.Publisher != "") ? (" · " + analysisResult.Publisher) : "");
				TextRenderer.DrawText(graphics, analysisResult.DisplayName, _fName, new Rectangle(num5, r2.Y + 10, num7, 24), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				TextRenderer.DrawText(graphics, text, _fSub, new Rectangle(num5, r2.Y + 34, num7, 20), Theme.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				int num8 = r2.Y + 58;
				int num9 = num7;
				double frac = ((_max <= 0) ? 0.0 : ((double)analysisResult.TotalBytes / (double)_max));
				Color c = ((num4 == 1) ? Color.FromArgb(255, 196, 86) : Color.FromArgb(104, 208, 255));
				Color c2 = ((num4 == 1) ? Color.FromArgb(255, 108, 124) : Color.FromArgb(114, 126, 255));
				Liquid.PillBar(graphics, new Rectangle(num5, num8, num9, 6), frac, c, c2, darkTrack: false);
				if (analysisResult.Lockers != null && analysisResult.Lockers.Count > 0)
				{
					string text2 = "占用中：" + analysisResult.Lockers[0] + ((analysisResult.Lockers.Count > 1) ? (" 等 " + analysisResult.Lockers.Count + " 个进程") : "") + "  ·  点击此处结束进程并解锁";
					TextRenderer.DrawText(bounds: new Rectangle(num5, r2.Y + 68, num7, 22), dc: graphics, text: text2, font: _fSmall, foreColor: (i == _hoverUnlock) ? Theme.Accent : Theme.Orange, flags: TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
				else
				{
					string inputPath = analysisResult.InputPath;
					TextRenderer.DrawText(graphics, inputPath, _fMono, new Rectangle(num5, r2.Y + 68, num7, 18), Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
				TextRenderer.DrawText(graphics, Gfx.FormatSize(analysisResult.TotalBytes), _fSize, new Rectangle(r2.Right - num6 - 18, r2.Y + 14, num6, 28), Theme.Accent, TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
				string text3 = ((_total > 0) ? ((double)analysisResult.TotalBytes * 100.0 / (double)_total).ToString("0.0") : "0") + "%";
				TextRenderer.DrawText(graphics, text3, _fSmall, new Rectangle(r2.Right - num6 - 18, r2.Y + 42, num6, 20), Theme.SubText, TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
				AdviceLevel topAdvice = analysisResult.TopAdvice;
				TextRenderer.DrawText(graphics, "删除建议：" + DeletionAdvisor.Label(topAdvice), _fSmall, new Rectangle(r2.Right - num6 - 18, r2.Y + 62, num6, 18), DeletionAdvisor.ColorOf(topAdvice), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
			}
		}
		DrawScrollbar(graphics);
	}

	private void DrawScrollbar(Graphics g)
	{
		if (_contentH > Height + 2)
		{
			int num = Width - 9;
			Gfx.FillRound(r: new Rectangle(num, 6, 6, Height - 12), g: g, c: Theme.ScrollTrack, radius: 3);
			int num2 = _contentH - Height;
			if (num2 < 1)
			{
				num2 = 1;
			}
			int num3 = Math.Max(34, (int)((long)(Height - 12) * (long)Height / _contentH));
			if (num3 > Height - 12)
			{
				num3 = Height - 12;
			}
			int num4 = Height - 12 - num3;
			if (num4 < 1)
			{
				num4 = 1;
			}
			int num5 = 6 + (int)((long)num4 * (long)_scroll / num2);
			Gfx.FillRound(g, Liquid.ThumbColor(_thumbDrag || _sbHover), new Rectangle(num, num5, 6, num3), 3);
		}
	}

	private int RowAt(Point pt)
	{
		Point pt2 = new Point(pt.X, pt.Y + _scroll);
		for (int i = 0; i < _rowRects.Count; i++)
		{
			if (_rowRects[i].Contains(pt2))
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
			int num = _contentH - Height;
			if (num > 0)
			{
				int num2 = Math.Max(34, (int)((long)(Height - 12) * (long)Height / _contentH));
				int num3 = Math.Max(1, Height - 12 - num2);
				_scroll = _dragScroll + (int)((long)(e.Y - _dragY) * (long)num / num3);
				ClampScroll();
				Invalidate();
			}
			return;
		}
		bool flag = _contentH > Height + 2 && e.X >= Width - 14;
		if (flag != _sbHover)
		{
			_sbHover = flag;
			Invalidate();
		}
		int num4 = (flag ? (-1) : RowAt(e.Location));
		int num5 = -1;
		if (num4 >= 0 && num4 < _unlockRects.Count)
		{
			Rectangle rectangle = _unlockRects[num4];
			rectangle.Offset(0, -_scroll);
			if (rectangle.Contains(e.Location))
			{
				num5 = num4;
			}
		}
		if (num4 != _hover || num5 != _hoverUnlock)
		{
			_hover = num4;
			_hoverUnlock = num5;
			Invalidate();
		}
		Cursor = ((num4 >= 0 || flag) ? Cursors.Hand : Cursors.Default);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		_hover = -1;
		_hoverUnlock = -1;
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
		if (_contentH > Height + 2 && e.X >= Width - 14)
		{
			int num = _contentH - Height;
			int num2 = Math.Max(34, (int)((long)(Height - 12) * (long)Height / _contentH));
			int num3 = Math.Max(1, Height - 12 - num2);
			int num4 = e.Y - 6 - num2 / 2;
			if (num4 < 0)
			{
				num4 = 0;
			}
			if (num4 > num3)
			{
				num4 = num3;
			}
			_scroll = (int)((long)num * (long)num4 / num3);
			ClampScroll();
			_thumbDrag = true;
			_dragY = e.Y;
			_dragScroll = _scroll;
			Invalidate();
			return;
		}
		int num5 = RowAt(e.Location);
		if (num5 < 0 || num5 >= _items.Count)
		{
			return;
		}
		if (num5 < _unlockRects.Count)
		{
			Rectangle rectangle = _unlockRects[num5];
			rectangle.Offset(0, -_scroll);
			if (rectangle.Contains(e.Location))
			{
				AnalysisResult analysisResult = _items[num5];
				List<string> lockers = FileLocker.GetLockers(analysisResult.ResolvedPath, out _, out Dictionary<int, long> approved);
				if (approved.Count == 0 || !ConfirmDialog.Ask(this, "结束占用进程",
					"以下进程可能有未保存的数据：\r\n" + string.Join("\r\n", lockers) +
					"\r\n\r\n确定强制结束这些进程吗？", "结束进程", danger: true)) return;
				int num6 = FileLocker.KillLockers(analysisResult.ResolvedPath, approved);
				if (num6 > 0)
				{
					analysisResult.Lockers = FileLocker.GetLockers(analysisResult.ResolvedPath, out var _);
					Rebuild();
					Invalidate();
				}
				return;
			}
		}
		if (OpenRequested != null)
		{
			OpenRequested(_items[num5]);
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

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_fTitle.Dispose();
			_fName.Dispose();
			_fSub.Dispose();
			_fSmall.Dispose();
			_fSize.Dispose();
			_fRank.Dispose();
			_fMono.Dispose();
		}
		base.Dispose(disposing);
	}
}
