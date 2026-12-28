using System;
using System.Windows.Forms;

namespace AppTrace;

public class GlassForm : Form
{
	public GlassForm()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		DoubleBuffered = true;
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		Liquid.ApplyWindowChrome(Handle);
	}

	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		Liquid.ApplyWindowChrome(Handle);
		try
		{
			BeginInvoke((Action)(() =>
			{
				if (!IsDisposed && IsHandleCreated)
				{
					Liquid.ApplyWindowChrome(Handle);
				}
			}));
		}
		catch
		{
		}
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		Liquid.Fill(this, e.Graphics);
	}
}
