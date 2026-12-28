using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AppTrace;

/// <summary>安装包仓库页面：列出下载 / 桌面 / 文档里的安装包，标注重复与已安装，可勾选移到回收站。</summary>
public class PackageRepoView : Control, IWheelView
{
	private const int ListTop = 104;

	private const int RowH = 66;

	private readonly RButton _btnBack;

	private readonly RButton _btnRefresh;

	private readonly RButton _btnOpen;

	private readonly RButton _btnDelete;

	private readonly Font _fTitle = Theme.F("Microsoft YaHei UI", 15f, FontStyle.Bold);

	private readonly Font _fSub = Theme.F("Microsoft YaHei UI", 9f);

	private readonly Font _fName = Theme.F("Microsoft YaHei UI", 9.5f, FontStyle.Bold);

	private readonly Font _fSmall = Theme.F("Microsoft YaHei UI", 8f);

	private readonly Font _fChip = Theme.F("Microsoft YaHei UI", 7.5f, FontStyle.Bold);

	private readonly Font _fSize = Theme.F("Consolas", 9.5f, FontStyle.Bold);

	private readonly Font _fMono = Theme.F("Consolas", 8f);

	private List<PackageItem> _all = new List<PackageItem>();

	private readonly List<bool> _checked = new List<bool>();

	private bool _loading = true;

	private bool _busy;

	private int _selected = -1;

	private int _hover = -1;

	private int _scroll;

	private string _message = "";

	private Color _messageColor = Theme.SubText;

	private string _progress = "";

	public event Action BackRequested;

