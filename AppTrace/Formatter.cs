using System;
using System.Collections.Generic;
using System.Text;

namespace AppTrace;

public static class Formatter
{
	public static string Report(AnalysisResult r)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("溯净 AppTrace · 分析报告");
		stringBuilder.AppendLine("生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("名称：" + r.DisplayName);
		string text = r.Category;
		if (r.VersionText != "")
		{
			text = text + "  |  版本：" + r.VersionText;
		}
		if (r.Publisher != "")
		{
			text = text + "  |  发行商：" + r.Publisher;
		}
		stringBuilder.AppendLine("类型：" + text);
		stringBuilder.AppendLine("拖入路径：" + r.InputPath);
		if (r.ResolvedPath != r.InputPath)
		{
			stringBuilder.AppendLine("实际目标：" + r.ResolvedPath);
		}
		if (r.UninstallString != "")
		{
			stringBuilder.AppendLine("官方卸载程序：" + r.UninstallString);
		}
		stringBuilder.AppendLine("相关路径合计占用：" + Gfx.FormatSize(r.TotalBytes));
		stringBuilder.AppendLine("删除建议：" + DeletionAdvisor.Label(r.TopAdvice) + ((r.TopAdviceReason != "") ? ("（" + r.TopAdviceReason + "）") : ""));
		if (r.FileSha256 != "")
		{
			stringBuilder.AppendLine("文件 SHA-256：" + r.FileSha256);
		}
		if (r.SigSigned)
		{
			stringBuilder.AppendLine("数字签名：" + (r.SigTrusted ? "有效" : "无效 / 不受信任") + " · " + r.SigSigner + ((r.SigNote != "") ? ("（" + r.SigNote + "）") : ""));
			stringBuilder.AppendLine("签名证书：" + r.SigIssuer + " · 有效期 " + r.SigValidFrom + " 至 " + r.SigValidTo);
		}
		else if (r.SigNote != "")
		{
			stringBuilder.AppendLine("数字签名：" + r.SigNote);
		}
		if (r.Lockers.Count > 0)
		{
			stringBuilder.AppendLine("当前占用进程：" + string.Join("、", r.Lockers.ToArray()));
		}
		if (r.Duplicates.Count > 0)
		{
			stringBuilder.AppendLine("相同指纹的其他副本：");
			foreach (string duplicate in r.Duplicates)
			{
				stringBuilder.AppendLine("  " + duplicate);
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("【下载来源】");
		if (r.Downloads.Count == 0)
		{
			stringBuilder.AppendLine("未找到下载来源记录");
		}
		else
		{
			foreach (DownloadInfo download in r.Downloads)
			{
				if (download.Url != "")
				{
					stringBuilder.AppendLine("下载链接：" + download.Url);
				}
				if (download.Page != "")
				{
					stringBuilder.AppendLine("来源页面：" + download.Page);
				}
				if (download.Referrer != "")
				{
					stringBuilder.AppendLine("跳转自：" + download.Referrer);
				}
				stringBuilder.AppendLine("记录来源：" + download.Source + ((download.Time != "") ? (" · " + download.Time) : ""));
				stringBuilder.AppendLine();
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("【全部路径与占用空间】");
		foreach (PathEntry entry in r.Entries)
		{
			stringBuilder.AppendLine(string.Format("[{0}] {1}  ({2}){3}  → {4}", entry.Kind, entry.Path, entry.Exists ? Gfx.FormatSize(entry.Bytes) : "不存在", (entry.Note != "") ? ("  — " + entry.Note) : "", DeletionAdvisor.Label(entry.Advice) + ((entry.AdviceReason != "") ? ("：" + entry.AdviceReason) : "")));
		}
		if (r.RegEntries.Count > 0)
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("【注册表与启动项】");
			foreach (PathEntry regEntry in r.RegEntries)
			{
				string arg = (regEntry.IsRegValue ? (regEntry.Path + " → " + regEntry.RegValueName) : regEntry.Path);
				stringBuilder.AppendLine(string.Format("[{0}] {1}{2}", regEntry.Kind, arg, (regEntry.Note != "") ? ("  — " + regEntry.Note) : ""));
			}
		}
			if (r.Footprint != null && r.Footprint.Count > 0)
			{
				stringBuilder.AppendLine();
				stringBuilder.AppendLine("【它动了系统哪里】");
				foreach (FootprintItem fp in r.Footprint)
				{
					stringBuilder.AppendLine("[" + fp.Kind + "] " + fp.Name + ((fp.Detail != "") ? ("  —  " + fp.Detail) : ""));
				}
			}
		if (r.Timeline.Count > 0)
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("【时间线】");
			foreach (TimelineEvent item in r.Timeline)
			{
				stringBuilder.AppendLine(item.TimeText + "  " + item.Label);
			}
		}
		if (r.Warnings != "")
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("【提示】" + r.Warnings);
		}
		return stringBuilder.ToString();
	}

	private static string MdEscape(string s)
	{
		if (s == null)
		{
			return "";
		}
		return s.Replace("|", "\\|").Replace("\r", "").Replace("\n", " ");
	}

	public static string ReportMarkdown(AnalysisResult r)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("# 溯净 AppTrace · 分析报告");
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("- 生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
		stringBuilder.AppendLine("- 名称：**" + MdEscape(r.DisplayName) + "**");
		stringBuilder.AppendLine("- 类型：" + MdEscape(r.Category) + ((r.VersionText != "") ? (" · v" + MdEscape(r.VersionText)) : "") + ((r.Publisher != "") ? (" · " + MdEscape(r.Publisher)) : ""));
		stringBuilder.AppendLine("- 拖入路径：`" + r.InputPath + "`");
		if (r.ResolvedPath != r.InputPath)
		{
			stringBuilder.AppendLine("- 实际目标：`" + r.ResolvedPath + "`");
		}
		stringBuilder.AppendLine("- 相关路径合计占用：**" + Gfx.FormatSize(r.TotalBytes) + "**");
		stringBuilder.AppendLine("- 删除建议：**" + DeletionAdvisor.Label(r.TopAdvice) + "**" + ((r.TopAdviceReason != "") ? (" · " + MdEscape(r.TopAdviceReason)) : ""));
		if (r.FileSha256 != "")
		{
			stringBuilder.AppendLine("- SHA-256：`" + r.FileSha256 + "`");
		}
		if (r.SigSigned)
		{
			stringBuilder.AppendLine("- 数字签名：" + (r.SigTrusted ? "有效" : "无效 / 不受信任") + " · " + MdEscape(r.SigSigner) + " · " + r.SigNote);
		}
		else if (r.SigNote != "")
		{
			stringBuilder.AppendLine("- 数字签名：" + MdEscape(r.SigNote));
		}
		if (r.Lockers.Count > 0)
		{
			stringBuilder.AppendLine("- 当前占用进程：" + MdEscape(string.Join("、", r.Lockers.ToArray())));
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("## 下载来源");
		if (r.Downloads.Count == 0)
		{
			stringBuilder.AppendLine("未找到下载来源记录。");
		}
		else
		{
			foreach (DownloadInfo download in r.Downloads)
			{
				stringBuilder.AppendLine("- **" + MdEscape(download.Source) + "**" + ((download.Time != "") ? (" · " + download.Time) : ""));
				if (download.Url != "")
				{
					stringBuilder.AppendLine("  - 下载链接：" + download.Url);
				}
				if (download.Page != "")
				{
					stringBuilder.AppendLine("  - 来源页面：" + download.Page);
				}
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("## 全部路径与空间占用");
		stringBuilder.AppendLine("| 类型 | 路径 | 大小 | 删除建议 | 备注 |");
		stringBuilder.AppendLine("| --- | --- | ---: | --- | --- |");
		foreach (PathEntry entry in r.Entries)
		{
			stringBuilder.AppendLine("| " + MdEscape(entry.Kind) + " | `" + MdEscape(entry.Path) + "` | " + (entry.Exists ? Gfx.FormatSize(entry.Bytes) : "不存在") + " | " + DeletionAdvisor.Label(entry.Advice) + ((entry.AdviceReason != "") ? ("：" + MdEscape(entry.AdviceReason)) : "") + " | " + MdEscape(entry.Note) + " |");
		}
		if (r.RegEntries.Count > 0)
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("## 注册表、服务与计划任务");
			foreach (PathEntry regEntry in r.RegEntries)
			{
				string s = (regEntry.IsRegValue ? (regEntry.Path + " → " + regEntry.RegValueName) : regEntry.Path);
				stringBuilder.AppendLine("- [" + MdEscape(regEntry.Kind) + "] `" + MdEscape(s) + "`" + ((regEntry.Note != "") ? (" — " + MdEscape(regEntry.Note)) : ""));
			}
		}
			if (r.Footprint != null && r.Footprint.Count > 0)
			{
				stringBuilder.AppendLine();
				stringBuilder.AppendLine("【它动了系统哪里】");
				foreach (FootprintItem fp in r.Footprint)
				{
					stringBuilder.AppendLine("[" + fp.Kind + "] " + fp.Name + ((fp.Detail != "") ? ("  —  " + fp.Detail) : ""));
				}
			}
		if (r.Duplicates.Count > 0)
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("## 相同指纹的其他副本");
			foreach (string duplicate in r.Duplicates)
			{
				stringBuilder.AppendLine("- `" + duplicate + "`");
			}
		}
		if (r.Timeline.Count > 0)
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("## 时间线");
			foreach (TimelineEvent item in r.Timeline)
			{
				stringBuilder.AppendLine("- " + item.TimeText + "  " + MdEscape(item.Label));
			}
		}
		if (r.Warnings != "")
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("> 提示：" + MdEscape(r.Warnings));
		}
		return stringBuilder.ToString();
	}

