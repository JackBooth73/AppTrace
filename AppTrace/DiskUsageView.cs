using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AppTrace;

public class DiskUsageView : Control
{
	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
	private sealed class RowHit
	{
		public Rectangle Bounds;

		public DiskUsageEntry Entry;

		public int Index;
	}

	private sealed class MapCell
	{
		public Rectangle R;

		public DiskUsageEntry Entry;
	}

	private const int ModeFilter = 0;

	private const int ModeTop = 1;

	private const int ModeOld = 2;

	private const int ModeType = 3;

	private const int ModeMap = 4;

	private const int RowHeight = 50;

	private const int ListTop = 164;

	private const int FilterAll = -1;

	private const int FilterRecommended = 0;

	private const int FilterOptional = 1;

	private const int FilterKeep = 2;

	private readonly GlassLabel _title;

	private readonly GlassLabel _path;

	private readonly GlassLabel _summary;

	private readonly GlassLabel _advice;

	private readonly GlassLabel _status;

	private readonly RButton _back;

	private readonly RButton _rootButton;

	private readonly RButton _rescan;

	private readonly RButton _open;

	private readonly RButton _cancel;

	private readonly RButton _fAll;

	private readonly RButton _fRec;

	private readonly RButton _fOpt;

	private readonly RButton _fKeep;

	private readonly RButton _mTop;

	private readonly RButton _mOld;

	private readonly RButton _mType;

	private readonly RButton _mMap;

	private readonly RButton _snap;

	private readonly RButton _grow;

	private readonly GlassInput _search;

	private readonly List<MapCell> _mapCells = new List<MapCell>();

	private int _mode;

	private int _mapHover = -1;

	private static readonly string[] TypeOrder = new string[12]
	{
		"视频", "音频", "图片", "压缩包 / 镜像", "程序与安装包", "程序组件 (DLL 等)", "文档",
		"代码与配置", "日志 / 临时 / 备份", "无扩展名", "其他", ""
	};

	private readonly List<DiskUsageEntry> _allItems = new List<DiskUsageEntry>();

	private readonly List<DiskUsageEntry> _items = new List<DiskUsageEntry>();

	private readonly List<RowHit> _hits = new List<RowHit>();

	private readonly Font _nameFont = Theme.F("Microsoft YaHei UI", 9.5f, FontStyle.Bold);

	private readonly Font _detailFont = Theme.F("Microsoft YaHei UI", 8f);

	private readonly Font _columnFont = Theme.F("Microsoft YaHei UI", 8.5f, FontStyle.Bold);

	private readonly Font _sizeFont = Theme.F("Consolas", 9.5f, FontStyle.Bold);

	private readonly Font _badgeFont = Theme.F("Microsoft YaHei UI", 7.5f, FontStyle.Bold);

	private readonly Timer _timer;

	private int _filter = FilterAll;

	private DiskUsageEntry _root;

	private DiskUsageEntry _current;

	private string _scanPath = "";

	private bool _loading;

	private int _scroll;

	private int _hover = -1;

	private int _angle;

	private TimeSpan _elapsed;

	public event Action<string> RescanRequested;

	public event Action<string> OpenRequested;

	public event Action CancelRequested;

