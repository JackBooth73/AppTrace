using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

/// <summary>隔离区管理页面：查看每次清理的记录与注册表备份，支持还原注册表、一键回滚与过期清理。</summary>
public class QuarantineView : Control, IWheelView
{
	private const int ListTop = 104;

	private const int RowH = 92;

	private readonly RButton _btnBack;

	private readonly RButton _btnRefresh;

	private readonly RButton _btnOpenDir;

	private readonly RButton _btnCleanOld;

	private readonly RButton _btnRestoreReg;

	private readonly RButton _btnUndo;

	private readonly Font _fTitle = Theme.F("Microsoft YaHei UI", 15f, FontStyle.Bold);

	private readonly Font _fSub = Theme.F("Microsoft YaHei UI", 9f);

	private readonly Font _fTime = Theme.F("Consolas", 9.5f, FontStyle.Bold);

	private readonly Font _fName = Theme.F("Microsoft YaHei UI", 9.5f, FontStyle.Bold);

	private readonly Font _fSmall = Theme.F("Microsoft YaHei UI", 8.25f);

	private readonly Font _fChip = Theme.F("Microsoft YaHei UI", 7.5f, FontStyle.Bold);

	private List<QuarantineEntry> _items = new List<QuarantineEntry>();

	private int _selected = -1;

	private int _hover = -1;

	private int _scroll;

	private bool _busy;

	private string _message = "";

	private Color _messageColor = Theme.SubText;

	public event Action BackRequested;

