using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

/// <summary>无边框窗口的自定义标题栏按钮（最小化 / 最大化·还原 / 关闭）。</summary>
public class WinCaptionButton : Control
{
	public enum WinCaptionButtonKind
	{
		Minimize,
		Maximize,
		Close
	}

	public WinCaptionButtonKind Kind;

	public bool IsRestore;

	private bool _hover;

	private bool _pressed;

	public WinCaptionButton(WinCaptionButtonKind kind)
	{
		Kind = kind;
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, value: true);
		SetStyle(ControlStyles.Selectable, value: false);
		BackColor = Color.Transparent;
		TabStop = false;
		Size = new Size(46, 34);
	}

	protected override void OnMouseEnter(EventArgs e)
	{
		base.OnMouseEnter(e);
		_hover = true;
		Invalidate();
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		_hover = false;
		_pressed = false;
		Invalidate();
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button == MouseButtons.Left)
		{
			_pressed = true;
			Invalidate();
		}
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		base.OnMouseUp(e);
		_pressed = false;
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		if (_hover)
		{
			Color color;
			if (Kind == WinCaptionButtonKind.Close)
			{
				color = (_pressed ? Color.FromArgb(255, 150, 43, 28) : Color.FromArgb(255, 196, 43, 28));
			}
			else if (Theme.Light)
			{
				color = (_pressed ? Color.FromArgb(42, 0, 0, 0) : Color.FromArgb(22, 0, 0, 0));
			}
			else
			{
				color = (_pressed ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(26, 255, 255, 255));
			}
			using (SolidBrush brush = new SolidBrush(color))
			{
				graphics.FillRectangle(brush, ClientRectangle);
			}
		}
		Color color2;
		if (Kind == WinCaptionButtonKind.Close && _hover)
		{
			color2 = Color.White;
		}
		else
		{
			color2 = (Theme.Light ? Color.FromArgb(235, 44, 52, 70) : Color.FromArgb(232, 241, 244, 252));
		}
		using Pen pen = new Pen(color2, 1.2f);
		float num = (float)Width / 2f;
		float num2 = (float)Height / 2f;
		if (Kind == WinCaptionButtonKind.Minimize)
		{
			graphics.DrawLine(pen, num - 5f, num2, num + 5f, num2);
			return;
		}
		if (Kind == WinCaptionButtonKind.Close)
		{
			graphics.DrawLine(pen, num - 4.5f, num2 - 4.5f, num + 4.5f, num2 + 4.5f);
			graphics.DrawLine(pen, num + 4.5f, num2 - 4.5f, num - 4.5f, num2 + 4.5f);
			return;
		}
		if (IsRestore)
		{
			graphics.DrawRectangle(pen, num - 2.5f, num2 - 4.5f, 7f, 7f);
			graphics.DrawRectangle(pen, num - 4.5f, num2 - 2.5f, 7f, 7f);
		}
		else
		{
			graphics.DrawRectangle(pen, num - 5f, num2 - 5f, 10f, 10f);
		}
	}
}