	public PackageRepoView()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Theme.Bg;
		_btnBack = MakeButton("← 返回", 76);
		_btnRefresh = MakeButton("重新扫描", 84);
		_btnOpen = MakeButton("打开位置", 88);
		_btnDelete = MakeButton("删除所选（移入回收站）", 176);
		_btnDelete.Fill = Theme.Primary;
		_btnDelete.FillHover = Theme.PrimaryHover;
		_btnDelete.TextCol = Color.White;
		_btnDelete.ForeColor = Color.White;
		_btnBack.Click += delegate
		{
			BackRequested?.Invoke();
		};
		_btnRefresh.Click += delegate
		{
			Scan();
		};
		_btnOpen.Click += delegate
		{
			if (_selected >= 0 && _selected < _all.Count)
			{
				OpenLocation(_all[_selected].Path);
			}
		};
		_btnDelete.Click += delegate
		{
			DeleteChecked();
		};
		Controls.Add(_btnBack);
		Controls.Add(_btnRefresh);
		Controls.Add(_btnOpen);
		Controls.Add(_btnDelete);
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
		foreach (RButton b in new RButton[4] { _btnDelete, _btnOpen, _btnRefresh, _btnBack })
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
		int maxScroll = Math.Max(0, _all.Count - visible);
		_scroll = Math.Max(0, Math.Min(maxScroll, _scroll + (delta < 0 ? 3 : -3)));
		Invalidate();
	}

	private void Scan()
	{
		if (_busy)
		{
			return;
		}
		_loading = true;
		_busy = true;
		_progress = "正在扫描常见下载 / 桌面 / 文档目录…";
		_all = new List<PackageItem>();
		_checked.Clear();
		_selected = -1;
		_hover = -1;
		_scroll = 0;
		UpdateButtons();
		Invalidate();
		ThreadPool.QueueUserWorkItem(delegate
		{
			List<PackageItem> list = null;
			try
			{
				list = PackageRepo.Scan(delegate(string msg)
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
				list = new List<PackageItem>();
			}
			try
			{
				if (!IsDisposed && IsHandleCreated)
				{
					BeginInvoke((Action)(() =>
					{
						_all = list;
						_checked.Clear();
						for (int i = 0; i < _all.Count; i++)
						{
							_checked.Add(item: false);
						}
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

	private int CheckedCount()
	{
		int num = 0;
		foreach (bool flag in _checked)
		{
			if (flag)
			{
				num++;
			}
		}
		return num;
	}

	private long CheckedBytes()
	{
		long num = 0L;
		for (int i = 0; i < _all.Count && i < _checked.Count; i++)
		{
			if (_checked[i])
			{
				num += _all[i].Bytes;
			}
		}
		return num;
	}

	private void UpdateButtons()
	{
		_btnRefresh.Enabled = !_busy;
		_btnOpen.Enabled = _selected >= 0 && _selected < _all.Count && !_loading;
		int num = CheckedCount();
		_btnDelete.Enabled = num > 0 && !_busy && !_loading;
		_btnDelete.Text = ((num > 0) ? ("删除所选 " + num + " 项（" + Gfx.FormatSize(CheckedBytes()) + "）") : "删除所选（移入回收站）");
		LayoutControls();
	}

	private Rectangle RowRect(int i)
	{
		int num = Math.Max(200, Width - 12);
		return new Rectangle(16, ListTop + i * RowH - _scroll, num - 32, RowH - 6);
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		int num = -1;
		for (int i = 0; i < _all.Count; i++)
		{
			if (RowRect(i).Contains(e.Location))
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
		for (int i = 0; i < _all.Count; i++)
		{
			Rectangle r = RowRect(i);
			if (!r.Contains(e.Location))
			{
				continue;
			}
			if (e.X <= r.X + 48)
			{
				if (i < _checked.Count)
				{
					_checked[i] = !_checked[i];
				}
			}
			else
			{
				_selected = i;
			}
			UpdateButtons();
			Invalidate();
			break;
		}
	}

	protected override void OnMouseDoubleClick(MouseEventArgs e)
	{
		base.OnMouseDoubleClick(e);
		for (int i = 0; i < _all.Count; i++)
		{
			if (RowRect(i).Contains(e.Location) && e.X > RowRect(i).X + 48)
			{
				OpenLocation(_all[i].Path);
				break;
			}
		}
	}

	private void OpenLocation(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"")
				{
					UseShellExecute = true
				});
			}
		}
		catch
		{
		}
	}

	private async void DeleteChecked()
	{
		if (_busy)
		{
			return;
		}
		List<PackageItem> list = new List<PackageItem>();
		foreach (PackageItem item in _all)
		{
			int num = _all.IndexOf(item);
			if (num >= 0 && num < _checked.Count && _checked[num])
			{
				list.Add(item);
			}
		}
		if (list.Count == 0)
		{
			return;
		}
		long num2 = 0L;
		foreach (PackageItem item2 in list)
		{
			num2 += item2.Bytes;
		}
		if (!ConfirmDialog.Ask(this, "删除安装包", "将把选中的 " + list.Count + " 个安装包（共 " + Gfx.FormatSize(num2) + "）移入回收站。\n需要时可以从回收站还原。\n\n确定继续吗？", "移入回收站", danger: true))
		{
			return;
		}
		List<PathEntry> list2 = new List<PathEntry>();
		foreach (PackageItem item3 in list)
		{
			list2.Add(new PathEntry
			{
				Kind = "安装包",
				Path = item3.Path,
				Bytes = item3.Bytes,
				Deletable = true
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
			text2 = Path.Combine(Path.GetTempPath(), "apptrace_pkg_" + Guid.NewGuid().ToString("N") + ".txt");
			if (await System.Threading.Tasks.Task.Run(() => Cleaner.ApplyPlan(text, text2)) != 0)
				throw new InvalidOperationException("清理计划执行失败");
			List<string> list3 = new List<string>();
			if (File.Exists(text2))
			{
				list3.AddRange(File.ReadAllLines(text2, Encoding.UTF8));
			}
			else throw new InvalidOperationException("清理进程没有生成结果");
			Formatter.FormatResults(list3, out var okCount, out var failCount);
			_message = "已移入回收站 " + okCount + " 项，失败 " + failCount + " 项";
			_messageColor = ((failCount == 0) ? Theme.Green : Theme.Orange);
		}
		catch (Exception ex)
		{
			Ui.Info(FindForm(), "删除出错", ex.Message, "");
		}
		finally
		{
			ToolOperationGate.End();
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
		TextRenderer.DrawText(graphics, "安装包仓库", _fTitle, new Rectangle(26, 12, num - 60, 30), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		string text;
		if (_loading)
		{
			text = ((_progress != "") ? _progress : "正在扫描安装包…");
		}
		else
		{
			long num2 = 0L;
			int num3 = 0;
			int num4 = 0;
			int num5 = 0;
			foreach (PackageItem item in _all)
			{
				num2 += item.Bytes;
				if (item.DupCount > 1)
				{
					num4++;
				}
				if (item.Installed)
				{
					num3++;
				}
				num5++;
			}
			text = "在 " + string.Join("、", PackageRepo.Roots().ToArray()) + " 中找到 " + num5 + " 个安装包 · 合计 " + Gfx.FormatSize(num2) + " · 疑似已安装 " + num3 + " 个 · 重复安装包 " + num4 + " 个";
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
		else if (_all.Count == 0)
		{
			TextRenderer.DrawText(graphics, "没有在下载 / 桌面 / 文档目录里找到安装包（.exe / .msi / .msix）", _fName, listRect, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		}
		else
		{
			GraphicsState gstate = graphics.Save();
			graphics.SetClip(new Rectangle(2, ListTop, num - 4, listBottom - ListTop), CombineMode.Intersect);
			for (int i = 0; i < _all.Count; i++)
			{
				Rectangle r = RowRect(i);
				if (r.Bottom < ListTop || r.Top > listBottom)
				{
					continue;
				}
				PackageItem packageItem = _all[i];
				bool flag = i < _checked.Count && _checked[i];
				Liquid.Card(graphics, r, 14, i == _hover, i == _selected, i == _selected);
				Rectangle r2 = new Rectangle(r.X + 16, r.Y + (r.Height - 22) / 2, 22, 22);
				Liquid.CheckBox(graphics, r2, flag, i == _hover);
				int num6 = r.X + 54;
				int num7 = r.Right - 16 - 130;
				// 右侧徽章（从右往左：大小、重复/已安装）
				TextRenderer.DrawText(graphics, Gfx.FormatSize(packageItem.Bytes), _fSize, new Rectangle(num7, r.Y + 8, 130, 22), Theme.Text, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
				string text2 = packageItem.Modified.ToString("yyyy-MM-dd");
				TextRenderer.DrawText(graphics, text2, _fSmall, new Rectangle(num7, r.Y + 34, 130, 18), Theme.Muted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
				int num10 = num7 - 10;
				if (packageItem.DupCount > 1)
				{
					string text3 = "重复 ×" + packageItem.DupCount;
					int num11 = Math.Max(54, TextRenderer.MeasureText(text3, _fChip, new Size(300, 40), TextFormatFlags.NoPadding).Width + 16);
					Rectangle rectangle = new Rectangle(num10 - num11, r.Y + (r.Height - 22) / 2, num11, 22);
					Liquid.Chip(graphics, rectangle, Theme.Orange);
					TextRenderer.DrawText(graphics, text3, _fChip, rectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
					num10 = rectangle.X - 6;
				}
				if (packageItem.Installed)
				{
					int num12 = 54;
					Rectangle rectangle2 = new Rectangle(num10 - num12, r.Y + (r.Height - 22) / 2, num12, 22);
					Liquid.Chip(graphics, rectangle2, Theme.Green);
					TextRenderer.DrawText(graphics, "已安装", _fChip, rectangle2, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
					num10 = rectangle2.X - 6;
				}
				int num13 = Math.Max(80, num10 - num6 - 6);
				TextRenderer.DrawText(graphics, packageItem.Name, _fName, new Rectangle(num6, r.Y + 8, num13, 22), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				string text4 = packageItem.Product;
				if (packageItem.Version != "")
				{
					text4 = ((text4 != "") ? (text4 + " · ") : "") + "v" + packageItem.Version;
				}
				if (text4 == "")
				{
					text4 = packageItem.Path;
				}
				TextRenderer.DrawText(graphics, text4, _fMono, new Rectangle(num6, r.Y + 32, num13, 18), Theme.SubText, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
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
			_fSmall.Dispose();
			_fChip.Dispose();
			_fSize.Dispose();
			_fMono.Dispose();
		}
		base.Dispose(disposing);
	}
}
