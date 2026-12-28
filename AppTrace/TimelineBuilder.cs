using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace AppTrace;

public static class TimelineBuilder
{
	private static bool Valid(DateTime dt)
	{
		if (dt.Year >= 1995)
		{
			return dt.Year <= 2100;
		}
		return false;
	}

	private static void Add(List<TimelineEvent> list, DateTime dt, string label)
	{
		if (Valid(dt))
		{
			TimelineEvent timelineEvent = new TimelineEvent();
			timelineEvent.When = dt;
			timelineEvent.TimeText = dt.ToString("yyyy-MM-dd HH:mm");
			timelineEvent.Label = label;
			list.Add(timelineEvent);
		}
	}

	public static void Build(AnalysisResult r, string target, bool isDir)
	{
		List<TimelineEvent> list = new List<TimelineEvent>();
		try
		{
			if (isDir)
			{
				Add(list, Directory.GetCreationTime(target), "文件夹创建时间");
				Add(list, Directory.GetLastWriteTime(target), "文件夹最后修改时间");
			}
			else
			{
				Add(list, File.GetCreationTime(target), "程序文件创建时间（通常是下载或安装时间）");
				Add(list, File.GetLastWriteTime(target), "程序文件最后修改时间");
			}
		}
		catch
		{
		}
		if (r.InstallDateFromReg != "")
		{
			try
			{
				DateTime dt = DateTime.ParseExact(r.InstallDateFromReg, "yyyyMMdd", CultureInfo.InvariantCulture);
				Add(list, dt, "注册表登记的安装日期（仅日期）");
			}
			catch
			{
			}
		}
		foreach (DownloadInfo download in r.Downloads)
		{
			if (!string.IsNullOrEmpty(download.Time) && DateTime.TryParse(download.Time, out var result))
			{
				Add(list, result, "下载记录时间 · " + download.Source);
			}
		}
		int num = 0;
		foreach (PathEntry entry in r.Entries)
		{
			if (num >= 6)
			{
				break;
			}
			if (!entry.Exists || entry.Nested || entry.IsRegistry || entry.IsService || entry.IsTask || (entry.Kind != "快捷方式" && entry.Kind != "用户数据" && entry.Kind != "开始菜单" && entry.Kind != "开机启动项"))
			{
				continue;
			}
			try
			{
				DateTime dt2 = (entry.IsDir ? Directory.GetCreationTime(entry.Path) : File.GetCreationTime(entry.Path));
				if (Valid(dt2))
				{
					string text = ((entry.Path.Length > 48) ? ("…" + entry.Path.Substring(entry.Path.Length - 46)) : entry.Path);
					Add(list, dt2, entry.Kind + " 创建时间：" + text);
					num++;
				}
			}
			catch
			{
			}
		}
		list.Sort((TimelineEvent a, TimelineEvent b) => b.When.CompareTo(a.When));
		if (list.Count > 16)
		{
			list = list.GetRange(0, 16);
		}
		r.Timeline = list;
	}
}
