using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AppTrace;

public class QuarantineEntry
{
	public string Id = "";

	public DateTime Time;

	public string AppName = "";

	public string RegDirName = "";

	public List<string> RegItems = new List<string>();

	public List<string> Files = new List<string>();

	public string RecordFile = "";

	public bool HasRecord;

	public int RegFileCount;

	public bool IsRecord => HasRecord;
}

/// <summary>隔离区：注册表备份、操作记录（可还原/回滚）与过期清理。</summary>
public static class QuarantineStore
{
	public static string BaseDir => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "隔离区");

	public static string RecordDir => Path.Combine(BaseDir, "记录");

	private static string San(string s)
	{
		return (s ?? "").Replace("\r", " ").Replace("\n", " ");
	}

	private static DateTime ParseStamp(string name)
	{
		Match match = Regex.Match(name ?? "", @"^(?:注册表备份|操作)_(\d{8}_\d{6})(?:-\d+)?(?:\.txt)?$");
		return match.Success && DateTime.TryParseExact(match.Groups[1].Value, "yyyyMMdd_HHmmss",
			System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime date)
			? date : DateTime.MaxValue;
	}

	private static bool IsSafeBackupDirectory(string name)
	{
		try
		{
			if (!Regex.IsMatch(name ?? "", @"^注册表备份_\d{8}_\d{6}(?:-\d+)?$") || ParseStamp(name) == DateTime.MaxValue)
				return false;
			string dir = Path.Combine(BaseDir, name);
			for (string p = dir; !string.IsNullOrEmpty(p); p = Path.GetDirectoryName(p))
				if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0) return false;
			foreach (string entry in Directory.EnumerateFileSystemEntries(dir))
			{
				FileAttributes attr = File.GetAttributes(entry);
				if ((attr & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0) return false;
				if (!Path.GetFileName(entry).Equals("备份说明.txt", StringComparison.OrdinalIgnoreCase) &&
					!Path.GetExtension(entry).Equals(".reg", StringComparison.OrdinalIgnoreCase)) return false;
			}
			return true;
		}
		catch { return false; }
	}

	private static bool IsSafeRecordFile(string path)
	{
		try
		{
			string name = Path.GetFileName(path);
			if (!Regex.IsMatch(name, @"^操作_\d{8}_\d{6}(?:-\d+)?\.txt$") || ParseStamp(name) == DateTime.MaxValue) return false;
			for (string p = Path.GetFullPath(path); !string.IsNullOrEmpty(p); p = Path.GetDirectoryName(p))
				if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0) return false;
			return true;
		}
		catch { return false; }
	}

	public static string WriteRecord(string appName, string regBackupDir, List<string> files)
	{
		try
		{
			Directory.CreateDirectory(RecordDir);
			DateTime now = DateTime.Now;
			string recordName = "操作_" + now.ToString("yyyyMMdd_HHmmss");
			string text = Path.Combine(RecordDir, recordName + ".txt");
			for (int suffix = 1; File.Exists(text) || Directory.Exists(text); suffix++)
			{
				text = Path.Combine(RecordDir, recordName + "-" + suffix + ".txt");
			}
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("time=" + now.ToString("yyyy-MM-dd HH:mm:ss"));
			stringBuilder.AppendLine("app=" + San(appName));
			stringBuilder.AppendLine("regdir=" + ((string.IsNullOrEmpty(regBackupDir)) ? "" : Path.GetFileName(regBackupDir)));
			if (files != null)
			{
				foreach (string file in files)
				{
					if (!string.IsNullOrEmpty(file))
					{
						stringBuilder.AppendLine("file=" + San(file));
					}
				}
			}
			File.WriteAllText(text, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			return text;
		}
		catch
		{
			return "";
		}
	}

	private static void ReadRegItems(string dir, List<string> items)
	{
		try
		{
			string path = Path.Combine(dir, "备份说明.txt");
			if (!File.Exists(path))
			{
				return;
			}
			foreach (string text in File.ReadAllLines(path, Encoding.UTF8))
			{
				string t = text.Trim();
				if (t.StartsWith("HKEY_", StringComparison.OrdinalIgnoreCase) || t.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase) || t.StartsWith("HKCU", StringComparison.OrdinalIgnoreCase) || t.StartsWith("HKCR", StringComparison.OrdinalIgnoreCase))
				{
					items.Add(t);
				}
			}
		}
		catch
		{
		}
	}

	private static int CountRegFiles(string dir)
	{
		try
		{
			return (Directory.Exists(dir) ? Directory.GetFiles(dir, "*.reg").Length : 0);
		}
		catch
		{
			return 0;
		}
	}

	public static List<QuarantineEntry> List()
	{
		List<QuarantineEntry> list = new List<QuarantineEntry>();
		HashSet<string> usedReg = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			if (Directory.Exists(RecordDir))
			{
				string[] files = Directory.GetFiles(RecordDir, "操作_*.txt");
				foreach (string text in files)
				{
					try
					{
						QuarantineEntry quarantineEntry = new QuarantineEntry
						{
							Id = Path.GetFileNameWithoutExtension(text),
							RecordFile = text,
							HasRecord = true
						};
						foreach (string text2 in File.ReadAllLines(text, Encoding.UTF8))
						{
							int num = text2.IndexOf('=');
							if (num <= 0)
							{
								continue;
							}
							string key = text2.Substring(0, num).Trim().ToLowerInvariant();
							string val = text2.Substring(num + 1).Trim();
							switch (key)
							{
							case "time":
								if (DateTime.TryParse(val, out var result))
								{
									quarantineEntry.Time = result;
								}
								break;
							case "app":
								quarantineEntry.AppName = val;
								break;
							case "regdir":
								quarantineEntry.RegDirName = val;
								break;
							case "file":
								if (val.Length > 0)
								{
									quarantineEntry.Files.Add(val);
								}
								break;
							}
						}
						if (quarantineEntry.Time == default(DateTime))
						{
							quarantineEntry.Time = ParseStamp(Path.GetFileName(text));
						}
					if (quarantineEntry.RegDirName != "" && !IsSafeBackupDirectory(quarantineEntry.RegDirName))
						quarantineEntry.RegDirName = "";
					if (quarantineEntry.RegDirName != "")
						{
							string text3 = Path.Combine(BaseDir, quarantineEntry.RegDirName);
							quarantineEntry.RegFileCount = CountRegFiles(text3);
							ReadRegItems(text3, quarantineEntry.RegItems);
							usedReg.Add(quarantineEntry.RegDirName);
						}
						list.Add(quarantineEntry);
					}
					catch
					{
					}
				}
			}
			if (Directory.Exists(BaseDir))
			{
				string[] directories = Directory.GetDirectories(BaseDir, "注册表备份_*");
				foreach (string text4 in directories)
				{
					string fileName = Path.GetFileName(text4);
					if (usedReg.Contains(fileName))
					{
						continue;
					}
					QuarantineEntry quarantineEntry2 = new QuarantineEntry
					{
						Id = fileName,
						RegDirName = fileName,
						Time = ParseStamp(fileName),
						RegFileCount = CountRegFiles(text4),
						AppName = "（旧记录）"
					};
					ReadRegItems(text4, quarantineEntry2.RegItems);
					list.Add(quarantineEntry2);
				}
			}
		}
		catch
		{
		}
		list.Sort((QuarantineEntry a, QuarantineEntry b) => b.Time.CompareTo(a.Time));
		return list;
	}

	public static string RestoreRegistry(QuarantineEntry e, out int ok, out int fail)
	{
		ok = 0;
		fail = 0;
		if (e == null || !IsSafeBackupDirectory(e.RegDirName))
		{
			return "备份目录无效或包含无法验证的内容";
		}
		string text = Path.Combine(BaseDir, e.RegDirName);
		if (!Directory.Exists(text))
		{
			return "找不到注册表备份文件夹：" + text;
		}
		string[] files = Directory.GetFiles(text, "*.reg");
		if (files.Length == 0)
		{
			return "该备份里没有 .reg 文件";
		}
		string exe = Path.Combine(Environment.SystemDirectory, "reg.exe");
		foreach (string text2 in files)
		{
			try
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(exe, "import \"" + text2 + "\"");
				processStartInfo.UseShellExecute = false;
				processStartInfo.CreateNoWindow = true;
				using Process process = Process.Start(processStartInfo);
				if (process == null)
				{
					fail++;
					continue;
				}
				if (!process.WaitForExit(10000))
				{
					try
					{
						process.Kill();
						process.WaitForExit();
					}
					catch
					{
					}
					fail++;
					continue;
				}
				if (process.ExitCode == 0)
				{
					ok++;
				}
				else
				{
					fail++;
				}
				try
				{
					process.Kill();
				}
				catch
				{
				}
			}
			catch
			{
				fail++;
			}
		}
		if (fail > 0 && !Cleaner.IsAdmin())
		{
			return "注册表已还原 " + ok + " 个，失败 " + fail + " 个（部分项位于 HKLM，需要以管理员身份运行溯净再还原）";
		}
		return "注册表已还原 " + ok + " 个" + ((fail > 0) ? ("，失败 " + fail + " 个") : "");
	}

	public static string Undo(QuarantineEntry e, out int restoredFiles, out int totalFiles, out int okReg, out int failReg)
	{
		restoredFiles = 0;
		totalFiles = 0;
		okReg = 0;
		failReg = 0;
		if (e == null)
		{
			return "没有可撤销的记录";
		}
		StringBuilder stringBuilder = new StringBuilder();
		if (!string.IsNullOrEmpty(e.RegDirName))
		{
			string text = RestoreRegistry(e, out okReg, out failReg);
			if (text != "")
			{
				stringBuilder.AppendLine(text);
			}
		}
		if (e.Files.Count > 0)
		{
			totalFiles = e.Files.Count;
			int reportedFailures = 0;
			foreach (string file in e.Files)
			{
				if (RecycleRestorer.TryRestore(file, out string message))
				{
					restoredFiles++;
				}
				else if (reportedFailures < 3)
				{
					stringBuilder.AppendLine(Path.GetFileName(file) + "：" + message);
					reportedFailures++;
				}
			}
			stringBuilder.AppendLine("文件已从回收站恢复 " + restoredFiles + " / " + totalFiles + " 个");
		}
		return stringBuilder.ToString().Trim();
	}

	public static int CleanupOld(int days)
	{
		int num = 0;
		DateTime dateTime = DateTime.Now.AddDays(-days);
		try
		{
			if (Directory.Exists(BaseDir))
			{
				foreach (string item in Directory.GetDirectories(BaseDir, "注册表备份_*"))
				{
					string fileName = Path.GetFileName(item);
					if (IsSafeBackupDirectory(fileName) && ParseStamp(fileName) < dateTime)
					{
						try
						{
							Directory.Delete(item, recursive: true);
							num++;
						}
						catch
						{
						}
					}
				}
			}
			if (Directory.Exists(RecordDir))
			{
				foreach (string item2 in Directory.GetFiles(RecordDir, "操作_*.txt"))
				{
					if (IsSafeRecordFile(item2) && File.GetLastWriteTime(item2) < dateTime)
					{
						try
						{
							File.Delete(item2);
							num++;
						}
						catch
						{
						}
					}
				}
			}
		}
		catch
		{
		}
		return num;
	}

	public static long DirSize(string dir)
	{
		long num = 0L;
		try
		{
			foreach (FileInfo file in new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories))
			{
				num += file.Length;
			}
		}
		catch
		{
		}
		return num;
	}
}
