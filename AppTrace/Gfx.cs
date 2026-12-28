using System.Drawing;
using System.Drawing.Drawing2D;

namespace AppTrace;

public static class Gfx
{
	public static GraphicsPath RoundRect(Rectangle r, int radius)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		if (radius <= 0)
		{
			graphicsPath.AddRectangle(r);
			return graphicsPath;
		}
		int num = radius * 2;
		if (num > r.Width)
		{
			num = r.Width;
		}
		if (num > r.Height)
		{
			num = r.Height;
		}
		if (num <= 0)
		{
			graphicsPath.AddRectangle(r);
			return graphicsPath;
		}
		graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	public static void FillRound(Graphics g, Color c, Rectangle r, int radius)
	{
		if (r.Width <= 0 || r.Height <= 0)
		{
			return;
		}
		using GraphicsPath path = RoundRect(r, radius);
		using SolidBrush brush = new SolidBrush(c);
		g.FillPath(brush, path);
	}

	public static void DrawRound(Graphics g, Color c, Rectangle r, int radius, float width)
	{
		if (r.Width <= 0 || r.Height <= 0)
		{
			return;
		}
		using GraphicsPath path = RoundRect(new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), radius);
		using Pen pen = new Pen(c, width);
		g.DrawPath(pen, path);
	}

	public static string FormatSize(long bytes)
	{
		if (bytes < 0)
		{
			bytes = 0L;
		}
		if (bytes < 1024)
		{
			return bytes + " B";
		}
		double num = bytes;
		string[] array = new string[4] { "KB", "MB", "GB", "TB" };
		int num2 = -1;
		do
		{
			num /= 1024.0;
			num2++;
		}
		while (num >= 1024.0 && num2 < array.Length - 1);
		if (num >= 100.0)
		{
			return num.ToString("0") + " " + array[num2];
		}
		if (num >= 10.0)
		{
			return num.ToString("0.0") + " " + array[num2];
		}
		return num.ToString("0.00") + " " + array[num2];
	}
}
