using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AppTrace;

/// <summary>电脑体检 / 清理建议中心页面（工具箱）。</summary>
public class CheckupView : Control, IWheelView
{
	private const int ListTop = 104;

	private const int RowH = 92;

	private readonly RButton _btnBack;

	private readonly RButton _btnRescan;

	private readonly RButton _btnAll;

	private readonly RButton _btnClean;

	private readonly Font _fTitle = Theme.F("Microsoft YaHei UI", 15f, FontStyle.Bold);

	private readonly Font _fSub = Theme.F("Microsoft YaHei UI", 9f);

	private readonly Font _fName = Theme.F("Microsoft YaHei UI", 10.5f, FontStyle.Bold);

	private readonly Font _fDesc = Theme.F("Microsoft YaHei UI", 8.5f);

	private readonly Font _fSize = Theme.F("Consolas", 11f, FontStyle.Bold);

	private readonly Font _fSmall = Theme.F("Microsoft YaHei UI", 8f);

	private List<CheckupCategory> _cats = new List<CheckupCategory>();

	private bool _loading = true;

	private bool _busy;

	private string _progress = "";

	private string _message = "";

	private Color _messageColor = Theme.SubText;

	private int _hover = -1;

	private int _scroll;

	public event Action BackRequested;

	public CheckupView()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Theme.Bg;
		_btnBack = MakeButton("← 返回", 76);
		_btnRescan = MakeButton("重新扫描", 84);
		_btnAll = MakeButton("全不选", 72);
		_btnClean = MakeButton("清理所选（移入回收站）", 176);
		_btnClean.Fill = Theme.Primary;
		_btnClean.FillHover = Theme.PrimaryHover;
		_btnClean.TextCol = Color.White;
		_btnClean.ForeColor = Color.White;
		_btnBack.Click += delegate
		{
			BackRequested?.Invoke();
		};
		_btnRescan.Click += delegate
		{
			Scan();
		};
		_btnAll.Click += delegate
		{
			bool flag = false;
			foreach (CheckupCategory cat in _cats)
			{
				if (cat.Selected)
				{
					flag = true;
					break;
				}
			}
			foreach (CheckupCategory cat2 in _cats)
			{
				cat2.Selected = !flag;
			}
			UpdateButtons();
			Invalidate();
		};
		_btnClean.Click += delegate
		{
			CleanSelected();
		};
		Controls.Add(_btnBack);
		Controls.Add(_btnRescan);
		Controls.Add(_btnAll);
		Controls.Add(_btnClean);
		LayoutControls();
		Scan();
	}

	private RButton MakeButton(string text, int width)
	{
		return new RButton
		{
			Text = text,
			Size = new Size(width, 34),
			Font = Theme.F("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Color.Empty,
			ShowBorder = false
		};
	}

	private void LayoutControls()
	{
		if (_btnBack == null)
		{
			return;
		}
		int right = Width - 24;
		int y = Height - 46;
		foreach (RButton b in new RButton[4] { _btnClean, _btnAll, _btnRescan, _btnBack })
		{
			b.Location = new Point(right - b.Width, y);
			right = b.Left - 8;
		}
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		LayoutControls();
		Invalidate();
	}

	protected override void OnMouseWheel(MouseEventArgs e)
	{
		base.OnMouseWheel(e);
		DoWheel(e.Delta);
	}

	public void DoWheel(int delta)
	{
		int visible = Math.Max(1, (Height - 60 - ListTop) / RowH);
		int maxScroll = Math.Max(0, _cats.Count - visible);
		_scroll = Math.Max(0, Math.Min(maxScroll, _scroll + (delta < 0 ? 1 : -1)));
		Invalidate();
	}

	private CheckupCategory HitCategory(Point pt)
	{
		int num = Math.Max(200, Width - 12);
		for (int i = 0; i < _cats.Count; i++)
		{
			Rectangle rectangle = new Rectangle(16, ListTop + i * RowH - _scroll, num - 32, RowH - 6);
			if (rectangle.Contains(pt))
			{
				return _cats[i];
			}
		}
		return null;
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		int num = -1;
		int num2 = Math.Max(200, Width - 12);
		for (int i = 0; i < _cats.Count; i++)
		{
			Rectangle rectangle = new Rectangle(16, ListTop + i * RowH - _scroll, num2 - 32, RowH - 6);
			if (rectangle.Contains(e.Location))
			{
				num = i;
				break;
			}
		}
		if (num != _hover)
		{
			_hover = num;
			Invalidate();
		}
		Cursor = ((num >= 0) ? Cursors.Hand : Cursors.Default);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		_hover = -1;
		Invalidate();
		base.OnMouseLeave(e);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button != MouseButtons.Left || _loading || _busy)
		{
			return;
		}
		CheckupCategory checkupCategory = HitCategory(e.Location);
		if (checkupCategory != null)
		{
			checkupCategory.Selected = !checkupCategory.Selected;
			UpdateButtons();
			Invalidate();
		}
	}

	private void UpdateButtons()
	{
		bool flag = !_loading && !_busy && _cats.Count > 0;
		_btnAll.Enabled = flag;
		_btnRescan.Enabled = !_busy;
		long num = 0L;
		int num2 = 0;
		foreach (CheckupCategory cat in _cats)
		{
			if (cat.Selected)
			{
				num += cat.Bytes;
				num2 += cat.Items.Count;
			}
		}
		_btnClean.Enabled = flag && num2 > 0;
		_btnClean.Text = ((num2 > 0) ? ("清理所选（" + Gfx.FormatSize(num) + "）") : "清理所选（移入回收站）");
		bool flag2 = false;
		foreach (CheckupCategory cat2 in _cats)
		{
			if (cat2.Selected)
			{
				flag2 = true;
				break;
			}
		}
		_btnAll.Text = (flag2 ? "全不选" : "全选");
		LayoutControls();
	}

	private void Scan()
	{
		if (_busy)
		{
			return;
		}
		_loading = true;
		_busy = true;
		_progress = "正在准备扫描…";
		_cats = new List<CheckupCategory>();
		_scroll = 0;
		_hover = -1;
		UpdateButtons();
		Invalidate();
		ThreadPool.QueueUserWorkItem(delegate
		{
			List<CheckupCategory> list = null;
			try
			{
				list = CheckupScanner.Scan(delegate(string msg)
				{
					_progress = msg;
					try
					{
						if (!IsDisposed && IsHandleCreated)
						{
							BeginInvoke((Action)(() =>
							{
								if (_loading)
								{
									Invalidate();
								}
							}));
						}
					}
					catch
					{
					}
				});
			}
			catch
			{
			}
			if (list == null)
			{
				list = new List<CheckupCategory>();
			}
			try
			{
				if (!IsDisposed && IsHandleCreated)
				{
					BeginInvoke((Action)(() =>
					{
						_cats = list;
						_loading = false;
						_busy = false;
						UpdateButtons();
						Invalidate();
					}));
				}
			}
			catch
			{
			}
		});
	}

	private async void CleanSelected()
	{
		if (_busy)
		{
			return;
		}
		List<CheckupItem> list = new List<CheckupItem>();
		long num = 0L;
		foreach (CheckupCategory cat in _cats)
		{
			if (cat.Selected)
			{
				list.AddRange(cat.Items);
				num += cat.Bytes;
			}
		}
		if (list.Count == 0)
		{
			return;
		}
		if (!ConfirmDialog.Ask(this, "清理所选项目", "将把选中的 " + list.Count + " 项（约 " + Gfx.FormatSize(num) + "）移入回收站。\n如果文件正在使用中，可能会跳过或删除失败；系统更新缓存需要管理员权限。\n\n确定继续吗？", "移入回收站", danger: true))
		{
			return;
		}
		List<PathEntry> list2 = new List<PathEntry>();
		foreach (CheckupItem item in list)
		{
			list2.Add(new PathEntry
			{
				Kind = "体检清理",
				Path = item.Path,
				IsDir = item.IsDir,
				Deletable = true,
				Bytes = item.Bytes
			});
		}
		if (!ToolOperationGate.TryBegin()) return;
		_busy = true;
		UpdateButtons();
		string text = null;
		string text2 = null;
		try
		{
			text = Cleaner.WritePlan(list2, recycle: true);
			text2 = Path.Combine(Path.GetTempPath(), "apptrace_checkup_" + Guid.NewGuid().ToString("N") + ".txt");
			bool flag = false;
			if (Cleaner.NeedAdmin(list2))
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(Application.ExecutablePath, "--apply-plan \"" + text + "\" \"" + text2 + "\"");
				processStartInfo.UseShellExecute = true;
				processStartInfo.Verb = "runas";
				try
				{
					using Process process = Process.Start(processStartInfo);
					if (process == null) throw new InvalidOperationException("无法启动管理员清理进程");
					await System.Threading.Tasks.Task.Run(() => process.WaitForExit());
					if (process.ExitCode != 0) throw new InvalidOperationException("管理员清理未完成，代码 " + process.ExitCode);
					flag = true;
				}
				catch (Win32Exception)
				{
					Ui.Info(FindForm(), "需要管理员权限", "已取消管理员授权，未执行清理。", "清理 Windows 更新缓存等系统级目录需要管理员权限，可重新点击清理并在 UAC 窗口选择「是」。");
					return;
				}
			}
			else
			{
				if (await System.Threading.Tasks.Task.Run(() => Cleaner.ApplyPlan(text, text2)) != 0)
					throw new InvalidOperationException("清理计划执行失败");
				flag = true;
			}
			List<string> list3 = new List<string>();
			if (flag && File.Exists(text2))
			{
				list3.AddRange(File.ReadAllLines(text2, Encoding.UTF8));
			}
			else throw new InvalidOperationException("清理进程没有生成结果");
			Formatter.FormatResults(list3, out var okCount, out var failCount);
			long num2 = 0L;
			foreach (string item2 in list3)
			{
				string[] array = item2.Split('\t');
				if (array.Length >= 3 && array[0] == "OK")
				{
					foreach (CheckupItem item3 in list)
					{
						if (string.Equals(item3.Path, array[2], StringComparison.OrdinalIgnoreCase))
						{
							num2 += item3.Bytes;
							break;
						}
					}
				}
			}
			_message = "清理完成：成功 " + okCount + " 项（约 " + Gfx.FormatSize(num2) + "），失败或跳过 " + failCount + " 项";
			_messageColor = Theme.Green;
			Ui.Info(FindForm(), (failCount == 0) ? "清理完成" : "清理结束（部分跳过）", "成功 " + okCount + " 项 · 失败或跳过 " + failCount + " 项 · 约释放 " + Gfx.FormatSize(num2), (failCount > 0 ? "占用中的文件或需要权限的项目会被跳过；可以关闭相关程序后重新体检再清理。\n\n" : "") + "被清理的项目已移入回收站，需要时可在回收站还原。");
		}
		catch (Exception ex)
		{
			Ui.Info(FindForm(), "清理出错", ex.Message, "");
		}
		finally
		{
			ToolOperationGate.End();
			_busy = false;
			_loading = false;
			UpdateButtons();
			try
			{
				if (text != null)
				{
					File.Delete(text);
				}
			}
			catch
			{
			}
			try
			{
				if (text2 != null)
				{
					File.Delete(text2);
				}
			}
			catch
			{
			}
		}
		_busy = false;
		_loading = false;
		Scan();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Liquid.Fill(this, graphics);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		int num = Width;
		if (num < 160)
		{
			return;
		}
		TextRenderer.DrawText(graphics, "电脑体检 · 清理建议", _fTitle, new Rectangle(26, 12, num - 60, 30), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		long num2 = 0L;
		int num3 = 0;
		foreach (CheckupCategory cat in _cats)
		{
			num2 += cat.Bytes;
			num3 += cat.Items.Count;
		}
		string text;
		if (_loading)
		{
			text = ((_progress != "") ? _progress : "正在扫描…");
		}
		else
		{
			text = "共发现 " + num3 + " 项可清理内容，合计约 " + Gfx.FormatSize(num2) + " · 全部经回收站删除，可在回收站还原 · 点击行可勾选 / 取消";
		}
		TextRenderer.DrawText(graphics, text, _fSub, new Rectangle(26, 42, num - 60, 22), _loading ? Theme.Accent : Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		int listBottom = Math.Max(ListTop + 80, Height - 56);
		Rectangle listRect = new Rectangle(22, ListTop, Math.Max(100, Width - 44), listBottom - ListTop);
		using (GraphicsPath listPath = Gfx.RoundRect(listRect, 16))
		using (SolidBrush listBrush = new SolidBrush(Theme.Light ? Color.FromArgb(58, 255, 255, 255) : Color.FromArgb(18, 7, 12, 24)))
		{
			graphics.FillPath(listBrush, listPath);
		}
		if (_loading)
		{
			TextRenderer.DrawText(graphics, _progress, _fName, listRect, Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		}
		else if (_cats.Count == 0)
		{
			TextRenderer.DrawText(graphics, "太干净了：没有发现可清理的临时文件、缓存或旧安装包", _fName, listRect, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		}
		else
		{
			GraphicsState gstate = graphics.Save();
			graphics.SetClip(new Rectangle(2, ListTop, num - 4, listBottom - ListTop), CombineMode.Intersect);
			int num4 = Math.Max(200, Width - 12);
			for (int i = 0; i < _cats.Count; i++)
			{
				CheckupCategory checkupCategory = _cats[i];
				Rectangle r = new Rectangle(16, ListTop + i * RowH - _scroll, num4 - 32, RowH - 6);
				if (r.Bottom < ListTop || r.Top > listBottom)
				{
					continue;
				}
				Liquid.Card(graphics, r, 14, i == _hover, checkupCategory.Selected, checkupCategory.Selected);
				Rectangle r2 = new Rectangle(r.X + 18, r.Y + (r.Height - 22) / 2, 22, 22);
				Liquid.CheckBox(graphics, r2, checkupCategory.Selected, i == _hover);
				int num5 = r.X + 56;
				TextRenderer.DrawText(graphics, checkupCategory.Name, _fName, new Rectangle(num5, r.Y + 10, Math.Max(100, r.Width - 290), 24), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
				TextRenderer.DrawText(graphics, checkupCategory.Desc, _fDesc, new Rectangle(num5, r.Y + 35, Math.Max(100, r.Width - 290), 20), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
				string text2 = checkupCategory.Items.Count + " 项";
				if (checkupCategory.Items.Count > 0)
				{
					text2 += " · 最大：" + Path.GetFileName(checkupCategory.Items[0].Path) + "（" + Gfx.FormatSize(checkupCategory.Items[0].Bytes) + "）";
				}
				TextRenderer.DrawText(graphics, text2, _fSmall, new Rectangle(num5, r.Y + 56, Math.Max(100, r.Width - 220), 18), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
				TextRenderer.DrawText(graphics, Gfx.FormatSize(checkupCategory.Bytes), _fSize, new Rectangle(r.Right - 190, r.Y + 14, 174, 26), checkupCategory.Selected ? Theme.Accent : Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
				TextRenderer.DrawText(graphics, checkupCategory.Selected ? "将清理" : "未选择", _fSmall, new Rectangle(r.Right - 190, r.Y + 44, 174, 18), checkupCategory.Selected ? Theme.Green : Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			}
			graphics.Restore(gstate);
		}
		TextRenderer.DrawText(graphics, _message, _fSmall, new Rectangle(24, Height - 42, Math.Max(80, num - 24 - 470), 24), (_messageColor == Theme.Green) ? Theme.Green : Theme.Orange, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_fTitle.Dispose();
			_fSub.Dispose();
			_fName.Dispose();
			_fDesc.Dispose();
			_fSize.Dispose();
			_fSmall.Dispose();
		}
		base.Dispose(disposing);
	}
}