	public QuarantineView()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Theme.Bg;
		_btnBack = MakeButton("← 返回", 76);
		_btnRefresh = MakeButton("刷新", 64);
		_btnOpenDir = MakeButton("打开隔离区", 96);
		_btnCleanOld = MakeButton("清理 30 天前", 100);
		_btnRestoreReg = MakeButton("还原注册表", 96);
		_btnUndo = MakeButton("一键回滚此记录", 130);
		_btnUndo.Fill = Theme.Primary;
		_btnUndo.FillHover = Theme.PrimaryHover;
		_btnUndo.TextCol = Color.White;
		_btnUndo.ForeColor = Color.White;
		_btnBack.Click += delegate
		{
			BackRequested?.Invoke();
		};
		_btnRefresh.Click += delegate
		{
			LoadList();
		};
		_btnOpenDir.Click += delegate
		{
			try
			{
				string dir = QuarantineStore.BaseDir;
				if (!System.IO.Directory.Exists(dir))
				{
					System.IO.Directory.CreateDirectory(dir);
				}
				Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"")
				{
					UseShellExecute = true
				});
			}
			catch
			{
			}
		};
		_btnCleanOld.Click += delegate
		{
			int num = QuarantineStore.CleanupOld(30);
			_message = ((num > 0) ? ("已清理 " + num + " 个 30 天前的旧备份 / 记录") : "没有超过 30 天的旧备份需要清理");
			_messageColor = Theme.Green;
			LoadList();
		};
		_btnRestoreReg.Click += delegate
		{
			RestoreRegistry();
		};
		_btnUndo.Click += delegate
		{
			UndoEntry();
		};
		Controls.Add(_btnBack);
		Controls.Add(_btnRefresh);
		Controls.Add(_btnOpenDir);
		Controls.Add(_btnCleanOld);
		Controls.Add(_btnRestoreReg);
		Controls.Add(_btnUndo);
		LayoutControls();
		LoadList();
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
		foreach (RButton b in new RButton[6] { _btnUndo, _btnRestoreReg, _btnCleanOld, _btnOpenDir, _btnRefresh, _btnBack })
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
		int maxScroll = Math.Max(0, _items.Count - visible);
		_scroll = Math.Max(0, Math.Min(maxScroll, _scroll + (delta < 0 ? 2 : -2)));
		Invalidate();
	}

	private void LoadList()
	{
		_items = QuarantineStore.List();
		_selected = -1;
		_hover = -1;
		_scroll = 0;
		UpdateButtons();
		Invalidate();
	}

	private QuarantineEntry Selected
	{
		get
		{
			if (_selected < 0 || _selected >= _items.Count)
			{
				return null;
			}
			return _items[_selected];
		}
	}

	private void UpdateButtons()
	{
		QuarantineEntry quarantineEntry = Selected;
		_btnRestoreReg.Enabled = quarantineEntry != null && !_busy && quarantineEntry.RegDirName != "" && quarantineEntry.RegFileCount > 0;
		_btnUndo.Enabled = quarantineEntry != null && !_busy && ((quarantineEntry.RegDirName != "" && quarantineEntry.RegFileCount > 0) || quarantineEntry.Files.Count > 0);
		_btnRefresh.Enabled = !_busy;
		_btnCleanOld.Enabled = !_busy;
	}

	private void RestoreRegistry()
	{
		QuarantineEntry quarantineEntry = Selected;
		if (quarantineEntry == null || _busy)
		{
			return;
		}
		if (!ConfirmDialog.Ask(this, "还原注册表", "将从备份 " + quarantineEntry.RegDirName + " 导入 " + quarantineEntry.RegFileCount + " 个 .reg 文件，把注册表项恢复到删除前的状态。\n\n继续吗？", "还原注册表"))
		{
			return;
		}
		string summary = QuarantineStore.RestoreRegistry(quarantineEntry, out var ok, out var fail);
		_message = ((fail == 0) ? ("注册表已还原 " + ok + " 个") : ("注册表还原 " + ok + " 个，失败 " + fail + " 个"));
		_messageColor = ((fail == 0) ? Theme.Green : Theme.Orange);
		Ui.Info(FindForm(), "还原注册表", _message, summary);
		LoadList();
	}

	private void UndoEntry()
	{
		QuarantineEntry quarantineEntry = Selected;
		if (quarantineEntry == null || _busy)
		{
			return;
		}
		string text = "回滚「" + (quarantineEntry.AppName == "" ? quarantineEntry.Id : quarantineEntry.AppName) + "」这次清理：\n";
		if (quarantineEntry.RegDirName != "" && quarantineEntry.RegFileCount > 0)
		{
			text = text + "· 还原注册表备份 " + quarantineEntry.RegFileCount + " 个 .reg\n";
		}
		if (quarantineEntry.Files.Count > 0)
		{
			text = text + "· 从回收站恢复文件（最多 " + quarantineEntry.Files.Count + " 个）\n";
			text += "· 服务 / 计划任务无法自动恢复，需要重新安装软件\n";
		}
		text += "\n继续吗？";
		if (!ConfirmDialog.Ask(this, "一键回滚", text, "回滚"))
		{
			return;
		}
		_busy = true;
		UpdateButtons();
		try
		{
			string text2 = QuarantineStore.Undo(quarantineEntry, out var restoredFiles, out var totalFiles, out var okReg, out var failReg);
			_message = "回滚完成：注册表 " + okReg + " 成功 / " + failReg + " 失败 · 文件恢复 " + restoredFiles + " / " + totalFiles;
			_messageColor = Theme.Green;
			Ui.Info(FindForm(), "回滚结果", _message, text2 == "" ? "没有可恢复的内容" : text2);
		}
		catch (Exception ex)
		{
			_message = "回滚出错：" + ex.Message;
			_messageColor = Theme.Orange;
		}
		_busy = false;
		LoadList();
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
		for (int i = 0; i < _items.Count; i++)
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
		if (e.Button != MouseButtons.Left)
		{
			return;
		}
		for (int i = 0; i < _items.Count; i++)
		{
			if (RowRect(i).Contains(e.Location))
			{
				_selected = i;
				UpdateButtons();
				Invalidate();
				break;
			}
		}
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
		TextRenderer.DrawText(graphics, "隔离区 · 备份与回滚", _fTitle, new Rectangle(26, 12, num - 60, 30), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		long num2 = 0L;
		foreach (QuarantineEntry item in _items)
		{
			if (item.RegDirName != "")
			{
				num2 += QuarantineStore.DirSize(System.IO.Path.Combine(QuarantineStore.BaseDir, item.RegDirName));
			}
		}
		string text = $"隔离区位于 {QuarantineStore.BaseDir} · 共 {_items.Count} 条记录（约 {Gfx.FormatSize(num2)}）· 安全删除前会备份注册表并记录文件；超过 30 天的旧备份会在启动时自动清理";
		TextRenderer.DrawText(graphics, text, _fSub, new Rectangle(26, 42, num - 60, 22), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		int num3 = Math.Max(ListTop + 80, Height - 56);
		Rectangle listRect = new Rectangle(22, ListTop, Math.Max(100, Width - 44), num3 - ListTop);
		using (GraphicsPath listPath = Gfx.RoundRect(listRect, 16))
		using (SolidBrush listBrush = new SolidBrush(Theme.Light ? Color.FromArgb(58, 255, 255, 255) : Color.FromArgb(18, 7, 12, 24)))
		{
			graphics.FillPath(listBrush, listPath);
		}
		if (_items.Count == 0)
		{
			string text2 = "隔离区还是空的：使用「彻底卸载 / 强制删除」并勾选「安全删除」后，注册表备份与操作记录会出现在这里。";
			TextRenderer.DrawText(graphics, text2, _fName, listRect, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
		}
		else
		{
			GraphicsState gstate = graphics.Save();
			graphics.SetClip(new Rectangle(2, ListTop, num - 4, num3 - ListTop), CombineMode.Intersect);
			for (int i = 0; i < _items.Count; i++)
			{
				Rectangle r = RowRect(i);
				if (r.Bottom < ListTop || r.Top > num3)
				{
					continue;
				}
				QuarantineEntry quarantineEntry = _items[i];
				Liquid.Card(graphics, r, 14, i == _hover, i == _selected, i == _selected);
				TextRenderer.DrawText(graphics, quarantineEntry.Time.ToString("yyyy-MM-dd HH:mm:ss"), _fTime, new Rectangle(r.X + 18, r.Y + 10, 170, 22), Theme.AccentDim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
				string text3 = ((quarantineEntry.AppName == "") ? "未记录应用名" : quarantineEntry.AppName);
				TextRenderer.DrawText(graphics, text3, _fName, new Rectangle(r.X + 194, r.Y + 9, Math.Max(80, r.Width - 194 - 160), 24), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				string text4 = "回收站可恢复文件 " + quarantineEntry.Files.Count + " 个 · 注册表备份 " + quarantineEntry.RegFileCount + " 个 .reg";
				if (!quarantineEntry.HasRecord)
				{
					text4 = "旧版注册表备份（无操作记录）· " + quarantineEntry.RegFileCount + " 个 .reg";
				}
				if (quarantineEntry.RegDirName == "" && quarantineEntry.Files.Count > 0)
				{
					text4 = "回收站可恢复文件 " + quarantineEntry.Files.Count + " 个";
				}
				TextRenderer.DrawText(graphics, text4, _fSmall, new Rectangle(r.X + 18, r.Y + 36, Math.Max(100, r.Width - 36), 18), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
				string text5 = "";
				if (quarantineEntry.RegItems.Count > 0)
				{
					text5 = "涉及：" + string.Join("；", quarantineEntry.RegItems.ToArray());
				}
				else if (quarantineEntry.Files.Count > 0)
				{
					text5 = "文件：" + quarantineEntry.Files[0] + ((quarantineEntry.Files.Count > 1) ? " 等" : "");
				}
				if (text5 != "")
				{
					TextRenderer.DrawText(graphics, text5, _fSmall, new Rectangle(r.X + 18, r.Y + 56, Math.Max(100, r.Width - 36), 18), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
				}
				string text6 = (quarantineEntry.HasRecord ? "可回滚" : "可还原注册表");
				int num4 = Math.Max(54, TextRenderer.MeasureText(text6, _fChip, new Size(300, 40), TextFormatFlags.NoPadding).Width + 16);
				Rectangle rectangle = new Rectangle(r.Right - 16 - num4, r.Y + 10, num4, 22);
				Liquid.Chip(graphics, rectangle, Theme.Teal);
				TextRenderer.DrawText(graphics, text6, _fChip, rectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
			}
			graphics.Restore(gstate);
		}
		TextRenderer.DrawText(graphics, _message, _fSmall, new Rectangle(24, Height - 42, Math.Max(80, num - 24 - 610), 24), (_messageColor == Theme.Green) ? Theme.Green : Theme.Orange, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_fTitle.Dispose();
			_fSub.Dispose();
			_fTime.Dispose();
			_fName.Dispose();
			_fSmall.Dispose();
			_fChip.Dispose();
		}
		base.Dispose(disposing);
	}
}