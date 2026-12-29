using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

public class RButton : Button
{
	// 75% of the previous motion speed; periods grow by the reciprocal factor.
	private const double MotionSpeed = 0.75;
	private const double HoverPeriod = 0.22 / MotionSpeed;
	private const double PressPeriod = 0.12 / MotionSpeed;
	private const double ReleasePeriod = 0.42 / MotionSpeed;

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
	private readonly SpringMotion _hoverSpring = new SpringMotion(0);
	private readonly SpringMotion _pressSpring = new SpringMotion(0);
	private readonly SpringMotion _selectedSpring = new SpringMotion(0);
	private readonly SpringMotion _scaleSpring = new SpringMotion(1);
	private long _lastFrame;
	private double _scalePeriod = HoverPeriod;
	private double _scaleDamping = 0.85;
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

	private void RetargetAnimation()
	{
		if (_animationTimer == null)
			return;
		long now = Stopwatch.GetTimestamp();
		if (_animationTimer.Enabled && _lastFrame != 0)
			AdvanceSprings((now - _lastFrame) / (double)Stopwatch.Frequency);
		_hoverSpring.Target = _hover && Enabled ? 1 : 0;
		_pressSpring.Target = _down && Enabled ? 1 : 0;
		_selectedSpring.Target = _selected ? 1 : 0;
		bool releasing = _scaleSpring.Target == 0.95 && !_down && Enabled;
		_scaleSpring.Target = _down && Enabled ? 0.95 : _hover && Enabled ? 1.03 : 1;
		// Press quickly, then settle with a small overshoot on release.
		_scalePeriod = _down && Enabled ? PressPeriod : releasing ? ReleasePeriod : HoverPeriod;
		_scaleDamping = _down && Enabled ? 1.0 : releasing ? 0.42 : 0.85;
		if (!Motion.Enabled)
		{
			_hoverSpring.Snap();
			_pressSpring.Snap();
			_selectedSpring.Snap();
			_scaleSpring.Snap();
			CopySpringValues();
			_animationTimer.Stop();
			Invalidate();
			return;
		}
		_lastFrame = now;
		if (!_animationTimer.Enabled)
			_animationTimer.Start();
	}

	private void CopySpringValues()
	{
		_hoverAmount = Math.Max(0, Math.Min(1, (float)_hoverSpring.Value));
		_pressAmount = Math.Max(0, Math.Min(1, (float)_pressSpring.Value));
		_selectedAmount = Math.Max(0, Math.Min(1, (float)_selectedSpring.Value));
	}

	private bool AdvanceSprings(double seconds)
	{
		bool hoverDone = _hoverSpring.Step(seconds, HoverPeriod, 0.85);
		bool pressDone = _pressSpring.Step(seconds, PressPeriod, 1.0);
		bool selectedDone = _selectedSpring.Step(seconds, HoverPeriod, 0.85);
		bool scaleDone = _scaleSpring.Step(seconds, _scalePeriod, _scaleDamping);
		CopySpringValues();
		return hoverDone && pressDone && selectedDone && scaleDone;
	}

	private void Animate(object sender, EventArgs e)
	{
		long now = Stopwatch.GetTimestamp();
		bool done = AdvanceSprings((now - _lastFrame) / (double)Stopwatch.Frequency);
		_lastFrame = now;
		Invalidate();
		if (done)
			_animationTimer.Stop();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		Liquid.Fill(this, graphics);

		float hover = _hoverAmount;
		float press = _pressAmount;
		// Reserve a little space so the hover enlargement stays inside the control.
		float scale = Math.Max(0.90f, Math.Min(1.04f, (float)_scaleSpring.Value));
		int padX = Math.Max(2, (int)Math.Ceiling(Width * 0.02));
		int padY = Math.Max(2, (int)Math.Ceiling(Height * 0.02));
		float bodyWidth = Math.Max(1, Width - 2 * padX) * scale;
		float bodyHeight = Math.Max(1, Height - 2 * padY) * scale;
		Rectangle rectangle = Rectangle.Round(new RectangleF((Width - bodyWidth) / 2,
			(Height - bodyHeight) / 2, bodyWidth, bodyHeight));
		if (rectangle.Width < 1 || rectangle.Height < 1) return;
		int radius = Math.Min(Radius, rectangle.Height / 2);
		Color baseFill = Fill.IsEmpty ? Theme.Surface2 : Fill;
		bool colorful = Liquid.IsColorful(baseFill);
		if (Enabled && hover > 0.01f && rectangle.Height > 8)
		{
			Rectangle shadow = new Rectangle(rectangle.X, rectangle.Y + 1, rectangle.Width, rectangle.Height);
			Gfx.FillRound(graphics, Color.FromArgb((int)(38 * hover), 0, 0, 0), shadow, radius);
		}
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
