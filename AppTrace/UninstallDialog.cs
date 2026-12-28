using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AppTrace;

public class UninstallDialog : GlassForm
{
	public List<PathEntry> SelectedItems = new List<PathEntry>();

	public bool SafeDelete = true;

	public bool RestorePoint;

	private CheckList _list;

	private Label _summary;

	private List<PathEntry> _items;

	private GlassCheckBox _chkSafe;

	private GlassCheckBox _chkRestore;

	public UninstallDialog(string appName, List<PathEntry> items, string note)
	{
		_items = items;
		Text = "确认彻底卸载 — 溯净";
		ClientSize = new Size(780, 700);
		MinimumSize = new Size(660, 600);
		StartPosition = FormStartPosition.CenterParent;
		BackColor = Theme.Bg;
		ForeColor = Theme.Text;
		Font = Theme.F("Microsoft YaHei UI", 9.5f);
		ShowInTaskbar = false;
		MaximizeBox = false;
		MinimizeBox = false;
		Label value = new GlassLabel
		{
			Text = "请确认要处理「" + appName + "」的以下项目",
			Font = Theme.F("Microsoft YaHei UI", 13f, FontStyle.Bold),
			ForeColor = Theme.Text,
			AutoSize = true,
			Location = new Point(24, 18)
		};
		Label label = new GlassLabel();
		((GlassLabel)label).Wrap = true;
		label.Text = (string.IsNullOrEmpty(note) ? "列表可能包含程序文件、用户数据、缓存、快捷方式、注册表项、系统服务与计划任务。用户数据和存档可能包含个人内容，请逐项确认。" : (note + "\r\n用户数据和存档可能包含个人内容，请逐项确认。"));
		label.Font = Theme.F("Microsoft YaHei UI", 9f);
		label.ForeColor = Theme.SubText;
		label.AutoSize = false;
		label.Location = new Point(26, 56);
		label.Size = new Size(728, 40);
		label.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
		int num = 22;
		num = AddFilter(num, 100, "全选", 64, () =>
		{
			SetAll(v: true);
		});
		num = AddFilter(num, 100, "全不选", 80, () =>
		{
			SetAll(v: false);
		});
		num = AddFilter(num, 100, "仅清缓存 / 日志", 138, () =>
		{
			ApplyFilter(IsCacheLike);
		});
		num = AddFilter(num, 100, "保留用户数据", 128, () =>
		{
			ApplyFilter((PathEntry e) => !(e.Kind == "用户数据") || IsCacheLike(e));
		});
		_list = new CheckList();
		_list.Location = new Point(16, 142);
		_list.Size = new Size(748, ClientSize.Height - 142 - 156);
		_list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		_chkSafe = new GlassCheckBox();
		_chkSafe.Text = "安全删除：文件移入回收站，注册表先导出 .reg 备份到程序目录的「隔离区」";
		_chkSafe.Checked = true;
		_chkSafe.BackColor = Color.Transparent;
		_chkSafe.ForeColor = Theme.Text;
		_chkSafe.Font = Theme.F("Microsoft YaHei UI", 9f);
		_chkSafe.Location = new Point(16, ClientSize.Height - 144);
		_chkSafe.Size = new Size(748, 26);
		_chkSafe.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		_chkRestore = new GlassCheckBox();
		_chkRestore.Text = "删除前尝试创建系统还原点（需要管理员，可能耗时且受系统保护设置限制）";
		_chkRestore.Checked = false;
		_chkRestore.BackColor = Color.Transparent;
		_chkRestore.ForeColor = Theme.SubText;
		_chkRestore.Font = Theme.F("Microsoft YaHei UI", 9f);
		_chkRestore.Location = new Point(16, ClientSize.Height - 116);
		_chkRestore.Size = new Size(748, 26);
		_chkRestore.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
		_summary = new GlassLabel();
		_summary.AutoSize = false;
		_summary.ForeColor = Theme.SubText;
		_summary.Font = Theme.F("Microsoft YaHei UI", 9.5f);
		_summary.Location = new Point(26, ClientSize.Height - 64);
		_summary.Size = new Size(420, 24);
		_summary.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
		RButton rButton = new RButton
		{
			Text = "取消",
			Size = new Size(92, 40),
			Location = new Point(ClientSize.Width - 22 - 124 - 10 - 92, ClientSize.Height - 60),
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Right),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Theme.Border,
			DialogResult = DialogResult.Cancel
		};
		RButton rButton2 = new RButton();
		rButton2.Text = "确认删除";
		rButton2.Size = new Size(124, 40);
		rButton2.Location = new Point(ClientSize.Width - 22 - 124, ClientSize.Height - 60);
		rButton2.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
		rButton2.Fill = Theme.Danger;
		rButton2.FillHover = Theme.DangerHover;
		rButton2.TextCol = Color.White;
		rButton2.BorderCol = Color.Empty;
		rButton2.Click += (object param0, EventArgs param1) =>
		{
			SelectedItems = _list.GetCheckedItems();
			foreach (PathEntry parent in SelectedItems)
			{
				if (!parent.IsDir || parent.IsRegistry || parent.IsService || parent.IsTask) continue;
				for (int i = 0; i < _list.Items.Count && i < _list.Checked.Count; i++)
				{
					PathEntry child = _list.Items[i];
					if (!_list.Checked[i] && !child.IsRegistry && !child.IsService && !child.IsTask && Cleaner.IsInside(child.Path, parent.Path))
					{
						Ui.Info(this, "所选目录包含未选项目", parent.Path, "删除整个目录会同时删除其中未勾选的项目。请取消选择上级目录，或逐项确认后再继续。");
						return;
					}
				}
			}
			if (SelectedItems.Count == 0)
			{
				DialogResult = DialogResult.Cancel;
			}
			else
			{
				SafeDelete = _chkSafe.Checked;
				RestorePoint = _chkRestore.Checked;
				DialogResult = DialogResult.OK;
			}
		};
		_list.SelectionChanged += () =>
		{
			UpdateSummary();
		};
		Controls.Add(value);
		Controls.Add(label);
		Controls.Add(_list);
		Controls.Add(_chkSafe);
		Controls.Add(_chkRestore);
		Controls.Add(_summary);
		Controls.Add(rButton);
		Controls.Add(rButton2);
		CancelButton = rButton;
		AcceptButton = rButton2;
		_list.SetItems(items);
		for (int num2 = 0; num2 < _list.Items.Count && num2 < _list.Checked.Count; num2++)
		{
			PathEntry item = _list.Items[num2];
			_list.Checked[num2] = !item.Nested && !item.IsRegistry && !item.IsService && !item.IsTask
				&& (item.Kind == "快捷方式" || item.Kind == "缓存");
		}
		_list.Invalidate();
		UpdateSummary();
	}

	private int AddFilter(int x, int y, string text, int w, Action click)
	{
		RButton rButton = new RButton();
		rButton.Text = text;
		rButton.Size = new Size(w, 30);
		rButton.Location = new Point(x, y);
		rButton.Font = Theme.F("Microsoft YaHei UI", 8.75f, FontStyle.Bold);
		rButton.Fill = Theme.Surface2;
		rButton.FillHover = Theme.ButtonHover;
		rButton.TextCol = Theme.Text;
		rButton.ForeColor = Theme.Text;
		rButton.BorderCol = Theme.Border;
		rButton.Click += (object param0, EventArgs param1) =>
		{
			click();
		};
		Controls.Add(rButton);
		return x + w + 8;
	}

	private static bool IsCacheLike(PathEntry e)
	{
		if (e.IsRegistry || e.IsService || e.IsTask)
		{
			return false;
		}
		if (e.Kind == "缓存")
		{
			return true;
		}
		string text = ((e.Path ?? "") + " " + (e.Note ?? "")).ToLowerInvariant();
		if (text.IndexOf("cache") >= 0 || text.IndexOf("缓存") >= 0)
		{
			return true;
		}
		if (text.IndexOf("\\log") >= 0 || text.IndexOf("log.") >= 0 || text.IndexOf("crash") >= 0)
		{
			return true;
		}
		if (text.IndexOf("\\temp") >= 0 || text.IndexOf("\\tmp") >= 0 || text.IndexOf("临时") >= 0)
		{
			return true;
		}
		return false;
	}

	private void SetAll(bool v)
	{
		for (int i = 0; i < _list.Checked.Count; i++)
		{
			_list.Checked[i] = v;
		}
		_list.Invalidate();
		UpdateSummary();
	}

	private void ApplyFilter(Func<PathEntry, bool> pred)
	{
		for (int i = 0; i < _items.Count && i < _list.Checked.Count; i++)
		{
			_list.Checked[i] = pred(_items[i]);
		}
		_list.Invalidate();
		UpdateSummary();
	}

	private void UpdateSummary()
	{
		int checkedCount = _list.CheckedCount;
		int num = 0;
		int num2 = 0;
		List<PathEntry> checkedItems = _list.GetCheckedItems();
		foreach (PathEntry item in checkedItems)
		{
			if (item.IsRegistry && !item.IsService && !item.IsTask)
			{
				num++;
			}
			if (item.IsService || item.IsTask)
			{
				num2++;
			}
		}
		string text = "已选 " + checkedCount + " 项 · 预计释放 " + Gfx.FormatSize(_list.CheckedBytes);
		if (num > 0)
		{
			object obj = text;
			text = string.Concat(obj, " · 含 ", num, " 项注册表");
		}
		if (num2 > 0)
		{
			object obj2 = text;
			text = string.Concat(obj2, " · ", num2, " 项系统服务/任务");
		}
		_summary.Text = text;
	}
}
