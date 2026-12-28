using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

public class CheckList : Control
{
	public static CheckList Active;

	public List<PathEntry> Items = new List<PathEntry>();

	public List<bool> Checked = new List<bool>();

	private readonly List<int> _rowY = new List<int>();

	private readonly List<int> _rowH = new List<int>();

	private int _contentH;

	private int _scroll;

	private int _hover = -1;

	private bool _sbHover;

	private bool _thumbDrag;

	private int _dragY;

	private int _dragScroll;

	private readonly Font _fName = Theme.F("Consolas", 9.5f);

	private readonly Font _fSmall = Theme.F("Microsoft YaHei UI", 8.25f);

	private readonly Font _fChip = Theme.F("Microsoft YaHei UI", 8f, FontStyle.Bold);

	private readonly Font _fSize = Theme.F("Microsoft YaHei UI", 9f, FontStyle.Bold);

	public int CheckedCount
	{
		get
		{
			int num = 0;
			for (int i = 0; i < Checked.Count; i++)
			{
				if (Checked[i])
				{
					num++;
				}
			}
			return num;
		}
	}

	public long CheckedBytes
	{
		get
		{
			long num = 0L;
			for (int i = 0; i < Items.Count && i < Checked.Count; i++)
			{
				if (Checked[i] && !Items[i].IsRegistry)
				{
					num += Items[i].Bytes;
				}
			}
			return num;
		}
	}

	public event Action SelectionChanged;

