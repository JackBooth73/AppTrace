using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AppTrace;

public static class Liquid
{
	private static readonly Dictionary<string, Bitmap> _cache = new Dictionary<string, Bitmap>();

	private static Bitmap _wallpaper;

	private static Bitmap _logo;

	private static readonly List<string> _order = new List<string>();

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

	public static void ApplyWindowChrome(IntPtr hwnd)
	{
		if (hwnd == IntPtr.Zero)
		{
			return;
		}
		try
		{
			int attrValue = ((!Theme.Light) ? 1 : 0);
			if (DwmSetWindowAttribute(hwnd, 20, ref attrValue, 4) != 0)
			{
				DwmSetWindowAttribute(hwnd, 19, ref attrValue, 4);
			}
			int attrValue2 = 2;
			DwmSetWindowAttribute(hwnd, 33, ref attrValue2, 4);
			int caption = ColorTranslator.ToWin32(Theme.Surface);
			int captionText = ColorTranslator.ToWin32(Theme.Text);
			int border = ColorTranslator.ToWin32(Theme.Border);
			DwmSetWindowAttribute(hwnd, 35, ref caption, 4);
			DwmSetWindowAttribute(hwnd, 36, ref captionText, 4);
			DwmSetWindowAttribute(hwnd, 34, ref border, 4);
		}
		catch
		{
		}
	}

	public static Color Mix(Color a, Color b, float t)
	{
		if (t < 0f)
		{
			t = 0f;
		}
		if (t > 1f)
		{
			t = 1f;
		}
		return Color.FromArgb(255, (int)((float)(int)a.R + (float)(b.R - a.R) * t + 0.5f), (int)((float)(int)a.G + (float)(b.G - a.G) * t + 0.5f), (int)((float)(int)a.B + (float)(b.B - a.B) * t + 0.5f));
	}

	public static Color Lighten(Color c, float t)
	{
		if (t >= 0f)
		{
			return Mix(c, Color.FromArgb(255, 255, 255), t);
		}
		return Mix(c, Color.FromArgb(255, 0, 0, 0), 0f - t);
	}

	public static bool IsColorful(Color c)
	{
		int num = Math.Max(c.R, Math.Max(c.G, c.B));
		int num2 = Math.Min(c.R, Math.Min(c.G, c.B));
		return num - num2 > 55;
	}

	private static Size Bucket(int w, int h)
	{
		int num = Math.Max(64, (w + 63) / 64 * 64);
		int num2 = Math.Max(64, (h + 63) / 64 * 64);
		if (num > 3840)
		{
			num = 3840;
		}
		if (num2 > 2160)
		{
			num2 = 2160;
		}
		return new Size(num, num2);
	}

	private static Bitmap GetBackdrop(int w, int h)
	{
		Size size = Bucket(w, h);
		string text = (Theme.Light ? "L" : "D") + size.Width + "x" + size.Height;
		lock (_cache)
		{
			if (_cache.TryGetValue(text, out var value))
			{
				return value;
			}
			value = RenderBackdrop(size.Width, size.Height);
			_cache[text] = value;
			_order.Add(text);
			while (_order.Count > 4)
			{
				string key = _order[0];
				_order.RemoveAt(0);
				if (_cache.TryGetValue(key, out var value2))
				{
					_cache.Remove(key);
					value2.Dispose();
				}
			}
			return value;
		}
	}

