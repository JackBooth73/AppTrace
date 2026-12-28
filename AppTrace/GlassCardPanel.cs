using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

public class GlassCardPanel : Panel
{
	public int Radius = 16;

	public GlassCardPanel()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		DoubleBuffered = true;
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		Liquid.Fill(this, e.Graphics);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		Liquid.Card(graphics, new Rectangle(0, 0, Width - 1, Height - 1), Radius, hover: false, selected: false, accentBorder: false);
		base.OnPaint(e);
	}
}
