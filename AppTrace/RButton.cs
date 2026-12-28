using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

public class RButton : Button
{
	private Color _fill = Theme.Surface2;
	private Color _fillHover = Theme.ButtonHover;
	private Color _textCol = Theme.Text;
	private Color _borderCol = Theme.Border;
	private bool _selected;
	private bool _hover;
	private bool _down;
	private float _hoverAmount;
	private float _pressAmount;
	private float _selectedAmount;
	private float _hoverFrom;
	private float _pressFrom;
	private float _selectedFrom;
	private float _hoverTarget;
	private float _pressTarget;
	private float _selectedTarget;
	private long _animationStarted;
	private readonly Timer _animationTimer;

	public Color Fill { get => _fill; set { _fill = value; Invalidate(); } }
	public Color FillHover { get => _fillHover; set { _fillHover = value; Invalidate(); } }
	public Color TextCol { get => _textCol; set { _textCol = value; Invalidate(); } }
	public Color BorderCol { get => _borderCol; set { _borderCol = value; Invalidate(); } }
	public bool ShowBorder { get; set; } = true;
	public int Radius { get; set; } = 12;
	public bool Selected
	{
		get => _selected;
		set
		{
			if (_selected != value)
			{
				_selected = value;
				RetargetAnimation();
			}
		}
	}

	public RButton()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		FlatStyle = FlatStyle.Flat;
		FlatAppearance.BorderSize = 0;
		FlatAppearance.MouseDownBackColor = Color.Transparent;
		FlatAppearance.MouseOverBackColor = Color.Transparent;
		BackColor = Color.Transparent;
		Font = Theme.F("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
		Cursor = Cursors.Hand;
		TabStop = true;
		AccessibleRole = AccessibleRole.PushButton;
		_animationTimer = new Timer { Interval = 16 };
		_animationTimer.Tick += Animate;
	}

	private static float Progress(long now, long started, int durationMs)
	{
		if (started == 0)
			return 1f;
		float elapsed = (float)((now - started) * 1000.0 / Stopwatch.Frequency);
		return Math.Min(1f, Math.Max(0f, elapsed / durationMs));
	}

	private void RetargetAnimation()
	{
		if (_animationTimer == null)
			return;
		_hoverFrom = _hoverAmount;
		_pressFrom = _pressAmount;
		_selectedFrom = _selectedAmount;
		_hoverTarget = _hover && Enabled ? 1f : 0f;
		_pressTarget = _down && Enabled ? 1f : 0f;
		_selectedTarget = _selected ? 1f : 0f;
		if (!Motion.Enabled)
		{
			_hoverAmount = _hoverTarget;
			_pressAmount = _pressTarget;
			_selectedAmount = _selectedTarget;
			_animationTimer.Stop();
			Invalidate();
			return;
		}
		_animationStarted = Stopwatch.GetTimestamp();
		if (!_animationTimer.Enabled)
			_animationTimer.Start();
	}

