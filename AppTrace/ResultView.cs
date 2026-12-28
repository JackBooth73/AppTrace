using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace AppTrace;

public class ResultView : Control
{
	private class Op
	{
		public int Type;

		public Rectangle R;

		public string Text = "";

		public Color C;

		public Color BgC;

		public int FontId;

		public int Align;

		public bool Wrap;
	}

	private class Hit
	{
		public Rectangle R;

		public int Kind;

		public string Data = "";
	}

	private readonly Font[] _fonts;

	private readonly List<Op> _ops = new List<Op>();

	private readonly List<Hit> _hits = new List<Hit>();

	private AnalysisResult _res;

	private Bitmap _icon;

	private bool _loading;

	private string _loadingText = "正在分析…";

	private int _scroll;

	private int _contentH;

	private int _hover = -1;

	private bool _sbHover;

	private bool _thumbDrag;

	private int _dragY;

	private int _dragScroll;

	private int _cardIdx;

	private int _cardX;

	private int _cardY;

	private int _cardW;

	public AnalysisResult CurrentResult => _res;

	public event Action<string> UnlockRequested;

	public ResultView()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Theme.Bg;
		_fonts = new Font[10]
		{
			Theme.F("Microsoft YaHei UI", 15f, FontStyle.Bold),
			Theme.F("Microsoft YaHei UI", 9f),
			Theme.F("Microsoft YaHei UI", 10.5f, FontStyle.Bold),
			Theme.F("Microsoft YaHei UI", 9.5f),
			Theme.F("Microsoft YaHei UI", 8.25f),
			Theme.F("Microsoft YaHei UI", 17.5f, FontStyle.Bold),
			Theme.F("Consolas", 9.5f),
			Theme.F("Microsoft YaHei UI", 8f, FontStyle.Bold),
			Theme.F("Microsoft YaHei UI", 9.5f),
			Theme.F("Microsoft YaHei UI", 11f, FontStyle.Bold)
		};
	}

	public void ShowLoading(string text)
	{
		_loading = true;
		_loadingText = text ?? "正在分析…";
		_res = null;
		_icon = null;
		_scroll = 0;
		_hover = -1;
		BuildLayout();
		Invalidate();
	}

	public void ShowResult(AnalysisResult r, Bitmap icon)
	{
		_loading = false;
		_res = r;
		_icon = icon;
		_scroll = 0;
		_hover = -1;
		BuildLayout();
		Invalidate();
	}

	public void ShowEmpty()
	{
		_loading = false;
		_res = null;
		_icon = null;
		_scroll = 0;
		_hover = -1;
		BuildLayout();
		Invalidate();
	}

	protected override void OnResize(EventArgs e)
	{
		base.OnResize(e);
		BuildLayout();
		Invalidate();
	}

	private static Color KindColor(string kind)
	{
		switch (kind)
		{
		case "程序本体":
		case "文件":
		case "所选文件夹":
			return Theme.BlueChip;
		case "安装目录":
			return Color.FromArgb(40, 92, 200);
		case "用户数据":
			return Theme.Purple;
		case "缓存":
			return Theme.Orange;
		case "快捷方式":
		case "开始菜单":
		case "开始菜单文件夹":
			return Theme.Teal;
		case "开机启动项":
		case "开机自启":
			return Color.FromArgb(196, 122, 34);
		case "右键菜单":
			return Color.FromArgb(188, 92, 132);
		case "卸载信息":
		case "注册表配置":
		case "App Paths":
			return Theme.Pink;
		case "系统服务":
			return Color.FromArgb(150, 96, 210);
		case "计划任务":
			return Color.FromArgb(40, 132, 176);
		default:
			return Theme.ChipGray;
		}
	}

	private int MeasureWrapped(string s, int fontId, int width)
	{
		if (string.IsNullOrEmpty(s))
		{
			return 0;
		}
		if (width < 20)
		{
			width = 20;
		}
		return TextRenderer.MeasureText(s, _fonts[fontId], new Size(width, 10000), TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
	}

	private void AddText(Rectangle r, string text, int fontId, Color c, int align, bool wrap)
	{
		_ops.Add(new Op
		{
			Type = 2,
			R = r,
			Text = (text ?? ""),
			C = c,
			FontId = fontId,
			Align = align,
			Wrap = wrap
		});
	}

	private void AddTextHit(Rectangle r, string text, int fontId, Color c, int align, bool wrap, int hitKind, string data)
	{
		_ops.Add(new Op
		{
			Type = 2,
			R = r,
			Text = (text ?? ""),
			C = c,
			FontId = fontId,
			Align = align,
			Wrap = wrap
		});
		_hits.Add(new Hit
		{
			R = r,
			Kind = hitKind,
			Data = (data ?? "")
		});
	}

	private void AddLine(Rectangle r, Color c)
	{
		_ops.Add(new Op
		{
			Type = 5,
			R = r,
			C = c
		});
	}

	private void AddImage(Rectangle r, string initial)
	{
		_ops.Add(new Op
		{
			Type = 4,
			R = r,
			Text = (initial ?? "")
		});
	}

	private int AddChip(int x, int y, int h, string kind)
	{
		int num = TextRenderer.MeasureText(kind, _fonts[7], new Size(500, 60), TextFormatFlags.NoPadding).Width + 18;
		if (num < 42)
		{
			num = 42;
		}
		_ops.Add(new Op
		{
			Type = 3,
			R = new Rectangle(x, y, num, h),
			Text = kind,
			BgC = KindColor(kind),
			C = Color.White
		});
		return num;
	}

	private int AddAdviceChip(int x, int y, int h, AdviceLevel level)
	{
		string text = DeletionAdvisor.Label(level);
		int num = TextRenderer.MeasureText(text, _fonts[7], new Size(500, 60), TextFormatFlags.NoPadding).Width + 18;
		if (num < 42)
		{
			num = 42;
		}
		_ops.Add(new Op
		{
			Type = 3,
			R = new Rectangle(x, y, num, h),
			Text = text,
			BgC = DeletionAdvisor.ColorOf(level),
			C = Color.White
		});
		return num;
	}

	private int BeginCard(int x, int y, int w)
	{
		_cardIdx = _ops.Count;
		_cardX = x;
		_cardY = y;
		_cardW = w;
		return _ops.Count;
	}

	private int EndCard(int bottomY)
	{
		_ops.Insert(_cardIdx, new Op
		{
			Type = 1,
			R = new Rectangle(_cardX, _cardY, _cardW, bottomY - _cardY),
			C = Theme.Surface
		});
		return bottomY;
	}

	private static bool IsHttp(string s)
	{
		if (!string.IsNullOrEmpty(s))
		{
			if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
			{
				return s.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
		return false;
	}

	private void BuildLayout()
	{
		_ops.Clear();
		_hits.Clear();
		int num = Width;
		if (num < 120)
		{
			_contentH = 0;
			return;
		}
		int num2 = num - 12;
		int num3 = 18;
		int num4 = num2 - num3 * 2;
		if (num4 < 200)
		{
			num4 = 200;
		}
		if (_loading)
		{
			int num5 = Math.Max(20, Height / 2 - 34);
			AddText(new Rectangle(0, num5, num2, 30), _loadingText, 9, Theme.Accent, 2, wrap: false);
			AddText(new Rectangle(0, num5 + 36, num2, 24), "正在扫描路径并统计占用空间，请稍候…", 4, Theme.SubText, 2, wrap: false);
			_contentH = Math.Max(Height, num5 + 100);
			return;
		}
		if (_res == null)
		{
			_contentH = Height;
			return;
		}
		AnalysisResult res = _res;
		int num7 = num3;
		int num8 = num3 + 22;
		int num9 = num4 - 44;
		BeginCard(num3, num7, num4);
		int num10 = 52;
		int num11 = 196;
		int num12 = num8 + num10 + 16;
		int num13 = num3 + num4 - 22 - num11 - 10 - num12;
		AddImage(new Rectangle(num8, num7 + 24, num10, num10), res.DisplayName);
		AddText(new Rectangle(num12, num7 + 14, num13, _fonts[0].Height + 8), res.DisplayName, 0, Theme.Text, 0, wrap: false);
		string text = res.Category;
		if (res.VersionText != "")
		{
			text = text + " · v" + res.VersionText;
		}
		if (res.Publisher != "")
		{
			text = text + " · " + res.Publisher;
		}
		AddText(new Rectangle(num12, num7 + 48, num13, _fonts[1].Height + 4), text, 1, Theme.SubText, 0, wrap: false);
		AddText(new Rectangle(num12, num7 + 70, num13, _fonts[4].Height + 4), res.ResolvedPath, 4, Theme.Muted, 0, wrap: false);
		AddText(new Rectangle(num3 + num4 - 22 - num11, num7 + 16, num11, _fonts[5].Height + 8), Gfx.FormatSize(res.TotalBytes), 5, Theme.Accent, 1, wrap: false);
		AddText(new Rectangle(num3 + num4 - 22 - num11, num7 + 64, num11, _fonts[4].Height + 4), "相关路径合计占用", 4, Theme.SubText, 1, wrap: false);
		num7 = EndCard(num7 + 104) + 12;
		BeginCard(num3, num7, num4);
		int adviceY = num7 + 16;
		AddText(new Rectangle(num8, adviceY, 240, _fonts[2].Height + 6), "删除建议", 2, Theme.Text, 0, wrap: false);
		AddText(new Rectangle(num3 + num4 - 22 - 300, adviceY + 2, 300, _fonts[4].Height + 4), "仅供参考 · 删除前请自行确认，本工具不会自动删除", 4, Theme.Muted, 1, wrap: false);
		adviceY += 36;
		int topAdviceW = AddAdviceChip(num8, adviceY + 1, 24, res.TopAdvice);
		string topReason = (res.TopAdviceReason != "") ? res.TopAdviceReason : "请根据实际情况判断";
		int topReasonH = MeasureWrapped(topReason, 3, num9 - topAdviceW - 14);
		AddText(new Rectangle(num8 + topAdviceW + 12, adviceY, num9 - topAdviceW - 12, topReasonH + 4), topReason, 3, Theme.StrongText, 0, wrap: true);
		adviceY += Math.Max(30, topReasonH + 6);
		int advRecCnt = 0;
		int advOptCnt = 0;
		int advKeepCnt = 0;
		long advRecBytes = 0L;
		long advOptBytes = 0L;
		for (int advIdx = 0; advIdx < res.Entries.Count; advIdx++)
		{
			PathEntry advEntry = res.Entries[advIdx];
			if (advEntry.Exists && !advEntry.Nested && !advEntry.IsRegistry)
			{
				switch (advEntry.Advice)
				{
				case AdviceLevel.Recommended:
					advRecCnt++;
					advRecBytes += advEntry.Bytes;
					break;
				case AdviceLevel.Optional:
					advOptCnt++;
					advOptBytes += advEntry.Bytes;
					break;
				default:
					advKeepCnt++;
					break;
				}
			}
		}
		string advSum = $"相关路径共 {advRecCnt + advOptCnt + advKeepCnt} 条：建议删除 {advRecCnt} 条（约 {Gfx.FormatSize(advRecBytes)}） · 可删除 {advOptCnt} 条（约 {Gfx.FormatSize(advOptBytes)}） · 不建议删除 {advKeepCnt} 条";
		AddText(new Rectangle(num8, adviceY, num9, _fonts[4].Height + 4), advSum, 4, Theme.SubText, 0, wrap: false);
		adviceY += _fonts[4].Height + 6;
		string advLegend = "判断依据：系统目录、已安装程序、个人文件标为「不建议删除」；临时文件、缓存、回收站、旧系统升级备份等标为「建议删除」；其余标为「可删除」，由你确认后处理。";
		int advLegendH = MeasureWrapped(advLegend, 4, num9);
		AddText(new Rectangle(num8, adviceY, num9, advLegendH + 4), advLegend, 4, Theme.Muted, 0, wrap: true);
		adviceY += advLegendH + 4;
		num7 = EndCard(adviceY + 10) + 12;
		BeginCard(num3, num7, num4);
		int fpY = num7 + 16;
		AddText(new Rectangle(num8, fpY, 240, _fonts[2].Height + 6), "它动了系统哪里", 2, Theme.Text, 0, wrap: false);
		int fpAuto = 0;
		int fpSvc = 0;
		int fpTask = 0;
		int fpShell = 0;
		if (res.Footprint != null)
		{
			foreach (FootprintItem fp in res.Footprint)
			{
				switch (fp.Kind)
				{
				case "开机自启":
					fpAuto++;
					break;
				case "系统服务":
					fpSvc++;
					break;
				case "计划任务":
					fpTask++;
					break;
				case "右键菜单":
					fpShell++;
					break;
				}
			}
		}
		AddText(new Rectangle(num3 + num4 - 22 - 420, fpY + 2, 420, _fonts[4].Height + 4), $"开机自启 {fpAuto} · 服务 {fpSvc} · 计划任务 {fpTask} · 右键菜单 {fpShell}", 4, Theme.Muted, 1, wrap: false);
		fpY += 36;
		if (res.Footprint == null || res.Footprint.Count == 0)
		{
			AddText(new Rectangle(num8, fpY, num9, _fonts[3].Height + 6), "未发现开机自启、系统服务、计划任务或右键菜单痕迹", 3, Theme.StrongText, 0, wrap: false);
			fpY += _fonts[3].Height + 8;
			string fpTip = "检查范围：注册表 Run / RunOnce 启动项、启动文件夹快捷方式、Windows 服务（ImagePath）、任务计划（System32\\Tasks）以及资源管理器右键菜单扩展（ContextMenuHandlers）。";
			int fpTipH = MeasureWrapped(fpTip, 4, num9);
			AddText(new Rectangle(num8, fpY, num9, fpTipH + 4), fpTip, 4, Theme.SubText, 0, wrap: true);
			fpY += fpTipH + 6;
		}
		else
		{
			int fpShown = 0;
			for (int fi = 0; fi < res.Footprint.Count && fpShown < 24; fi++)
			{
				FootprintItem fpItem = res.Footprint[fi];
				fpShown++;
				int fpChipW = AddChip(num8, fpY + 1, 20, fpItem.Kind);
				int fpTx = num8 + fpChipW + 8;
				string fpName = string.IsNullOrEmpty(fpItem.Name) ? fpItem.Detail : fpItem.Name;
				string fpDetail = (string.IsNullOrEmpty(fpItem.Detail) || fpItem.Detail == fpName) ? "" : fpItem.Detail;
				int fpLineH = (fpDetail == "") ? 24 : 40;
				AddText(new Rectangle(fpTx, fpY - 1, num9 - fpChipW - 8, 22), fpName, 8, Theme.Text, 0, wrap: false);
				if (fpDetail != "")
				{
					AddText(new Rectangle(fpTx, fpY + 18, num9 - fpChipW - 8, 18), fpDetail, 4, Theme.SubText, 0, wrap: false);
				}
				_hits.Add(new Hit
				{
					R = new Rectangle(num8, fpY, num9, fpLineH),
					Kind = 2,
					Data = fpItem.Target
				});
				fpY += fpLineH + 2;
				if (fpShown < res.Footprint.Count && fpShown < 24)
				{
					AddLine(new Rectangle(num8, fpY - 2, num9, 1), Theme.Line);
					fpY += 6;
				}
			}
			if (res.Footprint.Count > fpShown)
			{
				AddText(new Rectangle(num8, fpY, num9, _fonts[4].Height + 4), "… 其余 " + (res.Footprint.Count - fpShown) + " 项见「注册表、服务与计划任务」卡片", 4, Theme.Muted, 0, wrap: false);
				fpY += _fonts[4].Height + 6;
			}
			AddText(new Rectangle(num8, fpY, num9, _fonts[4].Height + 4), "点击任意一项可复制对应的注册表路径 / 任务名 / 服务名", 4, Theme.Muted, 0, wrap: false);
			fpY += _fonts[4].Height + 6;
		}
		num7 = EndCard(fpY + 8) + 12;
		BeginCard(num3, num7, num4);
		int num14 = num7 + 16;
		AddText(new Rectangle(num8, num14, 240, _fonts[2].Height + 6), "下载来源", 2, Theme.Text, 0, wrap: false);
		if (res.Downloads.Count > 0)
		{
			AddText(new Rectangle(num3 + num4 - 22 - 200, num14, 200, _fonts[2].Height + 6), "共 " + res.Downloads.Count + " 条记录", 4, Theme.Muted, 1, wrap: false);
		}
		num14 += 34;
		if (res.Downloads.Count == 0)
		{
			AddText(new Rectangle(num8, num14, num9, _fonts[3].Height + 6), "未找到下载来源记录", 3, Theme.StrongText, 0, wrap: false);
			num14 += 30;
			string s = "可追溯的条件：文件由浏览器下载并保留 NTFS Zone.Identifier 标记、Chrome / Edge / Firefox 下载记录中仍有该文件、或下载目录里还留着它的安装包。已经安装后的程序本体通常没有来源记录。";
			int num15 = MeasureWrapped(s, 4, num9);
			AddText(new Rectangle(num8, num14, num9, num15 + 4), s, 4, Theme.SubText, 0, wrap: true);
			num14 += num15 + 6;
		}
		else
		{
			int num16 = 0;
			for (int i = 0; i < res.Downloads.Count; i++)
			{
				if (num16 >= 12)
				{
					break;
				}
				DownloadInfo downloadInfo = res.Downloads[i];
				num16++;
				if (num16 > 1)
				{
					AddLine(new Rectangle(num8, num14, num9, 1), Theme.Line);
					num14 += 12;
				}
				string text2 = ((downloadInfo.Url != "") ? downloadInfo.Url : downloadInfo.Page);
				if (text2 != "")
				{
					int num17 = MeasureWrapped(text2, 6, num9);
					if (IsHttp(text2))
					{
						AddTextHit(new Rectangle(num8, num14, num9, num17 + 4), text2, 6, Theme.AccentDim, 0, wrap: true, 1, text2);
					}
					else
					{
						AddText(new Rectangle(num8, num14, num9, num17 + 4), text2, 6, Theme.SubText, 0, wrap: true);
					}
					num14 += num17 + 6;
				}
				string s2 = "来源：" + downloadInfo.Source + ((downloadInfo.Time != "") ? ("  ·  " + downloadInfo.Time) : "");
				int num18 = MeasureWrapped(s2, 4, num9);
				AddText(new Rectangle(num8, num14, num9, num18 + 4), s2, 4, Theme.SubText, 0, wrap: true);
				num14 += num18 + 2;
				if (downloadInfo.Page != "" && downloadInfo.Page != text2)
				{
					string s3 = "来源页面：" + downloadInfo.Page;
					int num19 = MeasureWrapped(s3, 4, num9);
					if (IsHttp(downloadInfo.Page))
					{
						AddTextHit(new Rectangle(num8, num14, num9, num19 + 4), s3, 4, Theme.Link, 0, wrap: true, 1, downloadInfo.Page);
					}
					else
					{
						AddText(new Rectangle(num8, num14, num9, num19 + 4), s3, 4, Theme.SubText, 0, wrap: true);
					}
					num14 += num19 + 4;
				}
				if (downloadInfo.Referrer != "" && downloadInfo.Referrer != downloadInfo.Page && downloadInfo.Referrer != text2)
				{
					string s4 = "跳转自：" + downloadInfo.Referrer;
					int num20 = MeasureWrapped(s4, 4, num9);
					if (IsHttp(downloadInfo.Referrer))
					{
						AddTextHit(new Rectangle(num8, num14, num9, num20 + 4), s4, 4, Theme.Muted, 0, wrap: true, 1, downloadInfo.Referrer);
					}
					else
					{
						AddText(new Rectangle(num8, num14, num9, num20 + 4), s4, 4, Theme.Muted, 0, wrap: true);
					}
					num14 += num20 + 4;
				}
				num14 += 8;
			}
		}
		num7 = EndCard(num14 + 10) + 12;
		if (res.FileSha256 != "" || res.SigNote != "" || res.FileSize > 0 || res.Lockers.Count > 0 || res.Duplicates.Count > 0)
		{
			BeginCard(num3, num7, num4);
			num14 = num7 + 16;
			AddText(new Rectangle(num8, num14, 360, _fonts[2].Height + 6), "文件指纹 · 数字签名 · 占用进程", 2, Theme.Text, 0, wrap: false);
			AddText(new Rectangle(num3 + num4 - 22 - 220, num14 + 2, 220, _fonts[4].Height + 4), "SHA-256 可核对真伪、查找重复副本", 4, Theme.Muted, 1, wrap: false);
			num14 += 36;
			if (res.FileSha256 != "")
			{
				AddText(new Rectangle(num8, num14, 76, _fonts[4].Height + 4), "SHA-256", 4, Theme.SubText, 0, wrap: false);
				AddText(new Rectangle(num8 + 78, num14 - 1, num9 - 78, _fonts[6].Height + 4), res.FileSha256, 6, Theme.StrongText, 0, wrap: false);
				num14 += _fonts[6].Height + 10;
			}
			else if (res.IsDir)
			{
				AddText(new Rectangle(num8, num14, num9, _fonts[4].Height + 4), "文件夹不计算文件指纹（拖入其中的 .exe 可查看 SHA-256 与数字签名）", 4, Theme.SubText, 0, wrap: false);
				num14 += _fonts[4].Height + 10;
			}
			else if (res.FileSize > 0)
			{
				AddText(new Rectangle(num8, num14, num9, _fonts[4].Height + 4), (res.FileSize > 536870912) ? "文件体积较大，已跳过 SHA-256 计算" : "文件当前被占用或无法读取，未能计算 SHA-256", 4, Theme.SubText, 0, wrap: false);
				num14 += _fonts[4].Height + 10;
			}
			if (res.SigNote != "")
			{
				string s5;
				Color c;
				if (res.SigSigned)
				{
					s5 = "数字签名：" + (res.SigTrusted ? "有效" : "无效 / 不受信任") + "  ·  签名者：" + res.SigSigner + "  ·  " + res.SigNote;
					c = (res.SigTrusted ? Theme.Green : Theme.Orange);
				}
				else
				{
					s5 = "数字签名：" + res.SigNote;
					c = Theme.SubText;
				}
				int num21 = MeasureWrapped(s5, 3, num9);
				AddText(new Rectangle(num8, num14, num9, num21 + 4), s5, 3, c, 0, wrap: true);
				num14 += num21 + 4;
				if (res.SigSigned && res.SigValidFrom != "")
				{
					string text3 = "证书颁发者：" + res.SigIssuer + "  ·  有效期 " + res.SigValidFrom + " 至 " + res.SigValidTo;
					AddText(new Rectangle(num8, num14, num9, _fonts[4].Height + 4), text3, 4, Theme.SubText, 0, wrap: false);
					num14 += _fonts[4].Height + 8;
				}
			}
			AddLine(new Rectangle(num8, num14, num9, 1), Theme.Line);
			num14 += 10;
			if (res.Lockers.Count > 0)
			{
				string s6 = "当前占用进程：" + string.Join("、", res.Lockers.ToArray());
				int num22 = MeasureWrapped(s6, 3, num9);
				AddText(new Rectangle(num8, num14, num9, num22 + 4), s6, 3, Theme.Orange, 0, wrap: true);
				num14 += num22 + 6;
				string text4 = "▶ 查看并确认结束占用进程";
				AddTextHit(new Rectangle(num8, num14, num9, _fonts[3].Height + 6), text4, 3, Theme.AccentDim, 0, wrap: false, 3, res.ResolvedPath);
				num14 += _fonts[3].Height + 10;
			}
			else
			{
				AddText(new Rectangle(num8, num14, num9, _fonts[4].Height + 4), "占用情况：当前没有被其他进程占用", 4, Theme.SubText, 0, wrap: false);
				num14 += _fonts[4].Height + 12;
			}
			if (res.Duplicates.Count > 0)
			{
				AddLine(new Rectangle(num8, num14, num9, 1), Theme.Line);
				num14 += 10;
				string text5 = "发现 " + res.Duplicates.Count + " 个 SHA-256 完全相同的副本：";
				AddText(new Rectangle(num8, num14, num9, _fonts[4].Height + 4), text5, 4, Theme.Orange, 0, wrap: false);
				num14 += _fonts[4].Height + 6;
				for (int j = 0; j < res.Duplicates.Count; j++)
				{
					string data = res.Duplicates[j];
					AddText(new Rectangle(num8 + 10, num14, num9 - 10, _fonts[6].Height + 4), data, 6, Theme.SubText, 0, wrap: false);
					_hits.Add(new Hit
					{
						R = new Rectangle(num8, num14, num9, _fonts[6].Height + 4),
						Kind = 0,
						Data = data
					});
					num14 += _fonts[6].Height + 6;
				}
				num14 += 4;
			}
			num7 = EndCard(num14 + 10) + 12;
		}
		BeginCard(num3, num7, num4);
		num14 = num7 + 16;
		AddText(new Rectangle(num8, num14, 300, _fonts[2].Height + 6), "全部路径与空间占用", 2, Theme.Text, 0, wrap: false);
		AddText(new Rectangle(num3 + num4 - 22 - 280, num14 + 2, 280, _fonts[4].Height + 4), "点击任意路径可在资源管理器中打开", 4, Theme.Muted, 1, wrap: false);
		num14 += 36;
		int num23 = _fonts[6].Height;
		int num24 = _fonts[4].Height;
		int num25 = num9;
		int count = res.Entries.Count;
		for (int k = 0; k < count; k++)
		{
			PathEntry pathEntry = res.Entries[k];
			bool flag = !string.IsNullOrEmpty(pathEntry.Note);
			int num26 = (flag ? (num23 + num24 + 12) : Math.Max(34, num23 + 16));
			int num27 = (flag ? (num14 + 5) : (num14 + (num26 - num23) / 2));
			int num28 = Math.Max(42, TextRenderer.MeasureText(pathEntry.Kind, _fonts[7], new Size(500, 60), TextFormatFlags.NoPadding).Width + 18);
			AddChip(num8, num14 + (num26 - 20) / 2, 20, pathEntry.Kind);
			int num29 = num8 + num28 + 8;
			if (!pathEntry.IsRegistry)
			{
				int adviceW = AddAdviceChip(num29, num14 + (num26 - 20) / 2, 20, pathEntry.Advice);
				num29 += adviceW + 10;
			}
			else
			{
				num29 += 4;
			}
			int num30 = 96;
			int num31 = num25 - (num29 - num8) - num30 - 8;
			if (num31 < 80)
			{
				num31 = 80;
			}
			Color c2;
			if (pathEntry.Exists)
			{
				c2 = (pathEntry.Nested ? Theme.NestedText : Theme.Text);
			}
			else
			{
				c2 = Theme.Muted;
			}
			string text6 = (pathEntry.Exists ? Gfx.FormatSize(pathEntry.Bytes) : "已不存在");
			Color c3;
			if (pathEntry.Exists)
			{
				c3 = (pathEntry.Nested ? Theme.Muted : Theme.Text);
			}
			else
			{
				c3 = Theme.Muted;
			}
			if (pathEntry.Exists && !pathEntry.IsRegistry)
			{
				Rectangle r = new Rectangle(num8, num14, num25, num26);
				AddText(new Rectangle(num29, num27, num31, num23 + 4), pathEntry.Path, 6, c2, 0, wrap: false);
				_hits.Add(new Hit
				{
					R = r,
					Kind = 0,
					Data = pathEntry.Path
				});
			}
			else
			{
				AddText(new Rectangle(num29, num27, num31, num23 + 4), pathEntry.Path, 6, c2, 0, wrap: false);
			}
			if (flag)
			{
				AddText(new Rectangle(num29, num27 + num23 + 2, num31, num24 + 4), pathEntry.Note, 4, pathEntry.Nested ? Theme.Muted : Theme.SubText, 0, wrap: false);
			}
			AddText(new Rectangle(num8 + num25 - num30, num27, num30, num23 + 4), text6, 8, c3, 1, wrap: false);
			num14 += num26;
			if (k < count - 1)
			{
				AddLine(new Rectangle(num8, num14, num25, 1), Theme.Line);
			}
		}
		if (res.Warnings != "")
		{
			num14 += 8;
			int num32 = MeasureWrapped(res.Warnings, 4, num9);
			AddText(new Rectangle(num8, num14, num9, num32 + 4), res.Warnings, 4, Theme.Orange, 0, wrap: true);
			num14 += num32 + 4;
		}
		num7 = EndCard(num14 + 12) + 12;
		if (res.RegEntries.Count > 0)
		{
			BeginCard(num3, num7, num4);
			num14 = num7 + 16;
			AddText(new Rectangle(num8, num14, 360, _fonts[2].Height + 6), "注册表、服务与计划任务", 2, Theme.Text, 0, wrap: false);
			AddText(new Rectangle(num3 + num4 - 22 - 260, num14 + 2, 260, _fonts[4].Height + 4), "卸载时将一并清理 · 点击可复制", 4, Theme.Muted, 1, wrap: false);
			num14 += 36;
			for (int l = 0; l < res.RegEntries.Count; l++)
			{
				PathEntry pathEntry2 = res.RegEntries[l];
				bool flag2 = !string.IsNullOrEmpty(pathEntry2.Note);
				int num33 = (flag2 ? (num23 + num24 + 12) : Math.Max(34, num23 + 16));
				int num34 = (flag2 ? (num14 + 5) : (num14 + (num33 - num23) / 2));
				int num35 = Math.Max(42, TextRenderer.MeasureText(pathEntry2.Kind, _fonts[7], new Size(500, 60), TextFormatFlags.NoPadding).Width + 18);
				AddChip(num8, num14 + (num33 - 20) / 2, 20, pathEntry2.Kind);
				int num36 = num8 + num35 + 12;
				int num37 = num25 - num35 - 12 - 8;
				string data2 = (pathEntry2.IsRegValue ? (pathEntry2.Path + "  |  " + pathEntry2.RegValueName) : pathEntry2.Path);
				Rectangle r2 = new Rectangle(num8, num14, num25, num33);
				_hits.Add(new Hit
				{
					R = r2,
					Kind = 2,
					Data = data2
				});
				if (pathEntry2.IsRegValue)
				{
					AddText(new Rectangle(num36, num34, num37, num23 + 4), pathEntry2.Path + "  →  " + pathEntry2.RegValueName, 6, Theme.Text, 0, wrap: false);
				}
				else
				{
					AddText(new Rectangle(num36, num34, num37, num23 + 4), pathEntry2.Path, 6, Theme.Text, 0, wrap: false);
				}
				if (flag2)
				{
					AddText(new Rectangle(num36, num34 + num23 + 2, num37, num24 + 4), pathEntry2.Note, 4, Theme.SubText, 0, wrap: false);
				}
				num14 += num33;
				if (l < res.RegEntries.Count - 1)
				{
					AddLine(new Rectangle(num8, num14, num25, 1), Theme.Line);
				}
			}
			num7 = EndCard(num14 + 12) + 12;
		}
		if (res.Timeline.Count > 0)
		{
			BeginCard(num3, num7, num4);
			num14 = num7 + 16;
			AddText(new Rectangle(num8, num14, 320, _fonts[2].Height + 6), "安装与下载时间线", 2, Theme.Text, 0, wrap: false);
			AddText(new Rectangle(num3 + num4 - 22 - 160, num14 + 2, 160, _fonts[4].Height + 4), "按时间倒序", 4, Theme.Muted, 1, wrap: false);
			num14 += 36;
			for (int m = 0; m < res.Timeline.Count; m++)
			{
				TimelineEvent timelineEvent = res.Timeline[m];
				AddText(new Rectangle(num8, num14, 130, _fonts[6].Height + 4), timelineEvent.TimeText, 6, Theme.AccentDim, 0, wrap: false);
				int num38 = MeasureWrapped(timelineEvent.Label, 3, num9 - 140);
				AddText(new Rectangle(num8 + 140, num14 - 1, num9 - 140, num38 + _fonts[3].Height), timelineEvent.Label, 3, Theme.Text, 0, wrap: true);
				int num39 = Math.Max(_fonts[6].Height + 8, num38 + _fonts[3].Height + 2);
				num14 += num39 + 6;
				if (m < res.Timeline.Count - 1)
				{
					AddLine(new Rectangle(num8, num14 - 3, num9, 1), Theme.Line);
				}
			}
			num7 = EndCard(num14 + 10) + 12;
		}
		string s7 = "分析为只读操作 · 数据来源：NTFS Zone.Identifier、浏览器下载记录、安装包内嵌网址、注册表卸载项、服务与计划任务、AppData / ProgramData 目录扫描";
		int num40 = MeasureWrapped(s7, 4, num2 - 40);
		AddText(new Rectangle(20, num7, num2 - 40, num40 + 4), s7, 4, Theme.Muted, 2, wrap: true);
		num7 += num40 + num3 + 8;
		_contentH = Math.Max(num7, Height);
		ClampScroll();
	}

	private void ClampScroll()
	{
		int num = _contentH - Height;
		if (num < 0)
		{
			num = 0;
		}
		if (_scroll > num)
		{
			_scroll = num;
		}
		if (_scroll < 0)
		{
			_scroll = 0;
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		Liquid.Fill(this, graphics);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		if (!_loading && _res == null)
		{
			DrawEmptyState(graphics);
			return;
		}
		foreach (Op op in _ops)
		{
			if (op.R.Bottom < _scroll - 4 || op.R.Top > _scroll + Height + 4)
			{
				continue;
			}
			Rectangle r = op.R;
			r.Offset(0, -_scroll);
			if (op.Type == 1)
			{
				Liquid.Card(graphics, r, 18, hover: false, selected: false, accentBorder: false);
			}
			else if (op.Type == 5)
			{
				using Pen pen = new Pen(op.C, 1f);
				graphics.DrawLine(pen, r.X, r.Y, r.Right, r.Y);
			}
		}
		if (_hover >= 0 && _hover < _hits.Count)
		{
			Rectangle r2 = _hits[_hover].R;
			r2.Offset(0, -_scroll);
			r2.Inflate(4, -1);
			Liquid.HoverRow(graphics, r2, 10);
		}
		foreach (Op op2 in _ops)
		{
			if (op2.R.Bottom >= _scroll - 4 && op2.R.Top <= _scroll + Height + 4 && op2.Type != 1 && op2.Type != 5)
			{
				Rectangle r3 = op2.R;
				r3.Offset(0, -_scroll);
				switch (op2.Type)
				{
				case 2:
					DrawTextOp(graphics, op2, r3);
					break;
				case 3:
					Liquid.Chip(graphics, r3, op2.BgC);
					TextRenderer.DrawText(graphics, op2.Text, _fonts[7], r3, op2.C, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
					break;
				case 4:
					DrawImageOp(graphics, op2, r3);
					break;
				}
			}
		}
		DrawScrollbar(graphics);
	}

	private void DrawEmptyState(Graphics graphics)
	{
		int groupWidth = Math.Min(690, Math.Max(0, Width - 48));
		int groupLeft = (Width - groupWidth) / 2;
		int groupTop = Math.Max(28, (Height - 278) / 2);
		int iconSize = 46;
		Rectangle iconRect = new Rectangle((Width - iconSize) / 2, groupTop, iconSize, iconSize);
		using (GraphicsPath iconPath = Gfx.RoundRect(iconRect, 15))
		{
			using SolidBrush iconBrush = new SolidBrush(Color.FromArgb(Theme.Light ? 28 : 34, Theme.Accent));
			graphics.FillPath(iconBrush, iconPath);
			using Pen iconPen = new Pen(Theme.Accent, 2f);
			iconPen.StartCap = LineCap.Round;
			iconPen.EndCap = LineCap.Round;
			iconPen.LineJoin = LineJoin.Round;
			int cx = iconRect.Left + iconRect.Width / 2;
			int cy = iconRect.Top + iconRect.Height / 2;
			graphics.DrawRectangle(iconPen, cx - 9, cy - 11, 15, 19);
			graphics.DrawLine(iconPen, cx - 5, cy - 6, cx + 1, cy - 6);
			graphics.DrawLine(iconPen, cx - 5, cy - 2, cx - 1, cy - 2);
			graphics.DrawEllipse(iconPen, cx + 1, cy + 1, 9, 9);
			graphics.DrawLine(iconPen, cx + 9, cy + 9, cx + 13, cy + 13);
		}

		using Font titleFont = Theme.F("Microsoft YaHei UI", 19f, FontStyle.Bold);
		using Font subtitleFont = Theme.F("Microsoft YaHei UI", 9.5f);
		using Font cardTitleFont = Theme.F("Microsoft YaHei UI", 10f, FontStyle.Bold);
		using Font cardDescriptionFont = Theme.F("Microsoft YaHei UI", 9f);
		using Font indexFont = Theme.F("Consolas", 8.25f, FontStyle.Bold);
		TextRenderer.DrawText(graphics, "从一次清晰的分析开始", titleFont,
			new Rectangle(groupLeft, groupTop + 58, groupWidth, 34), Theme.Text,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
		TextRenderer.DrawText(graphics, "拖入应用、安装包或文件夹，先看懂来源、占用与清理建议。", subtitleFont,
			new Rectangle(groupLeft + 12, groupTop + 96, groupWidth - 24, 24), Theme.SubText,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

		int cardY = groupTop + 138;
		int gap = 12;
		int cardWidth = Math.Max(120, (groupWidth - gap * 2) / 3);
		string[] titles = { "来源追踪", "空间占用", "清理建议" };
		string[] descriptions = { "查看下载与安装线索", "定位文件与数据目录", "区分可清理与需保留" };
		for (int i = 0; i < titles.Length; i++)
		{
			Rectangle card = new Rectangle(groupLeft + i * (cardWidth + gap), cardY, cardWidth, 76);
			Liquid.Card(graphics, card, 14, hover: false, selected: false, accentBorder: false);
			Rectangle indexRect = new Rectangle(card.Left + 15, card.Top + 15, 28, 28);
			using (GraphicsPath indexPath = Gfx.RoundRect(indexRect, 9))
			using (SolidBrush indexBrush = new SolidBrush(Color.FromArgb(Theme.Light ? 25 : 32, Theme.Accent)))
				graphics.FillPath(indexBrush, indexPath);
			TextRenderer.DrawText(graphics, (i + 1).ToString("00"), indexFont, indexRect, Theme.AccentDim,
				TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
			TextRenderer.DrawText(graphics, titles[i], cardTitleFont,
				new Rectangle(card.Left + 54, card.Top + 13, card.Width - 66, 20), Theme.Text,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
			TextRenderer.DrawText(graphics, descriptions[i], cardDescriptionFont,
				new Rectangle(card.Left + 54, card.Top + 37, card.Width - 66, 22), Theme.SubText,
				TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
		}

		Rectangle noteBounds = new Rectangle(groupLeft, cardY + 92, groupWidth, 22);
		TextRenderer.DrawText(graphics, "分析只读取信息 · 清理前会逐项展示并由你确认", subtitleFont,
			new Rectangle(noteBounds.Left, noteBounds.Top, noteBounds.Width, noteBounds.Height), Theme.Muted,
			TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
	}

	private void DrawTextOp(Graphics g, Op op, Rectangle r)
	{
		TextFormatFlags textFormatFlags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
		if (op.Wrap)
		{
			textFormatFlags |= TextFormatFlags.TextBoxControl | TextFormatFlags.WordBreak;
			if (op.Align == 2)
			{
				textFormatFlags = (textFormatFlags & (TextFormatFlags)(-1)) | TextFormatFlags.HorizontalCenter;
			}
		}
		else
		{
			textFormatFlags |= TextFormatFlags.VerticalCenter;
			if (op.Align != 0)
			{
				textFormatFlags = ((op.Align != 1) ? (textFormatFlags | TextFormatFlags.HorizontalCenter) : (textFormatFlags | (TextFormatFlags.EndEllipsis | TextFormatFlags.Right | TextFormatFlags.SingleLine)));
			}
			else
			{
				textFormatFlags |= TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
			}
		}
		TextRenderer.DrawText(g, op.Text, _fonts[op.FontId], r, op.C, textFormatFlags);
	}

	private void DrawImageOp(Graphics g, Op op, Rectangle r)
	{
		if (_icon != null)
		{
			InterpolationMode interpolationMode = g.InterpolationMode;
			g.InterpolationMode = InterpolationMode.HighQualityBicubic;
			g.DrawImage(_icon, r);
			g.InterpolationMode = interpolationMode;
			return;
		}
		using (GraphicsPath path = Gfx.RoundRect(r, 14))
		{
			using (LinearGradientBrush brush = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(64, 112, 196), Color.FromArgb(42, 62, 122), 90f))
			{
				g.FillPath(brush, path);
			}
			using (Pen pen = new Pen(Color.FromArgb(110, 255, 255, 255), 1f))
			{
				g.DrawPath(pen, path);
			}
			using LinearGradientBrush brush2 = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height / 2 + 1), Color.FromArgb(70, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
			g.FillPath(brush2, path);
		}
		string text = "?";
		if (!string.IsNullOrEmpty(op.Text))
		{
			text = op.Text.Substring(0, 1).ToUpperInvariant();
		}
		TextRenderer.DrawText(g, text, _fonts[5], r, Color.FromArgb(214, 230, 255), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
	}

	private void DrawScrollbar(Graphics g)
	{
		if (_contentH > Height + 2)
		{
			int num = Width - 9;
			Gfx.FillRound(r: new Rectangle(num, 6, 6, Height - 12), g: g, c: Theme.ScrollTrack, radius: 3);
			int num2 = _contentH - Height;
			if (num2 < 1)
			{
				num2 = 1;
			}
			int num3 = Math.Max(34, (int)((long)(Height - 12) * (long)Height / _contentH));
			if (num3 > Height - 12)
			{
				num3 = Height - 12;
			}
			int num4 = Height - 12 - num3;
			if (num4 < 1)
			{
				num4 = 1;
			}
			int num5 = 6 + (int)((long)num4 * (long)_scroll / num2);
			Gfx.FillRound(g, Liquid.ThumbColor(_thumbDrag || _sbHover), new Rectangle(num, num5, 6, num3), 3);
		}
	}

	private int HitTest(Point pt)
	{
		Point pt2 = new Point(pt.X, pt.Y + _scroll);
		for (int num = _hits.Count - 1; num >= 0; num--)
		{
			if (_hits[num].R.Contains(pt2))
			{
				return num;
			}
		}
		return -1;
	}

	public void DoWheel(int delta)
	{
		_scroll -= delta / 120 * 90;
		ClampScroll();
		Invalidate();
	}

	protected override void OnMouseWheel(MouseEventArgs e)
	{
		base.OnMouseWheel(e);
		DoWheel(e.Delta);
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		if (_thumbDrag)
		{
			int num = _contentH - Height;
			if (num > 0)
			{
				int num2 = Math.Max(34, (int)((long)(Height - 12) * (long)Height / _contentH));
				int num3 = Math.Max(1, Height - 12 - num2);
				_scroll = _dragScroll + (int)((long)(e.Y - _dragY) * (long)num / num3);
				ClampScroll();
				Invalidate();
			}
			return;
		}
		bool flag = _contentH > Height + 2 && e.X >= Width - 14;
		if (flag != _sbHover)
		{
			_sbHover = flag;
			Invalidate();
		}
		int num4 = (flag ? (-1) : HitTest(e.Location));
		if (num4 != _hover)
		{
			_hover = num4;
			Invalidate();
		}
		Cursor = ((num4 >= 0 || flag) ? Cursors.Hand : Cursors.Default);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if (e.Button != MouseButtons.Left)
		{
			return;
		}
		if (_contentH > Height + 2 && e.X >= Width - 14)
		{
			int num = _contentH - Height;
			int num2 = Math.Max(34, (int)((long)(Height - 12) * (long)Height / _contentH));
			int num3 = Height - 12 - num2;
			if (num3 < 1)
			{
				num3 = 1;
			}
			int num4 = e.Y - 6 - num2 / 2;
			if (num4 < 0)
			{
				num4 = 0;
			}
			if (num4 > num3)
			{
				num4 = num3;
			}
			_scroll = (int)((long)num * (long)num4 / num3);
			ClampScroll();
			_thumbDrag = true;
			_dragY = e.Y;
			_dragScroll = _scroll;
			Invalidate();
		}
		else
		{
			int num5 = HitTest(e.Location);
			if (num5 >= 0)
			{
				Activate(_hits[num5]);
			}
		}
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		base.OnMouseUp(e);
		if (_thumbDrag)
		{
			_thumbDrag = false;
			Invalidate();
		}
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		_hover = -1;
		_sbHover = false;
		Invalidate();
	}

	private void Activate(Hit h)
	{
		try
		{
			if (h.Kind == 0)
			{
				if (File.Exists(h.Data))
				{
					Process.Start("explorer.exe", "/select,\"" + h.Data + "\"");
				}
				else if (Directory.Exists(h.Data))
				{
					Process.Start("explorer.exe", "\"" + h.Data + "\"");
				}
			}
			else if (h.Kind == 1)
			{
				if (IsHttp(h.Data))
				{
					Process.Start(h.Data);
				}
			}
			else if (h.Kind == 2)
			{
				Clipboard.SetText(h.Data);
			}
			else if (h.Kind == 3 && UnlockRequested != null)
			{
				UnlockRequested(h.Data);
			}
		}
		catch
		{
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing && _icon != null)
		{
			_icon.Dispose();
			_icon = null;
		}
		if (disposing && _fonts != null)
		{
			for (int i = 0; i < _fonts.Length; i++)
			{
				_fonts[i].Dispose();
			}
		}
		base.Dispose(disposing);
	}
}
