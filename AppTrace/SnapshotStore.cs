using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AppTrace;

public class SnapshotRow
{
	public string Name = "";

	public string Path = "";

	public long Bytes;

	public bool IsDir;
}

public class SnapshotInfo
{
	public string FilePath = "";

	public string Folder = "";

	public DateTime Time;

	public long TotalBytes;

	public List<SnapshotRow> Rows = new List<SnapshotRow>();
}

/// <summary>磁盘增长监控：为文件夹保存占用快照并对比两次快照之间的增长。</summary>
public static class SnapshotStore
{
	public static string Dir => Path.Combine(Settings.DataDir, "快照");

	private static string Norm(string p)
	{
		try
		{
			return Path.GetFullPath(p).TrimEnd('\\').ToLowerInvariant();
		}
		catch
		{
			return (p ?? "").ToLowerInvariant();
		}
	}

	public static string Save(DiskUsageEntry current)
	{
		try
		{
			if (current == null || !current.IsDirectory)
			{
				return "";
			}
			Directory.CreateDirectory(Dir);
			DateTime now = DateTime.Now;
			string text = Norm(current.Path);
			int num = 17;
			for (int i = 0; i < text.Length; i++)
			{
				num = num * 31 + text[i];
			}
			string fileName = "快照_" + now.ToString("yyyyMMdd_HHmmss") + "_" + (num & 0xFFFFFF).ToString("x6") + ".txt";
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("folder\t" + current.Path);
			stringBuilder.AppendLine("time\t" + now.ToString("yyyy-MM-dd HH:mm:ss"));
			stringBuilder.AppendLine("total\t" + current.Size);
			foreach (DiskUsageEntry child in current.Children)
			{
				stringBuilder.Append("row\t").Append(child.Size).Append('\t').Append(child.IsDirectory ? "1" : "0").Append('\t').Append((child.Name ?? "").Replace('\t', ' ')).Append('\t').AppendLine((child.Path ?? "").Replace('\t', ' '));
			}
			string path = System.IO.Path.Combine(Dir, fileName);
			File.WriteAllText(path, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			return path;
		}
		catch
		{
			return "";
		}
	}

	public static List<SnapshotInfo> List(string folder)
	{
		List<SnapshotInfo> list = new List<SnapshotInfo>();
		try
		{
			if (!Directory.Exists(Dir))
			{
				return list;
			}
			string want = Norm(folder);
			foreach (string text in Directory.GetFiles(Dir, "快照_*.txt"))
			{
				try
				{
					SnapshotInfo snapshotInfo = new SnapshotInfo
					{
						FilePath = text
					};
					foreach (string text2 in File.ReadAllLines(text, Encoding.UTF8))
					{
						string[] array = text2.Split('\t');
						if (array.Length < 2)
						{
							continue;
						}
						switch (array[0])
						{
						case "folder":
							snapshotInfo.Folder = array[1];
							break;
						case "time":
							DateTime.TryParse(array[1], out snapshotInfo.Time);
							break;
						case "total":
							long.TryParse(array[1], out snapshotInfo.TotalBytes);
							break;
						case "row":
							if (array.Length >= 5)
							{
								SnapshotRow snapshotRow = new SnapshotRow();
								long.TryParse(array[1], out snapshotRow.Bytes);
								snapshotRow.IsDir = array[2] == "1";
								snapshotRow.Name = array[3];
								snapshotRow.Path = array[4];
								snapshotInfo.Rows.Add(snapshotRow);
							}
							break;
						}
					}
					if (snapshotInfo.Time == default(DateTime))
					{
						snapshotInfo.Time = File.GetLastWriteTime(text);
					}
					if (Norm(snapshotInfo.Folder) == want)
					{
						list.Add(snapshotInfo);
					}
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		list.Sort((SnapshotInfo a, SnapshotInfo b) => b.Time.CompareTo(a.Time));
		return list;
	}

	public static string DeleteAll(string folder)
	{
		int num = 0;
		foreach (SnapshotInfo item in List(folder))
		{
			try
			{
				File.Delete(item.FilePath);
				num++;
			}
			catch
			{
			}
		}
		return (num > 0) ? ("已删除该文件夹的 " + num + " 个快照") : "没有可删除的快照";
	}

	private static string Signed(long delta)
	{
		return ((delta >= 0) ? "+" : "-") + Gfx.FormatSize(Math.Abs(delta));
	}

	public static string BuildReport(string folder)
	{
		StringBuilder stringBuilder = new StringBuilder();
		List<SnapshotInfo> list = List(folder);
		stringBuilder.AppendLine("文件夹：" + folder);
		stringBuilder.AppendLine();
		if (list.Count == 0)
		{
			stringBuilder.AppendLine("还没有为这个文件夹记录过快照。");
			stringBuilder.AppendLine();
			stringBuilder.AppendLine("操作建议：");
			stringBuilder.AppendLine("1. 点击下方「记录快照」保存当前各子文件夹 / 文件的大小；");
			stringBuilder.AppendLine("2. 过几天（或清理前后）再记录一次；");
			stringBuilder.AppendLine("3. 回到这里即可看到「谁长大了多少」的对比结果。");
			return stringBuilder.ToString();
		}
		stringBuilder.AppendLine("历史快照（共 " + list.Count + " 次，最多显示最近 8 次）：");
		for (int i = 0; i < list.Count && i < 8; i++)
		{
			SnapshotInfo snapshotInfo = list[i];
			stringBuilder.AppendLine("  · " + snapshotInfo.Time.ToString("yyyy-MM-dd HH:mm:ss") + "    合计 " + Gfx.FormatSize(snapshotInfo.TotalBytes) + " · " + snapshotInfo.Rows.Count + " 个入口");
		}
		stringBuilder.AppendLine();
		SnapshotInfo snapshotInfo2 = list[0];
		if (list.Count == 1)
		{
			stringBuilder.AppendLine("目前只有 1 次快照，以下是当前占用最大的前 8 项（再记录一次即可对比增长）：");
			for (int j = 0; j < snapshotInfo2.Rows.Count && j < 8; j++)
			{
				SnapshotRow snapshotRow = snapshotInfo2.Rows[j];
				stringBuilder.AppendLine("  " + snapshotRow.Name + "    " + Gfx.FormatSize(snapshotRow.Bytes));
			}
			return stringBuilder.ToString();
		}
		SnapshotInfo snapshotInfo3 = list[1];
		long num = snapshotInfo2.TotalBytes - snapshotInfo3.TotalBytes;
		stringBuilder.AppendLine("对比：" + snapshotInfo3.Time.ToString("MM-dd HH:mm") + " → " + snapshotInfo2.Time.ToString("MM-dd HH:mm"));
		double num2 = ((snapshotInfo3.TotalBytes > 0) ? ((double)num / (double)snapshotInfo3.TotalBytes * 100.0) : 0.0);
		stringBuilder.AppendLine("总占用：" + Gfx.FormatSize(snapshotInfo3.TotalBytes) + " → " + Gfx.FormatSize(snapshotInfo2.TotalBytes) + "    变化 " + Signed(num) + "（" + ((num >= 0) ? "+" : "") + num2.ToString("0.0") + "%）");
		stringBuilder.AppendLine();
		Dictionary<string, SnapshotRow> dictionary = new Dictionary<string, SnapshotRow>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, SnapshotRow> dictionary2 = new Dictionary<string, SnapshotRow>(StringComparer.OrdinalIgnoreCase);
		foreach (SnapshotRow row in snapshotInfo3.Rows)
		{
			dictionary2[row.Path] = row;
		}
		foreach (SnapshotRow row2 in snapshotInfo2.Rows)
		{
			dictionary[row2.Path] = row2;
		}
		List<KeyValuePair<SnapshotRow, long>> list2 = new List<KeyValuePair<SnapshotRow, long>>();
		List<KeyValuePair<SnapshotRow, long>> list3 = new List<KeyValuePair<SnapshotRow, long>>();
		foreach (SnapshotRow row3 in snapshotInfo2.Rows)
		{
			long num3 = (dictionary2.TryGetValue(row3.Path, out var value) ? value.Bytes : 0L);
			long num4 = row3.Bytes - num3;
			if (num4 > 0)
			{
				list2.Add(new KeyValuePair<SnapshotRow, long>(row3, num4));
			}
			else if (num4 < 0)
			{
				list3.Add(new KeyValuePair<SnapshotRow, long>(row3, num4));
			}
		}
		list2.Sort((KeyValuePair<SnapshotRow, long> a, KeyValuePair<SnapshotRow, long> b) => b.Value.CompareTo(a.Value));
		list3.Sort((KeyValuePair<SnapshotRow, long> a, KeyValuePair<SnapshotRow, long> b) => a.Value.CompareTo(b.Value));
		stringBuilder.AppendLine("【增长最多】");
		if (list2.Count == 0)
		{
			stringBuilder.AppendLine("  （没有增长的条目）");
		}
		else
		{
			for (int k = 0; k < list2.Count && k < 12; k++)
			{
				SnapshotRow key = list2[k].Key;
				long num5 = (dictionary2.TryGetValue(key.Path, out var value2) ? value2.Bytes : 0L);
				stringBuilder.AppendLine("  + " + Gfx.FormatSize(list2[k].Value) + "    " + key.Name + "    (" + Gfx.FormatSize(num5) + " → " + Gfx.FormatSize(key.Bytes) + ")");
				if (num5 == 0L)
				{
					stringBuilder.AppendLine("      （新增项目）");
				}
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("【减少最多】");
		if (list3.Count == 0)
		{
			stringBuilder.AppendLine("  （没有减少的条目）");
		}
		else
		{
			for (int l = 0; l < list3.Count && l < 12; l++)
			{
				SnapshotRow key2 = list3[l].Key;
				long num6 = (dictionary2.TryGetValue(key2.Path, out var value3) ? value3.Bytes : 0L);
				stringBuilder.AppendLine("  - " + Gfx.FormatSize(Math.Abs(list3[l].Value)) + "    " + key2.Name + "    (" + Gfx.FormatSize(num6) + " → " + Gfx.FormatSize(key2.Bytes) + ")");
			}
		}
		stringBuilder.AppendLine();
		stringBuilder.AppendLine("【消失的项目】");
		bool flag = false;
		foreach (SnapshotRow row4 in snapshotInfo3.Rows)
		{
			if (!dictionary.ContainsKey(row4.Path))
			{
				stringBuilder.AppendLine("  - " + row4.Name + "（原 " + Gfx.FormatSize(row4.Bytes) + "）");
				flag = true;
			}
		}
		if (!flag)
		{
			stringBuilder.AppendLine("  （无）");
		}
		return stringBuilder.ToString();
	}
}