	private void Animate(object sender, EventArgs e)
	{
		long now = Stopwatch.GetTimestamp();
		float hoverProgress = Motion.EaseOutCubic(Progress(now, _animationStarted, 170));
		float pressProgress = Motion.EaseOutCubic(Progress(now, _animationStarted, 105));
		float selectedProgress = Motion.EaseOutCubic(Progress(now, _animationStarted, 190));
		_hoverAmount = _hoverFrom + (_hoverTarget - _hoverFrom) * hoverProgress;
		_pressAmount = _pressFrom + (_pressTarget - _pressFrom) * pressProgress;
		_selectedAmount = _selectedFrom + (_selectedTarget - _selectedFrom) * selectedProgress;
		Invalidate();
		if (hoverProgress >= 1f && pressProgress >= 1f && selectedProgress >= 1f)
		{
			_hoverAmount = _hoverTarget;
			_pressAmount = _pressTarget;
			_selectedAmount = _selectedTarget;
			_animationTimer.Stop();
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		Liquid.Fill(this, graphics);

		float hover = _hoverAmount;
		float press = _pressAmount;
		int inset = (int)Math.Round(press * 1.1f);
		int yOffset = (int)Math.Round(-hover * 0.5f + press * 1.4f);
		Rectangle rectangle = new Rectangle(inset + 1, inset + 1 + yOffset, Math.Max(1, Width - 3 - inset * 2), Math.Max(1, Height - 3 - inset * 2));
		int radius = Math.Min(Radius, rectangle.Height / 2);
		Color baseFill = Fill.IsEmpty ? Theme.Surface2 : Fill;
		bool colorful = Liquid.IsColorful(baseFill);
		if (!FillHover.IsEmpty && hover > 0f)
			baseFill = Liquid.Mix(baseFill, FillHover, hover * 0.65f);
		if (!colorful && _selectedAmount > 0f)
			baseFill = Liquid.Mix(baseFill, Theme.Accent, 0.16f * _selectedAmount);

		using (GraphicsPath path = Gfx.RoundRect(rectangle, radius))
		{
			if (!Enabled)
			{
				Color disabled = Liquid.Mix(Theme.Surface2, baseFill, 0.10f);
				using SolidBrush disabledBrush = new SolidBrush(disabled);
				graphics.FillPath(disabledBrush, path);
			}
			else if (colorful)
			{
				Color top = Liquid.Lighten(baseFill, 0.045f + hover * 0.025f);
				Color bottom = Liquid.Lighten(baseFill, -0.07f + hover * 0.04f);
				if (press > 0.01f)
				{
					top = Liquid.Mix(top, Color.Black, 0.08f * press);
					bottom = Liquid.Mix(bottom, Color.Black, 0.14f * press);
				}
				using LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(rectangle.X, rectangle.Y - 1, rectangle.Width, rectangle.Height + 2), top, bottom, 90f);
				graphics.FillPath(brush, path);
			}
			else
			{
				Color top = Liquid.Mix(baseFill, Color.White, (Theme.Light ? 0.10f : 0.035f) + hover * 0.055f);
				Color bottom = Liquid.Mix(baseFill, Color.Black, 0.035f + press * 0.075f);
				using LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(rectangle.X, rectangle.Y - 1, rectangle.Width, rectangle.Height + 2), top, bottom, 90f);
				graphics.FillPath(brush, path);
			}

			if (ShowBorder || _selectedAmount > 0.01f)
			{
				Color border = _selectedAmount > 0.01f
					? Liquid.Mix(BorderCol.IsEmpty ? Theme.Border : BorderCol, Theme.Accent, _selectedAmount)
					: (BorderCol.IsEmpty ? Theme.Border : BorderCol);
				int alpha = Enabled ? (int)(150 + hover * 70 + _selectedAmount * 35) : 72;
				using Pen pen = new Pen(Color.FromArgb(Math.Min(255, alpha), border), _selectedAmount > 0.01f ? 1.2f : 1f);
				graphics.DrawPath(pen, path);
			}

			if (Enabled && rectangle.Width > radius * 2 + 14)
			{
				Rectangle highlight = new Rectangle(rectangle.X + radius, rectangle.Y + 1, rectangle.Width - radius * 2, 1);
				using Pen highlightPen = new Pen(Color.FromArgb((int)(22 + hover * 34), 255, 255, 255));
				graphics.DrawLine(highlightPen, highlight.Left, highlight.Top, highlight.Right, highlight.Top);
			}
		}

		if (Focused && ShowFocusCues && Width > 5 && Height > 5)
		{
			Rectangle focusRect = new Rectangle(1, 1, Width - 3, Height - 3);
			using GraphicsPath focusPath = Gfx.RoundRect(focusRect, radius + 2);
			using Pen focusPen = new Pen(Color.FromArgb(225, Theme.Accent), 2f);
			graphics.DrawPath(focusPen, focusPath);
		}

		Color textColor = Enabled ? TextCol : Theme.Muted;
		Rectangle textBounds = new Rectangle(0, (int)Math.Round(press * 1.2f), Width, Height);
		TextRenderer.DrawText(graphics, Text, Font, textBounds, textColor, TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
	}

	protected override void OnMouseEnter(EventArgs e)
	{
		_hover = true;
		RetargetAnimation();
		base.OnMouseEnter(e);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		_hover = false;
		_down = false;
		RetargetAnimation();
		base.OnMouseLeave(e);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left)
		{
			_down = true;
			RetargetAnimation();
		}
		base.OnMouseDown(e);
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		_down = false;
		RetargetAnimation();
		base.OnMouseUp(e);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
		{
			_down = true;
			RetargetAnimation();
		}
		base.OnKeyDown(e);
	}

	protected override void OnKeyUp(KeyEventArgs e)
	{
		if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
		{
			_down = false;
			RetargetAnimation();
		}
		base.OnKeyUp(e);
	}

	protected override void OnEnabledChanged(EventArgs e)
	{
		if (!Enabled)
			_down = false;
		RetargetAnimation();
		base.OnEnabledChanged(e);
	}

	protected override void OnTextChanged(EventArgs e)
	{
		Invalidate();
		base.OnTextChanged(e);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_animationTimer.Stop();
			_animationTimer.Dispose();
		}
		base.Dispose(disposing);
	}
}
