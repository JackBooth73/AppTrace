using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

public class GlassCheckBox : Control
{
	private bool _checked;
	private bool _hover;
	private float _checkAmount;
	private float _hoverAmount;
	private float _checkFrom;
	private float _hoverFrom;
	private float _checkTarget;
	private float _hoverTarget;
	private long _started;
	private readonly Timer _timer;

	public bool Checked
	{
		get => _checked;
		set
		{
			if (_checked == value)
				return;
			_checked = value;
			Retarget();
		}
	}

	public GlassCheckBox()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, value: true);
		BackColor = Color.Transparent;
		Cursor = Cursors.Hand;
		Font = Theme.F("Microsoft YaHei UI", 9.5f);
		ForeColor = Theme.Text;
		TabStop = true;
		AccessibleRole = AccessibleRole.CheckButton;
		_timer = new Timer { Interval = 16 };
		_timer.Tick += Animate;
	}

	private void Retarget()
	{
		_checkFrom = _checkAmount;
		_hoverFrom = _hoverAmount;
		_checkTarget = _checked ? 1f : 0f;
		_hoverTarget = (_hover || Focused) && Enabled ? 1f : 0f;
		if (!Motion.Enabled)
		{
			_checkAmount = _checkTarget;
			_hoverAmount = _hoverTarget;
			_timer.Stop();
			Invalidate();
			return;
		}
		_started = Stopwatch.GetTimestamp();
		_timer.Start();
	}

	private void Animate(object sender, EventArgs e)
	{
		float elapsed = (float)((Stopwatch.GetTimestamp() - _started) * 1000.0 / Stopwatch.Frequency);
		float progress = Math.Min(1f, Math.Max(0f, elapsed / 170f));
		float eased = Motion.EaseOutCubic(progress);
		_checkAmount = _checkFrom + (_checkTarget - _checkFrom) * eased;
		_hoverAmount = _hoverFrom + (_hoverTarget - _hoverFrom) * eased;
		Invalidate();
		if (progress >= 1f)
		{
			_checkAmount = _checkTarget;
			_hoverAmount = _hoverTarget;
			_timer.Stop();
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		Liquid.Fill(this, graphics);
		Rectangle box = new Rectangle(4, (Height - 20) / 2, 20, 20);
		Liquid.CheckBox(graphics, box, check: false, hover: _hoverAmount > 0.5f);
		if (_checkAmount > 0.01f)
		{
			using GraphicsPath path = Gfx.RoundRect(box, 6);
			using SolidBrush fill = new SolidBrush(Color.FromArgb((int)(255 * _checkAmount), Theme.Accent));
			graphics.FillPath(fill, path);
			using Pen mark = new Pen(Color.FromArgb((int)(255 * _checkAmount), Color.White), 2.2f);
			mark.StartCap = LineCap.Round;
			mark.EndCap = LineCap.Round;
			mark.LineJoin = LineJoin.Round;
			PointF a = new PointF(box.X + 4, box.Y + 10);
			PointF b = new PointF(box.X + 8, box.Y + 14);
			PointF c = new PointF(box.X + 16, box.Y + 6);
			float markProgress = Math.Min(1f, _checkAmount * 1.5f);
			if (markProgress < 0.4f)
			{
				float t = markProgress / 0.4f;
				graphics.DrawLine(mark, a, new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
			}
			else
			{
				float t = (markProgress - 0.4f) / 0.6f;
				graphics.DrawLines(mark, new PointF[] { a, b, new PointF(b.X + (c.X - b.X) * t, b.Y + (c.Y - b.Y) * t) });
			}
		}
		TextRenderer.DrawText(graphics, Text ?? "", Font, new Rectangle(box.Right + 10, 0, Math.Max(10, Width - box.Right - 14), Height),
			Enabled ? ForeColor : Theme.Muted, TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
		if (Focused && ShowFocusCues && Width > 5 && Height > 5)
		{
			using Pen focusPen = new Pen(Theme.Accent, 1f);
			using GraphicsPath focusPath = Gfx.RoundRect(new Rectangle(1, 1, Width - 3, Height - 3), 8);
			graphics.DrawPath(focusPen, focusPath);
		}
	}

	protected override void OnClick(EventArgs e)
	{
		if (Enabled)
		{
			Checked = !Checked;
			base.OnClick(e);
		}
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Space && Enabled)
		{
			e.Handled = true;
			e.SuppressKeyPress = true;
			OnClick(EventArgs.Empty);
		}
		base.OnKeyDown(e);
	}

	protected override void OnMouseEnter(EventArgs e)
	{
		_hover = true;
		Retarget();
		base.OnMouseEnter(e);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		_hover = false;
		Retarget();
		base.OnMouseLeave(e);
	}

	protected override void OnGotFocus(EventArgs e)
	{
		Retarget();
		base.OnGotFocus(e);
	}

	protected override void OnLostFocus(EventArgs e)
	{
		Retarget();
		base.OnLostFocus(e);
	}

	protected override void OnTextChanged(EventArgs e)
	{
		base.OnTextChanged(e);
		Invalidate();
	}

	protected override void OnEnabledChanged(EventArgs e)
	{
		base.OnEnabledChanged(e);
		if (_timer != null)
			Retarget();
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_timer?.Stop();
			_timer?.Dispose();
		}
		base.Dispose(disposing);
	}
}
