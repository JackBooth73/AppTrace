using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

public class DropZone : Control
{
	private bool _dragOver;
	private bool _hover;
	private bool _busy;
	private string _busyText = "";
	private float _hoverAmount;
	private float _hoverFrom;
	private float _hoverTarget;
	private long _hoverStarted;
	private long _busyStarted;
	private int _dots;
	private int _angle;
	private readonly Timer _timer;
	private readonly Font _titleFont = Theme.F("Microsoft YaHei UI", 12f, FontStyle.Bold);
	private readonly Font _detailFont = Theme.F("Microsoft YaHei UI", 8.75f);

	public bool Busy
	{
		get => _busy;
		set
		{
			_busy = value;
			if (value)
			{
				_busyStarted = Stopwatch.GetTimestamp();
				if (Motion.Enabled)
					_timer.Start();
			}
			else if (Math.Abs(_hoverAmount - _hoverTarget) < 0.001f)
			{
				_timer.Stop();
			}
			Invalidate();
		}
	}

	public string BusyText
	{
		get => _busyText;
		set { _busyText = value ?? ""; Invalidate(); }
	}

	public event Action<string[]> FilesDropped;
	public event Action PickRequested;

	public DropZone()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, value: true);
		AllowDrop = true;
		BackColor = Theme.Bg;
		Cursor = Cursors.Hand;
		TabStop = true;
		AccessibleRole = AccessibleRole.PushButton;
		AccessibleName = "选择文件或拖入项目进行分析";
		_timer = new Timer { Interval = 16 };
		_timer.Tick += Animate;
	}

	private void RetargetHover()
	{
		_hoverFrom = _hoverAmount;
		_hoverTarget = _hover || _dragOver || Focused ? 1f : 0f;
		if (!Motion.Enabled)
		{
			_hoverAmount = _hoverTarget;
			Invalidate();
			return;
		}
		_hoverStarted = Stopwatch.GetTimestamp();
		_timer.Start();
	}

	private void Animate(object sender, EventArgs e)
	{
		long now = Stopwatch.GetTimestamp();
		float elapsed = (float)((now - _hoverStarted) * 1000.0 / Stopwatch.Frequency);
		float progress = Math.Min(1f, Math.Max(0f, elapsed / 180f));
		float eased = Motion.EaseOutCubic(progress);
		_hoverAmount = _hoverFrom + (_hoverTarget - _hoverFrom) * eased;
		if (_busy)
		{
			double busyMs = (now - _busyStarted) * 1000.0 / Stopwatch.Frequency;
			_angle = (int)(busyMs * 0.38) % 360;
			_dots = (int)(busyMs / 400) % 4;
		}
		Invalidate();
		if (!_busy && progress >= 1f)
		{
			_hoverAmount = _hoverTarget;
			_timer.Stop();
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		Liquid.Fill(this, graphics);
		if (Width < 40 || Height < 40)
			return;

		Rectangle card = new Rectangle(0, 0, Width - 1, Height - 1);
		Liquid.Card(graphics, card, 18, _dragOver, selected: false, accentBorder: _dragOver);
		if (_hoverAmount > 0.01f)
		{
			using GraphicsPath path = Gfx.RoundRect(card, 18);
			using SolidBrush tint = new SolidBrush(Color.FromArgb((int)(17 * _hoverAmount), Theme.Accent));
			graphics.FillPath(tint, path);
			using Pen border = new Pen(Color.FromArgb((int)(150 * _hoverAmount), Theme.Accent), 1.2f);
			graphics.DrawPath(border, path);
		}

		int iconSize = 38;
		Rectangle icon = new Rectangle((Width - iconSize) / 2, 10, iconSize, iconSize);
		using (GraphicsPath iconPath = Gfx.RoundRect(icon, 13))
		{
			using SolidBrush iconBrush = new SolidBrush(Color.FromArgb((int)(28 + _hoverAmount * 23), Theme.Accent));
			graphics.FillPath(iconBrush, iconPath);
			using Pen iconBorder = new Pen(Color.FromArgb(65 + (int)(75 * _hoverAmount), Theme.Accent), 1f);
			graphics.DrawPath(iconBorder, iconPath);
		}
		int cx = icon.Left + icon.Width / 2;
		int cy = icon.Top + icon.Height / 2;
		if (_busy)
		{
			using Pen track = new Pen(Color.FromArgb(65, Theme.Accent), 2.5f);
			using Pen spinner = new Pen(Theme.Accent, 2.5f);
			spinner.StartCap = LineCap.Round;
			spinner.EndCap = LineCap.Round;
			graphics.DrawEllipse(track, cx - 9, cy - 9, 18, 18);
			graphics.DrawArc(spinner, cx - 9, cy - 9, 18, 18, _angle, 105);
		}
		else
		{
			using Pen arrow = new Pen(Theme.Accent, 2f);
			arrow.StartCap = LineCap.Round;
			arrow.EndCap = LineCap.Round;
			graphics.DrawLine(arrow, cx, cy - 8, cx, cy + 5);
			graphics.DrawLine(arrow, cx - 5, cy, cx, cy + 5);
			graphics.DrawLine(arrow, cx + 5, cy, cx, cy + 5);
			graphics.DrawLine(arrow, cx - 8, cy + 10, cx + 8, cy + 10);
		}

		string title = _busy ? "正在分析" + new string('.', _dots) : (_dragOver ? "松手开始分析" : "拖入应用、文件或文件夹");
		string detail = _busy ? _busyText : "点击选择文件 · 支持一次拖入多个项目";
		TextRenderer.DrawText(graphics, title, _titleFont, new Rectangle(12, 51, Width - 24, 26), Theme.Text,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		TextRenderer.DrawText(graphics, detail, _detailFont, new Rectangle(18, 80, Width - 36, 20), Theme.SubText,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

		if (Focused && ShowFocusCues)
		{
			using GraphicsPath focusPath = Gfx.RoundRect(new Rectangle(2, 2, Width - 5, Height - 5), 17);
			using Pen focusPen = new Pen(Theme.Accent, 2f);
			graphics.DrawPath(focusPen, focusPath);
		}
	}

	protected override void OnMouseEnter(EventArgs e)
	{
		_hover = true;
		RetargetHover();
		base.OnMouseEnter(e);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		_hover = false;
		RetargetHover();
		base.OnMouseLeave(e);
	}

	protected override void OnGotFocus(EventArgs e)
	{
		RetargetHover();
		base.OnGotFocus(e);
	}

	protected override void OnLostFocus(EventArgs e)
	{
		RetargetHover();
		base.OnLostFocus(e);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
		{
			e.Handled = true;
			e.SuppressKeyPress = true;
			PickRequested?.Invoke();
		}
		base.OnKeyDown(e);
	}

	protected override void OnDragEnter(DragEventArgs e)
	{
		base.OnDragEnter(e);
		if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
		{
			e.Effect = DragDropEffects.Copy;
			_dragOver = true;
			RetargetHover();
		}
	}

	protected override void OnDragOver(DragEventArgs e)
	{
		base.OnDragOver(e);
		if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
			e.Effect = DragDropEffects.Copy;
	}

	protected override void OnDragLeave(EventArgs e)
	{
		base.OnDragLeave(e);
		_dragOver = false;
		RetargetHover();
	}

	protected override void OnDragDrop(DragEventArgs e)
	{
		base.OnDragDrop(e);
		_dragOver = false;
		RetargetHover();
		try
		{
			if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
				FilesDropped?.Invoke(files);
		}
		catch { }
	}

	protected override void OnMouseClick(MouseEventArgs e)
	{
		base.OnMouseClick(e);
		if (e.Button == MouseButtons.Left)
			PickRequested?.Invoke();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_timer?.Stop();
			_timer?.Dispose();
			_titleFont.Dispose();
			_detailFont.Dispose();
		}
		base.Dispose(disposing);
	}
}