	private static void Blob(Graphics g, int W, int H, float nx, float ny, float nw, float nh, Color c)
	{
		float num = (nx + nw / 2f) * (float)W;
		float num2 = (ny + nh / 2f) * (float)H;
		float num3 = nw * (float)W * 0.5f;
		float num4 = nh * (float)H * 0.5f;
		if (num3 < 4f || num4 < 4f)
		{
			return;
		}
		float[] array = new float[4] { 1f, 0.78f, 0.56f, 0.38f };
		float[] array2 = new float[4] { 0.3f, 0.38f, 0.48f, 0.58f };
		for (int i = 0; i < array.Length; i++)
		{
			float num5 = array[i];
			RectangleF rect = new RectangleF(num - num3 * num5, num2 - num4 * num5, num3 * 2f * num5, num4 * 2f * num5);
			using GraphicsPath graphicsPath = new GraphicsPath();
			graphicsPath.AddEllipse(rect);
			using PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
			int num6 = (int)((float)(int)c.A * array2[i]);
			if (num6 > 255)
			{
				num6 = 255;
			}
			pathGradientBrush.CenterColor = Color.FromArgb(num6, c.R, c.G, c.B);
			pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, c.R, c.G, c.B) };
			pathGradientBrush.CenterPoint = new PointF(num, num2);
			g.FillPath(pathGradientBrush, graphicsPath);
		}
	}

	private static Bitmap GetWallpaper()
	{
		if (_wallpaper != null)
		{
			return _wallpaper;
		}
		try
		{
			using (var stream = typeof(Liquid).Assembly.GetManifestResourceStream("background.jpg"))
			{
				if (stream != null)
				{
					using (Image source = Image.FromStream(stream))
					{
						_wallpaper = new Bitmap(source);
					}
				}
			}
		}
		catch
		{
		}
		return _wallpaper;
	}

	private static bool TryRenderWallpaper(Graphics graphics, int w, int h)
	{
		Bitmap wallpaper = GetWallpaper();
		if (wallpaper == null)
		{
			return false;
		}
		float scale = Math.Max((float)w / wallpaper.Width, (float)h / wallpaper.Height);
		int drawWidth = Math.Max(w, (int)Math.Ceiling(wallpaper.Width * scale));
		int drawHeight = Math.Max(h, (int)Math.Ceiling(wallpaper.Height * scale));
		Rectangle destination = new Rectangle((w - drawWidth) / 2, (h - drawHeight) / 2, drawWidth, drawHeight);
		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
		graphics.DrawImage(wallpaper, destination, new Rectangle(0, 0, wallpaper.Width, wallpaper.Height), GraphicsUnit.Pixel);
		Color overlay = Theme.Light ? Color.FromArgb(224, 239, 244, 255) : Color.FromArgb(102, 7, 10, 22);
		using (SolidBrush brush = new SolidBrush(overlay))
		{
			graphics.FillRectangle(brush, 0, 0, w, h);
		}
		Color topShade = Theme.Light ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(20, 0, 0, 0);
		Color bottomShade = Theme.Light ? Color.FromArgb(65, 238, 242, 255) : Color.FromArgb(72, 5, 8, 18);
		using (LinearGradientBrush shade = new LinearGradientBrush(new Rectangle(0, 0, w, h), topShade, bottomShade, 90f))
		{
			graphics.FillRectangle(shade, 0, 0, w, h);
		}
		return true;
	}

	private static Bitmap RenderBackdrop(int w, int h)
	{
		Bitmap bitmap = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
			if (TryRenderWallpaper(graphics, w, h))
			{
				return bitmap;
			}
			if (!Theme.Light)
			{
				using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(7, 10, 22), Color.FromArgb(9, 13, 30), 70f))
				{
					graphics.FillRectangle(brush, 0, 0, w, h);
				}
				Blob(graphics, w, h, -0.2f, -0.26f, 1.05f, 1f, Color.FromArgb(170, 74, 92, 255));
				Blob(graphics, w, h, 0.48f, -0.32f, 0.88f, 0.84f, Color.FromArgb(135, 26, 182, 246));
				Blob(graphics, w, h, 0.52f, 0.42f, 0.88f, 0.88f, Color.FromArgb(150, 184, 66, 255));
				Blob(graphics, w, h, -0.28f, 0.38f, 0.84f, 0.86f, Color.FromArgb(150, 24, 110, 242));
				Blob(graphics, w, h, 0.18f, 0.68f, 0.66f, 0.56f, Color.FromArgb(90, 20, 212, 206));
				Blob(graphics, w, h, 0.33f, 0.2f, 0.48f, 0.44f, Color.FromArgb(60, 255, 118, 190));
				using LinearGradientBrush brush2 = new LinearGradientBrush(new Rectangle(0, 0, w, Math.Max(2, h / 3)), Color.FromArgb(15, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
				graphics.FillRectangle(brush2, 0, 0, w, Math.Max(2, h / 3));
			}
			else
			{
				using (LinearGradientBrush brush3 = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(240, 245, 255), Color.FromArgb(236, 243, 255), 65f))
				{
					graphics.FillRectangle(brush3, 0, 0, w, h);
				}
				Blob(graphics, w, h, -0.2f, -0.26f, 0.96f, 0.92f, Color.FromArgb(155, 118, 168, 255));
				Blob(graphics, w, h, 0.46f, -0.3f, 0.92f, 0.86f, Color.FromArgb(145, 208, 168, 255));
				Blob(graphics, w, h, 0.54f, 0.4f, 0.88f, 0.88f, Color.FromArgb(145, 255, 188, 220));
				Blob(graphics, w, h, -0.3f, 0.4f, 0.88f, 0.88f, Color.FromArgb(135, 138, 228, 250));
				Blob(graphics, w, h, 0.3f, 0.04f, 0.5f, 0.4f, Color.FromArgb(115, 255, 222, 178));
				Blob(graphics, w, h, 0.26f, 0.68f, 0.58f, 0.46f, Color.FromArgb(110, 166, 244, 214));
			}
		}
		return bitmap;
	}

	private static Point OffsetToRoot(Control c)
	{
		int num = 0;
		int num2 = 0;
		Control control = c;
		while (control != null && control.Parent != null)
		{
			num += control.Left;
			num2 += control.Top;
			control = control.Parent;
		}
		return new Point(num, num2);
	}

	public static void Fill(Control c, Graphics g)
	{
		if (c == null || g == null)
		{
			return;
		}
		int width = c.Width;
		int height = c.Height;
		if (width <= 0 || height <= 0)
		{
			return;
		}
		try
		{
			Control control = c;
			while (control.Parent != null)
			{
				control = control.Parent;
			}
			Bitmap backdrop = GetBackdrop(control.ClientSize.Width, control.ClientSize.Height);
			Point point = ((c is Form) ? Point.Empty : OffsetToRoot(c));
			int num = point.X;
			int num2 = point.Y;
			int num3 = width;
			int num4 = height;
			if (num < 0)
			{
				num3 += num;
				num = 0;
			}
			if (num2 < 0)
			{
				num4 += num2;
				num2 = 0;
			}
			if (num + num3 > backdrop.Width)
			{
				num3 = backdrop.Width - num;
			}
			if (num2 + num4 > backdrop.Height)
			{
				num4 = backdrop.Height - num2;
			}
			if (num3 <= 0 || num4 <= 0)
			{
				g.Clear(Theme.Bg);
			}
			else
			{
				g.DrawImage(backdrop, new Rectangle(0, 0, num3, num4), new Rectangle(num, num2, num3, num4), GraphicsUnit.Pixel);
			}
		}
		catch
		{
			try
			{
				g.Clear(Theme.Bg);
			}
			catch
			{
			}
		}

		// Repaint the floating surface beneath child controls so their corners
		// match the panel they sit on.
		int offsetX = 0;
		int offsetY = 0;
		Control child = c;
		while (child.Parent != null)
		{
			offsetX += child.Left;
			offsetY += child.Top;
			Control parent = child.Parent;
			if (parent is GlassPanel panel && panel.FloatingDock && panel.Width > 50 && panel.Height > 20)
			{
				GraphicsState state = g.Save();
				g.TranslateTransform(-offsetX, -offsetY);
				Card(g, new Rectangle(14, 7, panel.Width - 29, panel.Height - 15), 22, hover: false, selected: false, accentBorder: false);
				g.Restore(state);
			}
			child = parent;
		}
	}

	public static void Card(Graphics g, Rectangle r, int radius, bool hover, bool selected, bool accentBorder)
	{
		if (r.Width < 4 || r.Height < 4)
		{
			return;
		}
		bool light = Theme.Light;
		SmoothingMode smoothingMode = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		int num = (light ? 4 : 3);
		for (int num2 = num; num2 >= 1; num2--)
		{
			Rectangle r2 = r;
			r2.Inflate(num2, num2);
			r2.Offset(0, (!light) ? 1 : 2);
			using GraphicsPath path = Gfx.RoundRect(r2, radius + num2);
			using SolidBrush brush = new SolidBrush(light ? Color.FromArgb(4 + num2, 30, 60, 120) : Color.FromArgb(8 + num2 * 3, 0, 0, 0));
			g.FillPath(brush, path);
		}
		using (GraphicsPath path2 = Gfx.RoundRect(r, radius))
		{
			Color color;
			Color color2;
			if (!light)
			{
				color = selected ? Liquid.Mix(Theme.Surface2, Theme.Accent, 0.12f) : Theme.Surface2;
				color2 = hover ? Theme.SurfaceHover : Theme.Surface;
			}
			else
			{
				color = Theme.Surface;
				color2 = hover ? Theme.SurfaceHover : Theme.Surface2;
			}
			using (LinearGradientBrush brush2 = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), color, color2, 90f))
			{
				g.FillPath(brush2, path2);
			}
			if (selected || accentBorder)
			{
				int alpha;
				if (selected)
				{
					alpha = (light ? 40 : 46);
				}
				else
				{
					alpha = (light ? 20 : 24);
				}
				using SolidBrush brush3 = new SolidBrush(Color.FromArgb(alpha, Theme.Accent));
				g.FillPath(brush3, path2);
			}
			Rectangle rect = new Rectangle(r.X, r.Y, r.Width, Math.Max(8, r.Height / 2));
			using (LinearGradientBrush brush4 = new LinearGradientBrush(new Rectangle(rect.X, rect.Y - 1, rect.Width, rect.Height + 1), Color.FromArgb(light ? 96 : 22, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
			{
				GraphicsState gstate = g.Save();
				g.SetClip(path2, CombineMode.Intersect);
				g.FillRectangle(brush4, rect);
				g.Restore(gstate);
			}
			Rectangle r3 = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
			Color color3;
			Color color4;
			if (selected || accentBorder)
			{
				color3 = Color.FromArgb(light ? 240 : 225, Theme.Accent);
				color4 = Color.FromArgb(light ? 130 : 78, Theme.Accent);
			}
			else
			{
				int borderAlpha = light ? 232 : (hover ? 220 : 176);
				color3 = Color.FromArgb(borderAlpha, Theme.Border);
				color4 = Color.FromArgb(light ? 205 : 150, Theme.Border);
			}
			using (GraphicsPath path3 = Gfx.RoundRect(r3, radius))
			{
				using LinearGradientBrush brush5 = new LinearGradientBrush(new Rectangle(r3.X, r3.Y - 1, r3.Width + 1, r3.Height + 2), color3, color4, 55f);
				using Pen pen = new Pen(brush5, (selected || accentBorder) ? 1.5f : 1f);
				g.DrawPath(pen, path3);
			}
			if (r.Width > radius * 2 + 24)
			{
				Rectangle rect2 = new Rectangle(r.X + radius, r.Y + 1, r.Width - radius * 2, 2);
				Color color5 = Color.FromArgb(light ? 238 : 125, 255, 255, 255);
				Color color6 = Color.FromArgb(0, 255, 255, 255);
				using LinearGradientBrush linearGradientBrush = new LinearGradientBrush(new Rectangle(rect2.X - 1, rect2.Y, rect2.Width + 2, rect2.Height), color6, color6, 0f);
				ColorBlend colorBlend = new ColorBlend(3);
				colorBlend.Colors = new Color[3] { color6, color5, color6 };
				colorBlend.Positions = new float[3] { 0f, 0.5f, 1f };
				linearGradientBrush.InterpolationColors = colorBlend;
				g.FillRectangle(linearGradientBrush, rect2);
			}
		}
		g.SmoothingMode = smoothingMode;
	}

	public static void HoverRow(Graphics g, Rectangle r, int radius)
	{
		Color c = (Theme.Light ? Color.FromArgb(40, 30, 90, 200) : Color.FromArgb(44, 130, 180, 255));
		Gfx.FillRound(g, c, r, radius);
	}

	public static void Chip(Graphics g, Rectangle r, Color c)
	{
		int radius = r.Height / 2;
		using GraphicsPath path = Gfx.RoundRect(r, radius);
		using (SolidBrush brush = new SolidBrush(Color.FromArgb(Theme.Light ? 232 : 214, c)))
		{
			g.FillPath(brush, path);
		}
		using (LinearGradientBrush brush2 = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(72, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
		{
			g.FillPath(brush2, path);
		}
		using Pen pen = new Pen(Color.FromArgb(85, 255, 255, 255), 1f);
		g.DrawPath(pen, path);
	}

	public static void Orb(Graphics g, Rectangle r, Color baseCol, bool filled)
	{
		int radius = r.Width / 2;
		using GraphicsPath path = Gfx.RoundRect(r, radius);
		if (filled)
		{
			using LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Lighten(baseCol, 0.38f), baseCol, 100f);
			g.FillPath(brush, path);
		}
		else
		{
			Color color = (Theme.Light ? Color.FromArgb(200, 255, 255, 255) : Color.FromArgb(38, 255, 255, 255));
			Color color2 = (Theme.Light ? Color.FromArgb(140, 255, 255, 255) : Color.FromArgb(18, 255, 255, 255));
			using LinearGradientBrush brush2 = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), color, color2, 90f);
			g.FillPath(brush2, path);
		}
		int alpha;
		if (filled)
		{
			alpha = 120;
		}
		else
		{
			alpha = (Theme.Light ? 220 : 90);
		}
		using Pen pen = new Pen(Color.FromArgb(alpha, 255, 255, 255), 1f);
		g.DrawPath(pen, path);
	}

	public static void PillBar(Graphics g, Rectangle track, double frac, Color c1, Color c2, bool darkTrack)
	{
		if (track.Width <= 0 || track.Height <= 0)
		{
			return;
		}
		int radius = track.Height / 2;
		Color c3 = (Theme.Light ? Color.FromArgb(46, 30, 60, 110) : Color.FromArgb(34, 255, 255, 255));
		Gfx.FillRound(g, c3, track, radius);
		int num = (int)((double)track.Width * frac);
		if (num < track.Height && frac > 0.0)
		{
			num = track.Height;
		}
		if (num > track.Width)
		{
			num = track.Width;
		}
		if (num <= 0)
		{
			return;
		}
		Rectangle r = new Rectangle(track.X, track.Y, num, track.Height);
		using GraphicsPath path = Gfx.RoundRect(r, radius);
		using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), c1, c2, 0f))
		{
			g.FillPath(brush, path);
		}
		using LinearGradientBrush brush2 = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(80, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
		g.FillPath(brush2, path);
	}

	public static void CheckBox(Graphics g, Rectangle r, bool check, bool hover)
	{
		int radius = 6;
		if (check)
		{
			using (GraphicsPath path = Gfx.RoundRect(r, radius))
			{
				using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Lighten(Theme.Accent, 0.26f), Theme.Accent, 90f))
				{
					g.FillPath(brush, path);
				}
				using (LinearGradientBrush brush2 = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height / 2 + 1), Color.FromArgb(80, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
				{
					g.FillPath(brush2, path);
				}
				using Pen pen = new Pen(Color.FromArgb(110, 255, 255, 255), 1f);
				g.DrawPath(pen, path);
			}
			using Pen pen2 = new Pen(Color.White, 2.2f);
			pen2.StartCap = LineCap.Round;
			pen2.EndCap = LineCap.Round;
			pen2.LineJoin = LineJoin.Round;
			g.DrawLines(pen2, new Point[3]
			{
				new Point(r.X + 4, r.Y + 10),
				new Point(r.X + 8, r.Y + 14),
				new Point(r.X + 16, r.Y + 6)
			});
			return;
		}
		Color c = (Theme.Light ? Color.FromArgb(hover ? 225 : 170, 255, 255, 255) : Color.FromArgb(hover ? 48 : 26, 255, 255, 255));
		Gfx.FillRound(g, c, r, radius);
		Color c2 = (Theme.Light ? Color.FromArgb(hover ? 190 : 150, 90, 110, 150) : Color.FromArgb(hover ? 190 : 120, 255, 255, 255));
		Gfx.DrawRound(g, c2, r, radius, 1.5f);
	}

	public static void LogoMark(Graphics g, Rectangle r)
	{
		if (_logo == null)
		{
			try
			{
				using (var stream = typeof(Liquid).Assembly.GetManifestResourceStream("logo.png"))
				{
					if (stream != null)
					{
						using (Image source = Image.FromStream(stream))
						{
							_logo = new Bitmap(source);
						}
					}
				}
			}
			catch
			{
			}
		}
		using (GraphicsPath path = Gfx.RoundRect(r, 11))
		{
			if (_logo != null)
			{
				GraphicsState state = g.Save();
				g.SetClip(path);
				g.InterpolationMode = InterpolationMode.HighQualityBicubic;
				g.DrawImage(_logo, r, new Rectangle(0, 0, _logo.Width, _logo.Height), GraphicsUnit.Pixel);
				g.Restore(state);
			}
			else
			{
				using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(84, 214, 255), Color.FromArgb(118, 92, 255), 55f))
				{
					g.FillPath(brush, path);
				}
			}
			using Pen pen = new Pen(Color.FromArgb(170, 255, 255, 255), 1f);
			g.DrawPath(pen, path);
		}
		if (_logo == null)
		{
			using (Font font = Theme.F("Microsoft YaHei UI", 14.5f, FontStyle.Bold))
			using (SolidBrush brush = new SolidBrush(Color.White))
			using (StringFormat format = new StringFormat())
			{
				format.Alignment = StringAlignment.Center;
				format.LineAlignment = StringAlignment.Center;
				g.DrawString("溯", font, brush, new RectangleF(r.X, r.Y - 1, r.Width, r.Height), format);
			}
		}
	}

	public static Color ThumbColor(bool active)
	{
		if (!Theme.Light)
		{
			if (!active)
			{
				return Color.FromArgb(78, 225, 232, 250);
			}
			return Color.FromArgb(158, 235, 240, 255);
		}
		if (!active)
		{
			return Color.FromArgb(70, 40, 54, 86);
		}
		return Color.FromArgb(150, 40, 54, 86);
	}
}