	public CheckList()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Theme.Surface;
	}

	public void SetItems(List<PathEntry> items)
	{
		Items = items ?? new List<PathEntry>();
		Checked = new List<bool>();
		foreach (PathEntry item in Items)
		{
			_ = item;
			Checked.Add(item: true);
		}
		Active = this;
		Rebuild();
		Invalidate();
		if (SelectionChanged != null)
		{
			SelectionChanged();
		}
	}

	public List<PathEntry> GetCheckedItems()
	{
		List<PathEntry> list = new List<PathEntry>();
		for (int i = 0; i < Items.Count && i < Checked.Count; i++)
		{
			if (Checked[i])
			{
				list.Add(Items[i]);
			}
		}
		return list;
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		Rebuild();
		Invalidate();
	}

	private void Rebuild()
	{
		_rowY.Clear();
		_rowH.Clear();
		int num = 10;
		for (int i = 0; i < Items.Count; i++)
		{
			PathEntry pathEntry = Items[i];
			bool flag = !string.IsNullOrEmpty(pathEntry.Note);
			int num2 = _fName.Height + (flag ? (_fSmall.Height + 2) : 0) + 16;
			if (num2 < 42)
			{
				num2 = 42;
			}
			_rowY.Add(num);
			_rowH.Add(num2);
			num += num2;
		}
		_contentH = num + 8;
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

	private int RowAt(int contentY)
	{
		for (int i = 0; i < _rowY.Count; i++)
		{
			if (contentY >= _rowY[i] && contentY < _rowY[i] + _rowH[i])
			{
				return i;
			}
		}
		return -1;
	}

	private string MainText(PathEntry e)
	{
		if (e.IsService || e.IsTask)
		{
			return e.Path;
		}
		if (e.IsRegistry && e.IsRegValue)
		{
			return e.Path + "  →  " + e.RegValueName;
		}
		return e.Path;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Liquid.Fill(this, graphics);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		Liquid.Card(graphics, new Rectangle(0, 0, Width - 1, Height - 1), 18, hover: false, selected: false, accentBorder: false);
		int num = Width - 20;
		GraphicsState gstate = graphics.Save();
		graphics.SetClip(new Rectangle(2, 2, Width - 4, Height - 4), CombineMode.Intersect);
		for (int i = 0; i < Items.Count; i++)
		{
			PathEntry pathEntry = Items[i];
			int num2 = _rowY[i] - _scroll;
			int num3 = _rowH[i];
			if (num2 + num3 < 0 || num2 > Height)
			{
				continue;
			}
			Rectangle r = new Rectangle(6, num2, num, num3 - 2);
			if (i == _hover)
			{
				Liquid.HoverRow(graphics, r, 12);
			}
			Rectangle r2 = new Rectangle(20, num2 + (num3 - 2 - 20) / 2, 20, 20);
			if (i < Checked.Count && Checked[i])
			{
				Liquid.CheckBox(graphics, r2, check: true, hover: false);
			}
			else
			{
				Liquid.CheckBox(graphics, r2, check: false, i == _hover);
			}
			string kind = pathEntry.Kind;
			int num4 = Math.Max(42, TextRenderer.MeasureText(kind, _fChip, new Size(500, 50), TextFormatFlags.NoPadding).Width + 18);
			Rectangle rectangle = new Rectangle(50, num2 + (num3 - 2 - 20) / 2, num4, 20);
			Liquid.Chip(graphics, rectangle, Ui.KindColor(kind));
			TextRenderer.DrawText(graphics, kind, _fChip, rectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
			int num5 = 50 + num4 + 12;
			int num6 = ((!pathEntry.IsRegistry) ? 88 : 0);
			int num7 = Width - 30 - num5 - num6 - 6;
			if (num7 < 60)
			{
				num7 = 60;
			}
			bool flag = !string.IsNullOrEmpty(pathEntry.Note);
			string text = MainText(pathEntry);
			int num8 = (flag ? (num2 + 5) : (num2 + (num3 - 2 - _fName.Height) / 2));
			TextRenderer.DrawText(graphics, text, _fName, new Rectangle(num5, num8, num7, _fName.Height + 3), pathEntry.Exists ? Theme.Text : Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
			if (flag)
			{
				TextRenderer.DrawText(graphics, pathEntry.Note, _fSmall, new Rectangle(num5, num8 + _fName.Height + 1, num7, _fSmall.Height + 3), Theme.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
			}
			if (!pathEntry.IsRegistry)
			{
				Rectangle bounds = new Rectangle(Width - 28 - num6, num8, num6, _fName.Height + 3);
				if (pathEntry.IsService || pathEntry.IsTask)
				{
					TextRenderer.DrawText(graphics, "系统项", _fSize, bounds, Theme.SubText, TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
				}
				else
				{
					TextRenderer.DrawText(graphics, pathEntry.Exists ? Gfx.FormatSize(pathEntry.Bytes) : "不存在", _fSize, bounds, Theme.Text, TextFormatFlags.NoPrefix | TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
				}
			}
		}
		graphics.Restore(gstate);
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
			int num3 = Math.Max(30, (int)((long)(Height - 12) * (long)Height / _contentH));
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

	public void DoWheel(int delta)
	{
		_scroll -= delta / 120 * 64;
		ClampScroll();
		Invalidate();
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (_thumbDrag)
		{
			int num = _contentH - Height;
			if (num > 0)
			{
				int num2 = Math.Max(30, (int)((long)(Height - 8) * (long)Height / _contentH));
				int num3 = Math.Max(1, Height - 8 - num2);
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
		int num4 = (flag ? (-1) : RowAt(e.Y + _scroll));
		if (num4 != _hover)
		{
			_hover = num4;
			Invalidate();
		}
		Cursor = ((num4 >= 0) ? Cursors.Hand : Cursors.Default);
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
			int num2 = Math.Max(30, (int)((long)(Height - 8) * (long)Height / _contentH));
			int num3 = Math.Max(1, Height - 8 - num2);
			int num4 = e.Y - 4 - num2 / 2;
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
		int num5 = RowAt(e.Y + _scroll);
		if (num5 >= 0 && num5 < Checked.Count)
		{
			Checked[num5] = !Checked[num5];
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

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		_hover = -1;
		_sbHover = false;
		Invalidate();
	}

	protected override void Dispose(bool disposing)
	{
		if (Active == this)
		{
			Active = null;
		}
		if (disposing)
		{
			_fName.Dispose();
			_fSmall.Dispose();
			_fChip.Dispose();
			_fSize.Dispose();
		}
		base.Dispose(disposing);
	}
}