	private static string H(string s)
	{
		if (s == null)
		{
			return "";
		}
		return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
			.Replace("\"", "&quot;");
	}

	private static string HtmlAdvice(AdviceLevel level)
	{
		string text = (level == AdviceLevel.Recommended) ? "#e08a1e" : ((level == AdviceLevel.Optional) ? "#169c92" : "#6b7688");
		return "<span class=\"tag\" style=\"background:" + text + "\">" + DeletionAdvisor.Label(level) + "</span>";
	}

	public static string ReportHtml(AnalysisResult r)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("<!DOCTYPE html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\">");
		stringBuilder.AppendLine("<title>溯净 AppTrace · " + H(r.DisplayName) + " 分析报告</title>");
		stringBuilder.AppendLine("<style>body{font-family:'Microsoft YaHei UI','Segoe UI',sans-serif;background:#f4f6fa;color:#1c202a;margin:0;padding:28px;line-height:1.55}main{max-width:980px;margin:0 auto;background:#fff;border:1px solid #d9e0ec;border-radius:14px;padding:26px 30px;box-shadow:0 6px 24px rgba(30,50,90,.08)}h1{font-size:22px;margin:0 0 4px;color:#1a3f8f}h2{font-size:16px;margin:26px 0 10px;padding-left:10px;border-left:4px solid #2d73f0}.meta{color:#586274;font-size:13px;margin-bottom:14px}.kv{display:grid;grid-template-columns:130px 1fr;gap:6px 14px;font-size:13.5px;margin:12px 0 6px}.kv b{color:#586274;font-weight:600}code{font-family:Consolas,monospace;background:#eef2f8;padding:1px 5px;border-radius:4px;font-size:12.5px;word-break:break-all}table{width:100%;border-collapse:collapse;font-size:13px}th,td{border-bottom:1px solid #e7ecf4;padding:7px 8px;text-align:left;vertical-align:top}th{background:#f4f7fc;color:#586274;font-weight:600}td.num{text-align:right;white-space:nowrap}.tag{display:inline-block;background:#2d73f0;color:#fff;border-radius:10px;padding:1px 9px;font-size:12px;white-space:nowrap}.warn{background:#fff6e8;border:1px solid #f0c98a;border-radius:8px;padding:8px 12px;margin-top:12px;color:#8a5a12}.links a{color:#1f63d6;word-break:break-all}.muted{color:#7a8597;font-size:12px;margin-top:22px}</style></head><body><main>");
		stringBuilder.AppendLine("<h1>溯净 AppTrace · 分析报告</h1>");
		stringBuilder.AppendLine("<div class=\"meta\">生成时间：" + H(DateTime.Now.ToString("yyyy-MM-dd HH:mm")) + "</div>");
		stringBuilder.AppendLine("<div class=\"kv\">");
		stringBuilder.AppendLine("<b>名称</b><span>" + H(r.DisplayName) + ((r.VersionText != "") ? (" · v" + H(r.VersionText)) : "") + ((r.Publisher != "") ? (" · " + H(r.Publisher)) : "") + "</span>");
		stringBuilder.AppendLine("<b>类型</b><span>" + H(r.Category) + "</span>");
		stringBuilder.AppendLine("<b>拖入路径</b><span><code>" + H(r.InputPath) + "</code></span>");
		if (r.ResolvedPath != r.InputPath)
		{
			stringBuilder.AppendLine("<b>实际目标</b><span><code>" + H(r.ResolvedPath) + "</code></span>");
		}
		stringBuilder.AppendLine("<b>合计占用</b><span><b style=\"color:#1f63d6;font-size:16px\">" + Gfx.FormatSize(r.TotalBytes) + "</b></span>");
		stringBuilder.AppendLine("<b>删除建议</b><span>" + HtmlAdvice(r.TopAdvice) + " " + H(r.TopAdviceReason) + "</span>");
		if (r.FileSha256 != "")
		{
			stringBuilder.AppendLine("<b>SHA-256</b><span><code>" + r.FileSha256 + "</code></span>");
		}
		if (r.SigSigned)
		{
			stringBuilder.AppendLine("<b>数字签名</b><span>" + (r.SigTrusted ? "有效" : "无效 / 不受信任") + " · " + H(r.SigSigner) + " · " + H(r.SigNote) + "</span>");
		}
		else if (r.SigNote != "")
		{
			stringBuilder.AppendLine("<b>数字签名</b><span>" + H(r.SigNote) + "</span>");
		}
		if (r.Lockers.Count > 0)
		{
			stringBuilder.AppendLine("<b>占用进程</b><span>" + H(string.Join("、", r.Lockers.ToArray())) + "</span>");
		}
		stringBuilder.AppendLine("</div>");
		stringBuilder.AppendLine("<h2>下载来源</h2>");
		if (r.Downloads.Count == 0)
		{
			stringBuilder.AppendLine("<p class=\"muted\">未找到下载来源记录。</p>");
		}
		else
		{
			stringBuilder.AppendLine("<div class=\"links\">");
			foreach (DownloadInfo download in r.Downloads)
			{
				stringBuilder.AppendLine("<p><b>" + H(download.Source) + "</b>" + ((download.Time != "") ? (" · " + H(download.Time)) : "") + "<br>");
				if (download.Url != "")
				{
					stringBuilder.AppendLine("下载链接：<a href=\"" + H(download.Url) + "\">" + H(download.Url) + "</a><br>");
				}
				if (download.Page != "")
				{
					stringBuilder.AppendLine("来源页面：<a href=\"" + H(download.Page) + "\">" + H(download.Page) + "</a>");
				}
				stringBuilder.AppendLine("</p>");
			}
			stringBuilder.AppendLine("</div>");
		}
		stringBuilder.AppendLine("<h2>全部路径与空间占用</h2><table><tr><th>类型</th><th>路径</th><th class=\"num\">大小</th><th>删除建议</th><th>备注</th></tr>");
		foreach (PathEntry entry in r.Entries)
		{
			stringBuilder.AppendLine("<tr><td><span class=\"tag\">" + H(entry.Kind) + "</span></td><td><code>" + H(entry.Path) + "</code></td><td class=\"num\">" + (entry.Exists ? Gfx.FormatSize(entry.Bytes) : "不存在") + "</td><td>" + HtmlAdvice(entry.Advice) + ((entry.AdviceReason != "") ? ("<div class=\"muted\" style=\"margin:2px 0 0\">" + H(entry.AdviceReason) + "</div>") : "") + "</td><td>" + H(entry.Note) + "</td></tr>");
		}
		stringBuilder.AppendLine("</table>");
		if (r.RegEntries.Count > 0)
		{
			stringBuilder.AppendLine("<h2>注册表、服务与计划任务</h2><table><tr><th>类型</th><th>位置</th><th>备注</th></tr>");
			foreach (PathEntry regEntry in r.RegEntries)
			{
				string s = (regEntry.IsRegValue ? (regEntry.Path + " → " + regEntry.RegValueName) : regEntry.Path);
				stringBuilder.AppendLine("<tr><td><span class=\"tag\">" + H(regEntry.Kind) + "</span></td><td><code>" + H(s) + "</code></td><td>" + H(regEntry.Note) + "</td></tr>");
			}
			stringBuilder.AppendLine("</table>");
		}
		if (r.Duplicates.Count > 0)
		{
			stringBuilder.AppendLine("<h2>相同指纹的其他副本</h2><ul>");
			foreach (string duplicate in r.Duplicates)
			{
				stringBuilder.AppendLine("<li><code>" + H(duplicate) + "</code></li>");
			}
			stringBuilder.AppendLine("</ul>");
		}
		if (r.Timeline.Count > 0)
		{
			stringBuilder.AppendLine("<h2>时间线</h2><table><tr><th>时间</th><th>事件</th></tr>");
			foreach (TimelineEvent item in r.Timeline)
			{
				stringBuilder.AppendLine("<tr><td style=\"white-space:nowrap\">" + H(item.TimeText) + "</td><td>" + H(item.Label) + "</td></tr>");
			}
			stringBuilder.AppendLine("</table>");
		}
		if (r.Warnings != "")
		{
			stringBuilder.AppendLine("<div class=\"warn\">" + H(r.Warnings) + "</div>");
		}
		stringBuilder.AppendLine("<div class=\"muted\">由 溯净 AppTrace 生成 · 本地只读分析 · 不联网 · 不上传</div></main></body></html>");
		return stringBuilder.ToString();
	}

	public static string BatchText(List<AnalysisResult> list)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("溯净 AppTrace · 批量占用排行");
		stringBuilder.AppendLine("生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
		stringBuilder.AppendLine("共 " + list.Count + " 项");
		stringBuilder.AppendLine();
		long num = 0L;
		foreach (AnalysisResult item in list)
		{
			num += item.TotalBytes;
		}
		stringBuilder.AppendLine("合计占用：" + Gfx.FormatSize(num));
		stringBuilder.AppendLine();
		int num2 = 1;
		foreach (AnalysisResult item2 in list)
		{
			stringBuilder.AppendLine($"{num2}. {item2.DisplayName}  —  {Gfx.FormatSize(item2.TotalBytes)}  [{item2.Category}]  {item2.InputPath}");
			num2++;
		}
		return stringBuilder.ToString();
	}

	public static string FormatResults(List<string> lines, out int okCount, out int failCount)
	{
		return FormatResults(lines, out okCount, out failCount, out _);
	}

	public static string FormatResults(List<string> lines, out int okCount, out int failCount, out int skippedCount)
	{
		okCount = 0;
		failCount = 0;
		skippedCount = 0;
		StringBuilder stringBuilder = new StringBuilder();
		foreach (string line in lines)
		{
			string[] array = line.Split('\t');
			if (array.Length >= 3)
			{
				string status = array[0];
				string type = array[1];
				string text = array[2];
				if (status == "OK")
				{
					okCount++;
					stringBuilder.AppendLine((type == "B") ? ("✓ 已移入回收站  " + text) : ("✓ 已处理  " + text));
					continue;
				}
				string text2 = ((array.Length > 3) ? array[3] : "未知错误");
				if (status == "SKIP")
				{
					skippedCount++;
					stringBuilder.AppendLine("↷ 已跳过  " + text);
					stringBuilder.AppendLine("      原因：" + text2);
				}
				else
				{
					failCount++;
					stringBuilder.AppendLine("✗ 失败    " + text);
					stringBuilder.AppendLine("      原因：" + text2);
				}
			}
		}
		if (skippedCount > 0)
		{
			stringBuilder.AppendLine("已跳过 " + skippedCount + " 项");
		}
		if (stringBuilder.Length == 0)
		{
			stringBuilder.Append("（没有执行任何删除操作）");
		}
		return stringBuilder.ToString();
	}
}
