using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AppTrace;

/// <summary>Borderless chrome for resizable tool dialogs.</summary>
public class BorderlessDialog : GlassForm
{
	private const int CaptionHeight = 44;
	private const int CaptionButtonWidth = 46;
	private const int ResizeGrip = 6;

	[DllImport("user32.dll")]
	private static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

	public BorderlessDialog()
	{
		FormBorderStyle = FormBorderStyle.None;
		MaximizeBox = false;
		MinimizeBox = false;
	}

	protected void AttachDialogChrome(Control title)
	{
		title.MouseDown += BeginCaptionDrag;
		WinCaptionButton close = new WinCaptionButton(WinCaptionButton.WinCaptionButtonKind.Close)
		{
			Size = new Size(CaptionButtonWidth, 34),
			Location = new Point(ClientSize.Width - CaptionButtonWidth, 0),
			Anchor = AnchorStyles.Top | AnchorStyles.Right,
			AccessibleName = "关闭窗口"
		};
		close.Click += delegate
		{
			DialogResult = DialogResult.Cancel;
			Close();
		};
		Controls.Add(close);
	}

	private void BeginCaptionDrag(object sender, MouseEventArgs e)
	{
		if (e.Button != MouseButtons.Left) return;
		ReleaseCapture();
		SendMessage(Handle, 0x00A1, (IntPtr)2, IntPtr.Zero);
	}

	protected override void WndProc(ref Message m)
	{
		base.WndProc(ref m);
		if (m.Msg != 0x0084 || m.Result != (IntPtr)1 || WindowState != FormWindowState.Normal) return;
		long position = m.LParam.ToInt64();
		Point p = PointToClient(new Point((short)(position & 0xffff), (short)((position >> 16) & 0xffff)));
		bool left = p.X < ResizeGrip;
		bool right = p.X >= ClientSize.Width - ResizeGrip;
		bool top = p.Y < ResizeGrip;
		bool bottom = p.Y >= ClientSize.Height - ResizeGrip;
		if (top && left) m.Result = (IntPtr)13;
		else if (top && right) m.Result = (IntPtr)14;
		else if (bottom && left) m.Result = (IntPtr)16;
		else if (bottom && right) m.Result = (IntPtr)17;
		else if (left) m.Result = (IntPtr)10;
		else if (right) m.Result = (IntPtr)11;
		else if (top) m.Result = (IntPtr)12;
		else if (bottom) m.Result = (IntPtr)15;
		else if (p.Y >= 0 && p.Y < CaptionHeight && p.X >= 0 && p.X < ClientSize.Width - CaptionButtonWidth)
			m.Result = (IntPtr)2;
	}
}