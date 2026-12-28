using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

public class GlassInput : Control
{
	public TextBox Box;

	private bool _focus;

	public GlassInput()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Theme.Bg;
		Box = new TextBox();
		Box.BorderStyle = BorderStyle.None;
		Box.BackColor = Theme.FieldBg;
		Box.ForeColor = Theme.Text;
		Box.Font = Theme.F("Microsoft YaHei UI", 10f);
		TextBox box = Box;
		EventHandler value = (object param0, EventArgs param1) =>
		{
			_focus = true;
			Invalidate();
		};
		box.GotFocus += value;
		Box.LostFocus += (object param0, EventArgs param1) =>
		{
			_focus = false;
			Invalidate();
		};
		Box.TextChanged += (object param0, EventArgs param1) =>
		{
			Invalidate();
		};
		Controls.Add(Box);
		LayoutBox();
	}

	private void LayoutBox()
	{
		if (Box != null)
		{
			Box.Location = new Point(14, Math.Max(3, (Height - Box.Height) / 2));
			Box.Width = Math.Max(20, Width - 28);
		}
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		LayoutBox();
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		Liquid.Fill(this, graphics);
		Liquid.Card(graphics, new Rectangle(0, 0, Width - 1, Height - 1), Math.Max(10, (Height - 1) / 2), hover: false, _focus, _focus);
	}
}