	public DiskUsageView()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, value: true);
		BackColor = Theme.Bg;
		TabStop = true;
		_title = MakeLabel("磁盘容量分析", 16f, FontStyle.Bold, Theme.Text, 18);
		_path = MakeLabel("", 9f, FontStyle.Regular, Theme.SubText, 55);
		_summary = MakeLabel("拖入磁盘或文件夹开始只读容量分析", 9.5f, FontStyle.Regular, Theme.Text, 77);
		_advice = MakeLabel("", 9f, FontStyle.Bold, Theme.SubText, 103);
		_status = MakeLabel("单击文件夹进入 · 单击文件查看完整路径与删除建议 · 按文件逻辑大小统计", 8.5f, FontStyle.Regular, Theme.SubText, 0);
		Controls.Add(_title);
		Controls.Add(_path);
		Controls.Add(_summary);
		Controls.Add(_advice);
		Controls.Add(_status);

		_back = MakeButton("← 返回上一级", 116);
		_rootButton = MakeButton("根目录", 78);
		_rescan = MakeButton("重新扫描", 92);
		_open = MakeButton("打开位置", 92);
		_cancel = MakeButton("取消扫描", 92);
		Controls.Add(_back);
		Controls.Add(_rootButton);
		Controls.Add(_rescan);
		Controls.Add(_open);
		Controls.Add(_cancel);

		_fAll = MakeFilterButton("全部");
		_fRec = MakeFilterButton("建议删除");
		_fOpt = MakeFilterButton("可删除");
		_fKeep = MakeFilterButton("不建议删除");
		_fAll.Click += delegate
		{
			SetFilter(FilterAll);
		};
		_fRec.Click += delegate
		{
			SetFilter(FilterRecommended);
		};
		_fOpt.Click += delegate
		{
			SetFilter(FilterOptional);
		};
		_fKeep.Click += delegate
		{
			SetFilter(FilterKeep);
		};
		Controls.Add(_fAll);
		Controls.Add(_fRec);
		Controls.Add(_fOpt);
		Controls.Add(_fKeep);
		_mTop = MakeFilterButton("大文件 Top 20");
		_mOld = MakeFilterButton("最久未用");
		_mType = MakeFilterButton("按类型");
		_mMap = MakeFilterButton("树图");
		_mTop.Click += delegate
		{
			SetMode(ModeTop);
		};
		_mOld.Click += delegate
		{
			SetMode(ModeOld);
		};
		_mType.Click += delegate
		{
			SetMode(ModeType);
		};
		_mMap.Click += delegate
		{
			SetMode(ModeMap);
		};
		Controls.Add(_mTop);
		Controls.Add(_mOld);
		Controls.Add(_mType);
		Controls.Add(_mMap);
		_search = new GlassInput();
		_search.Height = 30;
		_search.Box.TextChanged += delegate
		{
			if (_mode != ModeMap)
			{
				_scroll = 0;
				_hover = -1;
				ApplyFilter();
			}
		};
		_search.Box.HandleCreated += delegate
		{
			try
			{
				SendMessage(_search.Box.Handle, 5377, IntPtr.Zero, "搜索当前列表的名称 / 扩展名…");
			}
			catch
			{
			}
		};
		Controls.Add(_search);
		_snap = MakeButton("记录快照", 88);
		_grow = MakeButton("增长对比", 88);
		_snap.Click += delegate
		{
			if (_current != null)
			{
				string text = SnapshotStore.Save(_current);
				_status.Text = ((text != "") ? ("已记录快照：" + _current.Path + "（" + Gfx.FormatSize(_current.Size) + "）· 点「增长对比」查看变化") : "记录快照失败：无法写入快照目录");
				_status.ForeColor = ((text != "") ? Theme.Green : Theme.Orange);
			}
		};
		_grow.Click += delegate
		{
			if (_current != null)
			{
				using SnapshotDialog snapshotDialog = new SnapshotDialog(_current.Path, _current);
				snapshotDialog.ShowDialog(FindForm());
			}
		};
		Controls.Add(_snap);
		Controls.Add(_grow);

		_back.Click += delegate
		{
			if (_current != null && _current.Parent != null)
			{
				Navigate(_current.Parent);
			}
		};
		_rootButton.Click += delegate
		{
			Navigate(_root);
		};
		_rescan.Click += delegate
		{
			string target = _root != null ? _root.Path : _scanPath;
			if (!string.IsNullOrEmpty(target))
			{
				RescanRequested?.Invoke(target);
			}
		};
		_open.Click += delegate
		{
			if (_current != null)
			{
				OpenRequested?.Invoke(_current.Path);
			}
		};
		_cancel.Click += delegate
		{
			CancelRequested?.Invoke();
		};

		_timer = new Timer();
		_timer.Interval = 45;
		_timer.Tick += delegate
		{
			if (_loading)
			{
				_angle = (_angle + 14) % 360;
				Invalidate();
			}
		};
		SetButtonVisibility();
	}

	private GlassLabel MakeLabel(string text, float size, FontStyle style, Color color, int y)
	{
		return new GlassLabel
		{
			Text = text,
			Font = Theme.F("Microsoft YaHei UI", size, style),
			ForeColor = color,
			AutoSize = false,
			Location = new Point(26, y),
			Size = new Size(600, 27)
		};
	}

	private RButton MakeButton(string text, int width)
	{
		return new RButton
		{
			Text = text,
			Size = new Size(width, 32),
			Font = Theme.F("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Color.Empty,
			ShowBorder = false
		};
	}

	private RButton MakeFilterButton(string text)
	{
		return new RButton
		{
			Text = text,
			Size = new Size(96, 28),
			Font = Theme.F("Microsoft YaHei UI", 8.25f, FontStyle.Bold),
			Fill = Theme.Surface2,
			FillHover = Theme.ButtonHover,
			TextCol = Theme.Text,
			ForeColor = Theme.Text,
			BorderCol = Color.Empty,
			ShowBorder = false,
			Radius = 14,
			Visible = false
		};
	}

	public void ShowLoading(string path)
	{
		_scanPath = path;
		_loading = true;
		_root = null;
		_current = null;
		_allItems.Clear();
		_items.Clear();
		_filter = FilterAll;
		_mode = ModeFilter;
		_mapHover = -1;
		_mapCells.Clear();
		if (_search != null && _search.Box.Text != "")
		{
			_search.Box.Text = "";
		}
		_scroll = 0;
		_title.Text = "正在扫描磁盘 / 文件夹";
		_path.Text = path;
		_summary.Text = "正在准备只读扫描…";
		_advice.Text = "";
		_status.Text = "扫描仅读取名称、大小与时间，不会修改或删除任何文件";
		_status.ForeColor = Theme.SubText;
		_timer.Start();
		SetButtonVisibility();
		Invalidate();
	}

	public void UpdateProgress(DiskScanProgress progress)
	{
		if (!_loading || progress == null)
		{
			return;
		}
		_path.Text = progress.CurrentPath;
		_summary.Text = $"已发现 {progress.Files:N0} 个文件 · {progress.Directories:N0} 个文件夹 · {Gfx.FormatSize(progress.Bytes)}";
		_status.Text = "正在读取目录结构，可随时取消；大磁盘首次扫描需要一些时间";
		Invalidate();
	}

	public void ShowResult(DiskUsageEntry root, TimeSpan elapsed)
	{
		_loading = false;
		_timer.Stop();
		_root = root;
		_scanPath = root.Path;
		_elapsed = elapsed;
		_current = root;
		_filter = FilterAll;
		_mode = ModeFilter;
		_title.Text = "磁盘容量分析";
		Navigate(root);
		SetButtonVisibility();
		Invalidate();
	}

	public void ShowError(string message, bool cancelled = false)
	{
		_loading = false;
		_timer.Stop();
		_root = null;
		_current = null;
		_allItems.Clear();
		_items.Clear();
		_title.Text = cancelled ? "扫描已取消" : "扫描失败";
		_path.Text = _scanPath;
		_summary.Text = message;
		_advice.Text = "";
		_status.Text = cancelled ? "已停止读取，未修改任何文件" : "可以检查路径权限后重新扫描";
		_status.ForeColor = cancelled ? Theme.SubText : Theme.Orange;
		SetButtonVisibility();
		Invalidate();
	}

	private void Navigate(DiskUsageEntry entry)
	{
		if (entry == null || !entry.IsDirectory)
		{
			return;
		}
		_current = entry;
		_allItems.Clear();
		_allItems.AddRange(entry.Children);
		_filter = FilterAll;
		_mode = ModeFilter;
		_mapHover = -1;
		_mapCells.Clear();
		_scroll = 0;
		_hover = -1;
		_path.Text = entry.Path;
		_title.Text = entry == _root ? "磁盘容量分析" : entry.Name;
		UpdateSummary();
		UpdateAdviceSummary();
		ApplyFilter();
		_status.Text = string.IsNullOrEmpty(entry.Note) ? "单击文件夹进入 · 单击文件查看完整路径与删除建议 · 颜色标签为删除建议（仅供参考）" : entry.Note;
		_status.ForeColor = string.IsNullOrEmpty(entry.Note) ? Theme.SubText : Theme.Orange;
		SetButtonVisibility();
		Invalidate();
	}

	private void UpdateAdviceSummary()
	{
		int recCount = 0;
		int optCount = 0;
		int keepCount = 0;
		long recBytes = 0L;
		long optBytes = 0L;
		long keepBytes = 0L;
		for (int i = 0; i < _allItems.Count; i++)
		{
			DiskUsageEntry diskUsageEntry = _allItems[i];
			switch (diskUsageEntry.Advice)
			{
			case AdviceLevel.Recommended:
				recCount++;
				recBytes += diskUsageEntry.Size;
				break;
			case AdviceLevel.Optional:
				optCount++;
				optBytes += diskUsageEntry.Size;
				break;
			default:
				keepCount++;
				keepBytes += diskUsageEntry.Size;
				break;
			}
		}
		_advice.Text = $"删除建议（本目录）：建议删除 {recCount} 项 ≈ {Gfx.FormatSize(recBytes)} · 可删除 {optCount} 项 ≈ {Gfx.FormatSize(optBytes)} · 不建议删除 {keepCount} 项（{Gfx.FormatSize(keepBytes)}）";
		_advice.ForeColor = (recCount > 0) ? Theme.Orange : Theme.SubText;
	}

	private void SetFilter(int filter)
	{
		_mode = ModeFilter;
		_filter = filter;
		_scroll = 0;
		_hover = -1;
		_mapHover = -1;
		ApplyFilter();
	}

	private void SetMode(int mode)
	{
		_mode = mode;
		_scroll = 0;
		_hover = -1;
		_mapHover = -1;
		ApplyFilter();
	}

	private static void CollectFiles(DiskUsageEntry root, List<DiskUsageEntry> acc)
	{
		if (root == null)
		{
			return;
		}
		Stack<DiskUsageEntry> stack = new Stack<DiskUsageEntry>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			DiskUsageEntry diskUsageEntry = stack.Pop();
			if (!diskUsageEntry.IsDirectory)
			{
				acc.Add(diskUsageEntry);
				continue;
			}
			for (int i = 0; i < diskUsageEntry.Children.Count; i++)
			{
				stack.Push(diskUsageEntry.Children[i]);
			}
		}
	}

	private static string CategoryOf(string fileName)
	{
		string text = Path.GetExtension(fileName ?? "").ToLowerInvariant();
		switch (text)
		{
		case ".mp4":
		case ".mkv":
		case ".avi":
		case ".mov":
		case ".wmv":
		case ".flv":
		case ".webm":
		case ".m4v":
		case ".rmvb":
		case ".mpg":
		case ".mpeg":
			return "视频";
		case ".mp3":
		case ".wav":
		case ".flac":
		case ".aac":
		case ".ogg":
		case ".wma":
		case ".m4a":
		case ".ape":
			return "音频";
		case ".jpg":
		case ".jpeg":
		case ".png":
		case ".gif":
		case ".bmp":
		case ".webp":
		case ".psd":
		case ".ico":
		case ".tif":
		case ".tiff":
		case ".heic":
		case ".svg":
		case ".raw":
			return "图片";
		case ".zip":
		case ".rar":
		case ".7z":
		case ".tar":
		case ".gz":
		case ".bz2":
		case ".xz":
		case ".iso":
		case ".cab":
			return "压缩包 / 镜像";
		case ".exe":
		case ".msi":
		case ".msix":
		case ".appx":
		case ".msixbundle":
			return "程序与安装包";
		case ".dll":
		case ".sys":
		case ".ocx":
		case ".so":
		case ".lib":
			return "程序组件 (DLL 等)";
		case ".doc":
		case ".docx":
		case ".xls":
		case ".xlsx":
		case ".ppt":
		case ".pptx":
		case ".pdf":
		case ".txt":
		case ".md":
		case ".rtf":
		case ".csv":
		case ".epub":
			return "文档";
		case ".cs":
		case ".js":
		case ".ts":
		case ".py":
		case ".java":
		case ".c":
		case ".cpp":
		case ".h":
		case ".json":
		case ".xml":
		case ".html":
		case ".css":
		case ".sql":
		case ".bat":
		case ".ps1":
		case ".sh":
		case ".yml":
		case ".yaml":
			return "代码与配置";
		case ".log":
		case ".tmp":
		case ".dmp":
		case ".bak":
		case ".old":
			return "日志 / 临时 / 备份";
		case "":
			return "无扩展名";
		default:
			return "其他";
		}
	}

	private void ApplyFilter()
	{
		_items.Clear();
		string q = ((_search != null) ? (_search.Box.Text ?? "") : "").Trim().ToLowerInvariant();
		if (_mode == ModeFilter)
		{
			for (int i = 0; i < _allItems.Count; i++)
			{
				DiskUsageEntry entry = _allItems[i];
				bool flag = _filter == FilterAll || (_filter == FilterRecommended && entry.Advice == AdviceLevel.Recommended) || (_filter == FilterOptional && entry.Advice == AdviceLevel.Optional) || (_filter == FilterKeep && entry.Advice == AdviceLevel.Keep);
				if (flag && (q == "" || (entry.Name ?? "").ToLowerInvariant().IndexOf(q) >= 0))
				{
					_items.Add(entry);
				}
			}
		}
		else if (_mode == ModeTop || _mode == ModeOld)
		{
			List<DiskUsageEntry> list = new List<DiskUsageEntry>();
			CollectFiles(_root, list);
			if (_mode == ModeTop)
			{
				list.Sort((DiskUsageEntry a, DiskUsageEntry b) => b.Size.CompareTo(a.Size));
			}
			else
			{
				list.Sort((DiskUsageEntry a, DiskUsageEntry b) => a.LastWriteTime.CompareTo(b.LastWriteTime));
			}
			int num = ((_mode == ModeTop) ? 20 : 30);
			for (int j = 0; j < list.Count && _items.Count < num; j++)
			{
				DiskUsageEntry diskUsageEntry = list[j];
				if (_mode == ModeOld && diskUsageEntry.LastWriteTime == DateTime.MinValue)
				{
					continue;
				}
				if (q != "" && (diskUsageEntry.Name ?? "").ToLowerInvariant().IndexOf(q) < 0)
				{
					continue;
				}
				_items.Add(diskUsageEntry);
			}
		}
		else if (_mode == ModeType)
		{
			List<DiskUsageEntry> list2 = new List<DiskUsageEntry>();
			CollectFiles(_root, list2);
			Dictionary<string, long> dictionary = new Dictionary<string, long>();
			Dictionary<string, int> dictionary2 = new Dictionary<string, int>();
			foreach (DiskUsageEntry item in list2)
			{
				string key = CategoryOf(item.Name);
				dictionary.TryGetValue(key, out var value);
				dictionary[key] = value + item.Size;
				dictionary2.TryGetValue(key, out var value2);
				dictionary2[key] = value2 + 1;
			}
			long num2 = Math.Max(1L, _root.Size);
			foreach (string text in TypeOrder)
			{
				if (text != "" && dictionary.TryGetValue(text, out var value3) && value3 > 0)
				{
					double num3 = Math.Min(100.0, (double)value3 / (double)num2 * 100.0);
					DiskUsageEntry diskUsageEntry2 = new DiskUsageEntry();
					diskUsageEntry2.Name = text;
					diskUsageEntry2.Path = "";
					diskUsageEntry2.Size = value3;
					diskUsageEntry2.IsDirectory = false;
					diskUsageEntry2.LastWriteTime = DateTime.MinValue;
					diskUsageEntry2.Note = dictionary2[text] + " 个文件 · 占总体积 " + num3.ToString("0.0") + "%";
					_items.Add(diskUsageEntry2);
				}
			}
			_items.Sort((DiskUsageEntry a, DiskUsageEntry b) => b.Size.CompareTo(a.Size));
		}
		_scroll = 0;
		_hover = -1;
		_mapHover = -1;
		UpdateFilterButtons();
		if (_mode == ModeFilter)
		{
			UpdateAdviceSummary();
		}
		else
		{
			UpdateModeAdvice();
		}
		Invalidate();
	}

	private void UpdateModeAdvice()
	{
		if (_loading)
		{
			return;
		}
		switch (_mode)
		{
		case ModeTop:
			_advice.Text = "大文件 Top 20（整个扫描目录 · 仅列文件）· 单击任意一行查看完整路径与删除建议";
			_advice.ForeColor = Theme.SubText;
			break;
		case ModeOld:
			_advice.Text = "最久未修改的 30 个文件（整个扫描目录 · 仅列文件）· 单击任意一行查看完整路径与删除建议";
			_advice.ForeColor = Theme.SubText;
			break;
		case ModeType:
			_advice.Text = "按文件类型统计（整个扫描目录）· 共 " + _items.Count + " 类 · 单击某一行查看说明，点「全部」返回目录浏览";
			_advice.ForeColor = Theme.SubText;
			break;
		case ModeMap:
			_advice.Text = "树图：方块面积 = 占用大小，颜色 = 删除建议（橙=建议删除 · 蓝=可删除 · 灰=不建议删除）· 单击方块进入文件夹";
			_advice.ForeColor = Theme.SubText;
			break;
		}
	}

	private void UpdateFilterButtons()
	{
		int recCount = 0;
		int optCount = 0;
		int keepCount = 0;
		for (int i = 0; i < _allItems.Count; i++)
		{
			switch (_allItems[i].Advice)
			{
			case AdviceLevel.Recommended:
				recCount++;
				break;
			case AdviceLevel.Optional:
				optCount++;
				break;
			default:
				keepCount++;
				break;
			}
		}
		StyleFilterButton(_fAll, "全部 " + _allItems.Count, _mode == ModeFilter && _filter == FilterAll, Theme.Accent);
		StyleFilterButton(_fRec, "建议删除 " + recCount, _mode == ModeFilter && _filter == FilterRecommended, DeletionAdvisor.ColorOf(AdviceLevel.Recommended));
		StyleFilterButton(_fOpt, "可删除 " + optCount, _mode == ModeFilter && _filter == FilterOptional, DeletionAdvisor.ColorOf(AdviceLevel.Optional));
		StyleFilterButton(_fKeep, "不建议删除 " + keepCount, _mode == ModeFilter && _filter == FilterKeep, Color.FromArgb(98, 108, 134));
		StyleFilterButton(_mTop, "大文件 Top 20", _mode == ModeTop, Theme.Purple);
		StyleFilterButton(_mOld, "最久未用 30", _mode == ModeOld, Theme.Teal);
		StyleFilterButton(_mType, "按类型统计", _mode == ModeType, Theme.Orange);
		StyleFilterButton(_mMap, "树图", _mode == ModeMap, Theme.Pink);
		LayoutControls();
	}

	private static void StyleFilterButton(RButton button, string text, bool active, Color color)
	{
		button.Text = text;
		int width = Math.Max(64, TextRenderer.MeasureText(text, button.Font, new Size(400, 40), TextFormatFlags.NoPadding).Width + 24);
		button.Size = new Size(width, 28);
		if (active)
		{
			button.Fill = Liquid.Mix(color, Color.Black, 0.40f);
			button.FillHover = Liquid.Mix(color, Color.Black, 0.47f);
			button.TextCol = Color.White;
			button.ForeColor = Color.White;
		}
		else
		{
			button.Fill = Theme.Surface2;
			button.FillHover = Theme.ButtonHover;
			button.TextCol = Theme.Text;
			button.ForeColor = Theme.Text;
		}
		button.Invalidate();
	}

	private void UpdateSummary()
	{
		if (_root == null)
		{
			return;
		}
		string text = $"{Gfx.FormatSize(_root.Size)} · {_root.FileCount:N0} 个文件 · {_root.DirectoryCount:N0} 个文件夹 · {_elapsed.TotalSeconds:0.0} 秒";
		if (_root.ErrorCount > 0)
		{
			text += $" · {_root.ErrorCount} 项无法读取";
		}
		try
		{
			DriveInfo drive = new DriveInfo(_root.Path);
			if (drive.IsReady && string.Equals(_root.Path.TrimEnd('\\'), drive.Name.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
			{
				text += $" | 磁盘总容量 {Gfx.FormatSize(drive.TotalSize)} · 可用 {Gfx.FormatSize(drive.AvailableFreeSpace)}";
			}
		}
		catch
		{
		}
		_summary.Text = text;
	}

	private void SetButtonVisibility()
	{
		bool hasResult = !_loading && _root != null && _current != null;
		_cancel.Visible = _loading;
		_back.Visible = hasResult && _current != _root;
		_rootButton.Visible = hasResult && _current != _root;
		_rescan.Visible = !_loading && !string.IsNullOrEmpty(_scanPath);
		_open.Visible = hasResult;
		_fAll.Visible = hasResult;
		_fRec.Visible = hasResult;
		_fOpt.Visible = hasResult;
		_fKeep.Visible = hasResult;
		_mTop.Visible = hasResult;
		_mOld.Visible = hasResult;
		_mType.Visible = hasResult;
		_mMap.Visible = hasResult;
		_search.Visible = hasResult;
		_snap.Visible = hasResult;
		_grow.Visible = hasResult;
		if (IsHandleCreated)
		{
			BeginInvoke((Action)LayoutControls);
		}
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		LayoutControls();
		Invalidate();
	}

	private void LayoutControls()
	{
		if (_title == null)
		{
			return;
		}
		int right = Width - 24;
		PlaceButton(_cancel, ref right);
		PlaceButton(_open, ref right);
		PlaceButton(_grow, ref right);
		PlaceButton(_snap, ref right);
		PlaceButton(_rescan, ref right);
		PlaceButton(_rootButton, ref right);
		PlaceButton(_back, ref right);
		_title.Width = Math.Max(160, right - _title.Left - 12);
		_path.Width = Math.Max(200, Width - 52);
		_summary.Width = Math.Max(200, Width - 52);
		_advice.Width = Math.Max(200, Width - 52);
		_advice.Height = 22;
		int fx = 26;
		int fy = 128;
		PlaceFilter(_fAll, ref fx, fy);
		PlaceFilter(_fRec, ref fx, fy);
		PlaceFilter(_fOpt, ref fx, fy);
		PlaceFilter(_fKeep, ref fx, fy);
		PlaceFilter(_mTop, ref fx, fy);
		PlaceFilter(_mOld, ref fx, fy);
		PlaceFilter(_mType, ref fx, fy);
		PlaceFilter(_mMap, ref fx, fy);
		_search.Location = new Point(Math.Max(360, Width - 24 - 220), 127);
		_search.Size = new Size(220, 30);
		_status.Location = new Point(26, Math.Max(190, Height - 34));
		_status.Width = Math.Max(200, Width - 52);
		_status.Height = 22;
	}

	private static void PlaceFilter(RButton button, ref int x, int y)
	{
		if (button.Visible)
		{
			button.Location = new Point(x, y);
			x += button.Width + 8;
		}
	}

	private static void PlaceButton(RButton button, ref int right)
	{
		if (!button.Visible)
		{
			return;
		}
		button.Location = new Point(right - button.Width, 18);
		right = button.Left - 8;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Liquid.Fill(this, graphics);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		_hits.Clear();
		int listTop = ListTop;
		int listBottom = Math.Max(listTop + 80, Height - 48);
		Rectangle listRect = new Rectangle(22, listTop, Math.Max(100, Width - 44), listBottom - listTop);
		using (GraphicsPath listPath = Gfx.RoundRect(listRect, 16))
		using (SolidBrush listBrush = new SolidBrush(Theme.Light ? Color.FromArgb(58, 255, 255, 255) : Color.FromArgb(18, 7, 12, 24)))
		{
			graphics.FillPath(listBrush, listPath);
		}
		if (_loading)
		{
			DrawLoading(graphics, listRect);
			return;
		}
		if (_root == null || _current == null)
		{
			TextRenderer.DrawText(graphics, _summary.Text, _nameFont, listRect, Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
			return;
		}
		if (_mode == ModeMap)
		{
			DrawTreemap(graphics, listRect);
			return;
		}

		int rowTop = listTop + 38;
		int rowWidth = Width - 64;
		int adviceWidth = 92;
		int modifiedWidth = 138;
		int sizeWidth = 112;
		int percentWidth = 150;
		int nameX = 82;
		int nameWidth = Math.Max(150, rowWidth - 52 - adviceWidth - modifiedWidth - sizeWidth - percentWidth - 42);
		int adviceX = nameX + nameWidth + 8;
		int modifiedX = adviceX + adviceWidth + 4;
		int sizeX = modifiedX + modifiedWidth + 8;
		int percentX = sizeX + sizeWidth + 8;
		TextRenderer.DrawText(graphics, "名称", _columnFont, new Rectangle(42, listTop + 8, Math.Max(100, nameWidth + 40), 24), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
		TextRenderer.DrawText(graphics, (_mode == ModeType) ? "占总体积" : "删除建议", _columnFont, new Rectangle(adviceX, listTop + 8, adviceWidth, 24), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
		TextRenderer.DrawText(graphics, "修改时间", _columnFont, new Rectangle(modifiedX, listTop + 8, modifiedWidth, 24), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
		TextRenderer.DrawText(graphics, "大小", _columnFont, new Rectangle(sizeX, listTop + 8, sizeWidth, 24), Theme.SubText, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
		TextRenderer.DrawText(graphics, "当前目录占比", _columnFont, new Rectangle(percentX, listTop + 8, percentWidth, 24), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

		int visibleRows = Math.Max(1, (listBottom - rowTop) / RowHeight);
		int maxScroll = Math.Max(0, _items.Count - visibleRows);
		_scroll = Math.Max(0, Math.Min(_scroll, maxScroll));
		if (_items.Count == 0)
		{
			string emptyText = (_allItems.Count == 0) ? "此文件夹没有可显示的项目" : "当前筛选条件下没有项目，点击「全部」查看本目录所有内容";
			TextRenderer.DrawText(graphics, emptyText, _nameFont, listRect, Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			return;
		}
		GraphicsState clipState = graphics.Save();
		graphics.SetClip(new Rectangle(22, rowTop - 2, Width - 44, listBottom - rowTop));
		for (int row = 0; row < visibleRows; row++)
		{
			int index = _scroll + row;
			if (index >= _items.Count)
			{
				break;
			}
			DiskUsageEntry entry = _items[index];
			Rectangle rowRect = new Rectangle(32, rowTop + row * RowHeight, rowWidth, RowHeight - 4);
			_hits.Add(new RowHit
			{
				Bounds = rowRect,
				Entry = entry,
				Index = index
			});
			if (index == _hover)
			{
				using GraphicsPath hoverPath = Gfx.RoundRect(rowRect, 10);
				using SolidBrush hoverBrush = new SolidBrush(Theme.Light ? Color.FromArgb(88, 255, 255, 255) : Color.FromArgb(30, 255, 255, 255));
				graphics.FillPath(hoverBrush, hoverPath);
			}
			DrawEntryIcon(graphics, entry, new Rectangle(rowRect.X + 10, rowRect.Y + 12, 28, 22));
			string details;
			if (_mode == ModeType)
			{
				details = "";
			}
			else
			{
				details = entry.IsDirectory ? $"{entry.FileCount:N0} 文件 · {entry.DirectoryCount:N0} 文件夹" : ((!string.IsNullOrEmpty(Path.GetExtension(entry.Name)) ? Path.GetExtension(entry.Name).TrimStart('.').ToUpperInvariant() + " · " : "") + "文件");
			}
			if (!string.IsNullOrEmpty(entry.Note))
			{
				details += " · " + entry.Note;
			}
			if (!string.IsNullOrEmpty(entry.AdviceReason))
			{
				details += " · " + entry.AdviceReason;
			}
			TextRenderer.DrawText(graphics, entry.Name, _nameFont, new Rectangle(nameX, rowRect.Y + 5, nameWidth, 22), entry.ErrorCount > 0 ? Theme.Orange : Theme.Text, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			TextRenderer.DrawText(graphics, details, _detailFont, new Rectangle(nameX, rowRect.Y + 26, nameWidth, 17), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			if (_mode != ModeType)
			{
				DrawAdviceBadge(graphics, new Rectangle(adviceX, rowRect.Y + 13, adviceWidth, 24), entry.Advice);
			}
			else
			{
				double typePct = ((_current != null && _current.Size > 0) ? ((double)entry.Size / (double)_current.Size * 100.0) : 0.0);
				TextRenderer.DrawText(graphics, typePct.ToString("0.0") + "%", _detailFont, new Rectangle(adviceX, rowRect.Y + 13, adviceWidth, 24), Theme.Accent, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			}
			string modified = entry.LastWriteTime == DateTime.MinValue ? "—" : entry.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
			TextRenderer.DrawText(graphics, modified, _detailFont, new Rectangle(modifiedX, rowRect.Y + 4, modifiedWidth, 38), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
			TextRenderer.DrawText(graphics, Gfx.FormatSize(entry.Size), _sizeFont, new Rectangle(sizeX, rowRect.Y + 4, sizeWidth, 38), Theme.Text, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
			double fraction = _current.Size > 0 ? Math.Min(1.0, (double)entry.Size / _current.Size) : 0.0;
			Rectangle bar = new Rectangle(percentX, rowRect.Y + 19, 92, 8);
			using GraphicsPath barPath = Gfx.RoundRect(bar, 4);
			using SolidBrush barBackground = new SolidBrush(Theme.Light ? Color.FromArgb(42, 30, 60, 110) : Color.FromArgb(42, 255, 255, 255));
			graphics.FillPath(barBackground, barPath);
			if (fraction > 0.0)
			{
				Rectangle fill = new Rectangle(bar.X, bar.Y, Math.Max(4, (int)Math.Round(bar.Width * fraction)), bar.Height);
				using GraphicsPath fillPath = Gfx.RoundRect(fill, 4);
				using SolidBrush fillBrush = new SolidBrush(entry.IsDirectory ? Theme.Accent : Theme.Teal);
				graphics.FillPath(fillBrush, fillPath);
			}
			TextRenderer.DrawText(graphics, (fraction * 100.0).ToString(fraction >= 0.1 ? "0.0" : "0.00") + "%", _detailFont, new Rectangle(percentX + 98, rowRect.Y + 4, 50, 38), Theme.SubText, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
		}
		graphics.Restore(clipState);
	}

	private void DrawTreemap(Graphics graphics, Rectangle listRect)
	{
		_mapCells.Clear();
		string text = "树图 · " + (_current != null ? _current.Name : "") + "  ·  面积 = 占用大小，颜色 = 删除建议 · 单击文件夹可进入下一层";
		TextRenderer.DrawText(graphics, text, _columnFont, new Rectangle(listRect.X + 14, listRect.Y + 7, listRect.Width - 28, 22), Theme.SubText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		Rectangle area = new Rectangle(listRect.X + 10, listRect.Y + 34, listRect.Width - 20, listRect.Height - 44);
		if (area.Width < 20 || area.Height < 20)
		{
			return;
		}
		List<DiskUsageEntry> list = new List<DiskUsageEntry>();
		long num = 0L;
		foreach (DiskUsageEntry allItem in _allItems)
		{
			if (allItem.Size > 0)
			{
				list.Add(allItem);
				num += allItem.Size;
			}
		}
		if (list.Count == 0 || num <= 0)
		{
			TextRenderer.DrawText(graphics, "此文件夹没有可显示的占用数据", _nameFont, listRect, Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			return;
		}
		if (list.Count > 48)
		{
			list = list.GetRange(0, 48);
			num = 0L;
			foreach (DiskUsageEntry item in list)
			{
				num += item.Size;
			}
		}
		LayoutTreemap(list, 0, list.Count, num, new RectangleF(area.X, area.Y, area.Width, area.Height));
		GraphicsState gstate = graphics.Save();
		graphics.SetClip(area, CombineMode.Intersect);
		for (int i = 0; i < _mapCells.Count; i++)
		{
			MapCell mapCell = _mapCells[i];
			Color color;
			switch (mapCell.Entry.Advice)
			{
			case AdviceLevel.Recommended:
				color = DeletionAdvisor.ColorOf(AdviceLevel.Recommended);
				break;
			case AdviceLevel.Optional:
				color = Theme.Accent;
				break;
			default:
				color = Theme.ChipGray;
				break;
			}
			bool flag = i == _mapHover;
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(flag ? 238 : 186, color)))
			{
				graphics.FillRectangle(brush, mapCell.R);
			}
			using (Pen pen = new Pen(flag ? Color.White : Color.FromArgb(90, 0, 0, 0), flag ? 2f : 1f))
			{
				graphics.DrawRectangle(pen, mapCell.R.X, mapCell.R.Y, mapCell.R.Width - 1, mapCell.R.Height - 1);
			}
			string text2 = mapCell.Entry.Name;
			if (mapCell.R.Width > 64 && mapCell.R.Height > 22)
			{
				TextRenderer.DrawText(graphics, text2, _detailFont, new Rectangle(mapCell.R.X + 5, mapCell.R.Y + 3, mapCell.R.Width - 10, 18), Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
			}
			if (mapCell.R.Width > 86 && mapCell.R.Height > 44)
			{
				TextRenderer.DrawText(graphics, Gfx.FormatSize(mapCell.Entry.Size), _detailFont, new Rectangle(mapCell.R.X + 5, mapCell.R.Y + 21, mapCell.R.Width - 10, 16), Color.FromArgb(235, 255, 255, 255), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			}
		}
		graphics.Restore(gstate);
	}

	private void LayoutTreemap(List<DiskUsageEntry> items, int i, int j, long total, RectangleF r)
	{
		if (i >= j || total <= 0 || r.Width < 1f || r.Height < 1f)
		{
			return;
		}
		if (j - i == 1)
		{
			Rectangle rect = Rectangle.Round(r);
			if (rect.Width >= 2 && rect.Height >= 2)
			{
				_mapCells.Add(new MapCell
				{
					R = rect,
					Entry = items[i]
				});
			}
			return;
		}
		long num = total / 2;
		long num2 = 0L;
		int num3 = i;
		while (num3 < j - 1 && num2 + items[num3].Size > 0 && num2 + items[num3].Size <= num)
		{
			num2 += items[num3].Size;
			num3++;
		}
		if (num3 <= i)
		{
			num3 = i + 1;
		}
		if (num3 >= j)
		{
			num3 = j - 1;
		}
		long num4 = 0L;
		for (int k = i; k < num3; k++)
		{
			num4 += items[k].Size;
		}
		if (num4 <= 0)
		{
			num4 = 1L;
		}
		long num5 = total - num4;
		if (num5 < 0)
		{
			num5 = 0L;
		}
		float num6 = (float)((double)num4 / (double)total);
		if (num6 <= 0.001f)
		{
			num6 = 0.001f;
		}
		if (num6 >= 0.999f)
		{
			num6 = 0.999f;
		}
		if (r.Width >= r.Height)
		{
			float width = r.Width * num6;
			LayoutTreemap(items, i, num3, num4, new RectangleF(r.X, r.Y, width, r.Height));
			LayoutTreemap(items, num3, j, num5, new RectangleF(r.X + width, r.Y, r.Width - width, r.Height));
		}
		else
		{
			float height = r.Height * num6;
			LayoutTreemap(items, i, num3, num4, new RectangleF(r.X, r.Y, r.Width, height));
			LayoutTreemap(items, num3, j, num5, new RectangleF(r.X, r.Y + height, r.Width, r.Height - height));
		}
	}

	private void DrawAdviceBadge(Graphics graphics, Rectangle bounds, AdviceLevel level)
	{
		string label = DeletionAdvisor.Label(level);
		Color color = DeletionAdvisor.ColorOf(level);
		int width = Math.Min(bounds.Width, TextRenderer.MeasureText(label, _badgeFont, new Size(300, 40), TextFormatFlags.NoPadding).Width + 16);
		Rectangle rectangle = new Rectangle(bounds.X, bounds.Y, Math.Max(56, width), bounds.Height);
		using GraphicsPath path = Gfx.RoundRect(rectangle, rectangle.Height / 2);
		using SolidBrush brush = new SolidBrush(Color.FromArgb(225, color));
		graphics.FillPath(brush, path);
		TextRenderer.DrawText(graphics, label, _badgeFont, rectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
	}

	private void DrawLoading(Graphics graphics, Rectangle bounds)
	{
		int cx = bounds.X + bounds.Width / 2;
		int cy = bounds.Y + bounds.Height / 2 - 18;
		Rectangle spinner = new Rectangle(cx - 22, cy - 42, 44, 44);
		using Pen track = new Pen(Color.FromArgb(45, Theme.Accent), 4f);
		graphics.DrawArc(track, spinner, 0, 360);
		using Pen active = new Pen(Theme.Accent, 4f);
		active.StartCap = LineCap.Round;
		active.EndCap = LineCap.Round;
		graphics.DrawArc(active, spinner, _angle, 105);
		TextRenderer.DrawText(graphics, "正在统计文件大小…", _nameFont, new Rectangle(bounds.X, cy + 18, bounds.Width, 30), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
	}

	private static void DrawEntryIcon(Graphics graphics, DiskUsageEntry entry, Rectangle bounds)
	{
		Color color = entry.IsDirectory ? Theme.Accent : Theme.SubText;
		using GraphicsPath path = Gfx.RoundRect(bounds, 5);
		using SolidBrush brush = new SolidBrush(Color.FromArgb(entry.IsDirectory ? 150 : 80, color));
		graphics.FillPath(brush, path);
		if (entry.IsDirectory)
		{
			Rectangle tab = new Rectangle(bounds.X + 3, bounds.Y - 3, Math.Max(8, bounds.Width / 2), 7);
			using GraphicsPath tabPath = Gfx.RoundRect(tab, 3);
			graphics.FillPath(brush, tabPath);
		}
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (_mode == ModeMap)
		{
			int num = -1;
			bool flag = false;
			for (int i = 0; i < _mapCells.Count; i++)
			{
				if (_mapCells[i].R.Contains(e.Location))
				{
					num = i;
					flag = _mapCells[i].Entry.IsDirectory;
					break;
				}
			}
			if (num != _mapHover)
			{
				_mapHover = num;
				Invalidate();
			}
			Cursor = (flag ? Cursors.Hand : Cursors.Default);
			return;
		}
		int hover = -1;
		bool hand = false;
		foreach (RowHit hit in _hits)
		{
			if (hit.Bounds.Contains(e.Location))
			{
				hover = hit.Index;
				hand = hit.Entry.IsDirectory && (hit.Entry == _root || hit.Entry.Parent != null) && _mode != ModeType;
				break;
			}
		}
		if (hover != _hover)
		{
			_hover = hover;
			Invalidate();
		}
		Cursor = (hand ? Cursors.Hand : Cursors.Default);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		_hover = -1;
		Cursor = Cursors.Default;
		Invalidate();
		base.OnMouseLeave(e);
	}

	protected override void OnMouseClick(MouseEventArgs e)
	{
		base.OnMouseClick(e);
		Focus();
		if (e.Button != MouseButtons.Left)
		{
			return;
		}
		if (_mode == ModeMap)
		{
			for (int i = _mapCells.Count - 1; i >= 0; i--)
			{
				if (_mapCells[i].R.Contains(e.Location))
				{
					DiskUsageEntry diskUsageEntry = _mapCells[i].Entry;
					ShowEntryStatus(diskUsageEntry);
					if (diskUsageEntry.IsDirectory)
					{
						Navigate(diskUsageEntry);
					}
					break;
				}
			}
			return;
		}
		foreach (RowHit hit in _hits)
		{
			if (!hit.Bounds.Contains(e.Location))
			{
				continue;
			}
			if (_mode == ModeType)
			{
				_status.Text = hit.Entry.Name + " · " + hit.Entry.Note + " · " + Gfx.FormatSize(hit.Entry.Size);
				_status.ForeColor = Theme.Text;
			}
			else if (hit.Entry.IsDirectory && (hit.Entry == _root || hit.Entry.Parent != null))
			{
				Navigate(hit.Entry);
			}
			else
			{
				ShowEntryStatus(hit.Entry);
			}
			break;
		}
	}

	private void ShowEntryStatus(DiskUsageEntry entry)
	{
		_status.Text = entry.Path + " · " + Gfx.FormatSize(entry.Size) + " · 【" + DeletionAdvisor.Label(entry.Advice) + "】" + entry.AdviceReason;
		_status.ForeColor = DeletionAdvisor.ColorOf(entry.Advice);
	}

	public DiskUsageEntry CurrentNode => _current;

	public string CurrentFolderPath => ((_current != null) ? _current.Path : _scanPath);

	/// <summary>快捷键 Ctrl+F：聚焦到搜索框。</summary>
	public void FocusSearch()
	{
		try
		{
			_search.Box.Focus();
			_search.Box.SelectAll();
		}
		catch
		{
		}
	}

	public void DoWheel(int delta)
	{
		if (_mode == ModeMap)
		{
			return;
		}
		int visibleRows = Math.Max(1, (Height - 48 - (ListTop + 40)) / RowHeight);
		int maxScroll = Math.Max(0, _items.Count - visibleRows);
		_scroll = Math.Max(0, Math.Min(maxScroll, _scroll + (delta < 0 ? 3 : -3)));
		Invalidate();
	}

	protected override void OnMouseWheel(MouseEventArgs e)
	{
		base.OnMouseWheel(e);
		DoWheel(e.Delta);
	}

	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if ((e.KeyCode == Keys.Back || e.KeyCode == Keys.Escape) && _current != null && _current.Parent != null)
		{
			Navigate(_current.Parent);
			e.Handled = true;
		}
		else if (e.KeyCode == Keys.F5 && !string.IsNullOrEmpty(_scanPath))
		{
			RescanRequested?.Invoke(_scanPath);
			e.Handled = true;
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_timer.Stop();
			_timer.Dispose();
			_nameFont.Dispose();
			_detailFont.Dispose();
			_columnFont.Dispose();
			_sizeFont.Dispose();
			_badgeFont.Dispose();
		}
		base.Dispose(disposing);
	}
}
