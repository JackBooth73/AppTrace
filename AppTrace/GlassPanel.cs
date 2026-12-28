using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

public class GlassPanel : Panel
{
	public bool FloatingDock;

	public bool HeaderBar;

	public GlassPanel()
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
		if (FloatingDock)
		{
			Rectangle r = new Rectangle(14, 7, Width - 29, Height - 15);
			if (r.Width > 20 && r.Height > 10)
			{
				Liquid.Card(graphics, r, 22, hover: false, selected: false, accentBorder: false);
			}
		}
		if (HeaderBar)
		{
			Liquid.LogoMark(graphics, new Rectangle(22, 15, 36, 36));
		}
		base.OnPaint(e);
	}
}
