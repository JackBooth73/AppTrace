using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AppTrace;

public static class InstalledApps
{
	private static string ReadStr(RegistryKey k, string name)
	{
		try
		{
			object value = k.GetValue(name);
			return (value == null) ? "" : value.ToString().Trim();
		}
		catch
		{
			return "";
		}
	}

	private static long ReadSizeKb(RegistryKey k)
	{
		try
		{
			object value = k.GetValue("EstimatedSize");
			if (value == null)
			{
				return 0L;
			}
			if (value is int)
			{
				return (long)(int)value * 1024L;
			}
			if (long.TryParse(value.ToString(), out var result))
			{
				return result * 1024;
			}
		}
		catch
		{
		}
		return 0L;
	}

	private static string ExeFromCommand(string cmd)
	{
		if (string.IsNullOrEmpty(cmd))
		{
			return "";
		}
		cmd = cmd.Trim();
		try
		{
			cmd = Environment.ExpandEnvironmentVariables(cmd);
		}
		catch
		{
		}
		if (cmd.StartsWith("\""))
		{
			int num = cmd.IndexOf('"', 1);
			if (num > 1)
			{
				return cmd.Substring(1, num - 1);
			}
		}
		Match match = Regex.Match(cmd, "^(.+?\\.(?:exe|bat|cmd|msi))", RegexOptions.IgnoreCase);
		if (match.Success)
		{
			return match.Groups[1].Value.Trim().Trim('"');
		}
		return "";
	}

	private static string FormatDate(string s)
	{
		if (string.IsNullOrEmpty(s) || s.Length != 8)
		{
			return s ?? "";
		}
		if ((s.IndexOf("19") == 0 || s.IndexOf("20") == 0) && (s.StartsWith("19") || s.StartsWith("20")))
		{
			return s.Substring(0, 4) + "-" + s.Substring(4, 2) + "-" + s.Substring(6, 2);
		}
		return s;
	}

	public static List<InstalledApp> Scan()
	{
		List<InstalledApp> list = new List<InstalledApp>();
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, long> dirCache = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
		Stopwatch sizeBudget = Stopwatch.StartNew();
		ScanHive(RegistryHive.CurrentUser, RegistryView.Registry64, "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall", list, seen, dirCache, sizeBudget);
		ScanHive(RegistryHive.LocalMachine, RegistryView.Registry64, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall", list, seen, dirCache, sizeBudget);
		ScanHive(RegistryHive.LocalMachine, RegistryView.Registry32, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall", list, seen, dirCache, sizeBudget);
		list.Sort((InstalledApp a, InstalledApp b) =>
		{
			if (a.Residual != b.Residual)
			{
				if (!a.Residual)
				{
					return 1;
				}
				return -1;
			}
			int num = b.EstimatedBytes.CompareTo(a.EstimatedBytes);
			return (num != 0) ? num : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
		});
		return list;
	}

	private static void ScanHive(RegistryHive hive, RegistryView view, string subpath, List<InstalledApp> list, HashSet<string> seen, Dictionary<string, long> dirCache, Stopwatch sizeBudget)
	{
		try
		{
			using RegistryKey registryKey = RegistryKey.OpenBaseKey(hive, view);
			using RegistryKey registryKey2 = registryKey.OpenSubKey(subpath);
			if (registryKey2 == null)
			{
				return;
			}
			string[] subKeyNames = registryKey2.GetSubKeyNames();
			foreach (string name in subKeyNames)
			{
				try
				{
					using RegistryKey registryKey3 = registryKey2.OpenSubKey(name);
					if (registryKey3 == null || ReadStr(registryKey3, "SystemComponent") == "1" || ReadStr(registryKey3, "ParentKeyName") != "")
					{
						continue;
					}
					string text = ReadStr(registryKey3, "DisplayName");
					if (text == "")
					{
						continue;
					}
					string text2 = ReadStr(registryKey3, "ReleaseType");
					if (text2.IndexOf("Update", StringComparison.OrdinalIgnoreCase) >= 0 || text2.IndexOf("Hotfix", StringComparison.OrdinalIgnoreCase) >= 0 || text.StartsWith("Update for", StringComparison.OrdinalIgnoreCase) || text.StartsWith("Security Update", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					string name2 = registryKey3.Name;
					if (seen.Contains(name2))
					{
						continue;
					}
					seen.Add(name2);
					InstalledApp installedApp = new InstalledApp();
					installedApp.Name = text;
					installedApp.Version = ReadStr(registryKey3, "DisplayVersion");
					installedApp.Publisher = ReadStr(registryKey3, "Publisher");
					installedApp.InstallDate = FormatDate(ReadStr(registryKey3, "InstallDate"));
					installedApp.EstimatedBytes = ReadSizeKb(registryKey3);
					installedApp.InstallLocation = Analyzer.TrimSlash(ReadStr(registryKey3, "InstallLocation").Trim('"'));
					installedApp.UninstallString = ReadStr(registryKey3, "UninstallString");
					installedApp.QuietUninstallString = ReadStr(registryKey3, "QuietUninstallString");
					installedApp.DisplayIcon = ReadStr(registryKey3, "DisplayIcon");
					installedApp.KeyPath = name2;
					string text3 = ExeFromCommand(installedApp.UninstallString);
					if (text3.Length > 3 && text3.ToLowerInvariant().EndsWith(".exe") && text3.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) < 0 && !File.Exists(text3))
					{
						installedApp.Residual = true;
						installedApp.ResidualReason = "卸载程序缺失";
					}
					if (installedApp.InstallLocation.Length > 3 && Directory.Exists(installedApp.InstallLocation))
					{
						if (installedApp.EstimatedBytes == 0 && sizeBudget.ElapsedMilliseconds < 2500)
						{
							if (!dirCache.TryGetValue(installedApp.InstallLocation, out var value))
							{
								int budgetMs = (int)Math.Max(50L, Math.Min(250L, 2500 - sizeBudget.ElapsedMilliseconds));
								value = BoundedDirSize(installedApp.InstallLocation, budgetMs);
								dirCache[installedApp.InstallLocation] = value;
							}
							installedApp.EstimatedBytes = value;
						}
					}
					else if (installedApp.InstallLocation.Length > 3 && !installedApp.Residual)
					{
						installedApp.Residual = true;
						installedApp.ResidualReason = "安装目录不存在";
					}
					if (installedApp.InstallLocation.Length > 3 && Directory.Exists(installedApp.InstallLocation))
					{
						installedApp.TargetPath = installedApp.InstallLocation;
					}
					else if (text3.Length > 3 && File.Exists(text3))
					{
						installedApp.TargetPath = text3;
					}
					else
					{
						string text4 = ParseIcon(installedApp.DisplayIcon);
						if (text4.Length > 3 && File.Exists(text4))
						{
							installedApp.TargetPath = text4;
						}
					}
					if (installedApp.TargetPath == "" && installedApp.InstallLocation != "")
					{
						installedApp.TargetPath = installedApp.InstallLocation;
					}
					list.Add(installedApp);
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
	}

	private static long BoundedDirSize(string dir, int budgetMs)
	{
		try
		{
			string text = dir.ToLowerInvariant().TrimEnd('\\');
			if (text.IndexOf("\\steamapps\\") >= 0 || text.EndsWith("\\steamapps"))
			{
				return 0L;
			}
			string text2 = (Path.GetPathRoot(dir) ?? "").TrimEnd('\\');
			if (text == text2.ToLowerInvariant())
			{
				return 0L;
			}
			string[] array = new string[7]
			{
				Environment.GetFolderPath(Environment.SpecialFolder.Windows),
				Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
				Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
				Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
				Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
				Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
				Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
			};
			for (int i = 0; i < array.Length; i++)
			{
				if (!string.IsNullOrEmpty(array[i]) && text == array[i].ToLowerInvariant().TrimEnd('\\'))
				{
					return 0L;
				}
			}
			Stopwatch stopwatch = Stopwatch.StartNew();
			long num = 0L;
			Stack<string> stack = new Stack<string>();
			stack.Push(dir);
			while (stack.Count > 0)
			{
				if (stopwatch.ElapsedMilliseconds > budgetMs)
				{
					return 0L;
				}
				string path = stack.Pop();
				string[] array2;
				try
				{
					array2 = Directory.GetFiles(path);
				}
				catch
				{
					array2 = new string[0];
				}
				for (int j = 0; j < array2.Length; j++)
				{
					try
					{
						num += new FileInfo(array2[j]).Length;
					}
					catch
					{
					}
				}
				string[] array3;
				try
				{
					array3 = Directory.GetDirectories(path);
				}
				catch
				{
					array3 = new string[0];
				}
				for (int k = 0; k < array3.Length; k++)
				{
					try
					{
						FileAttributes attributes = File.GetAttributes(array3[k]);
						if ((attributes & FileAttributes.ReparsePoint) == 0)
						{
							stack.Push(array3[k]);
						}
					}
					catch
					{
					}
				}
				if (stopwatch.ElapsedMilliseconds > budgetMs)
				{
					return 0L;
				}
			}
			return num;
		}
		catch
		{
			return 0L;
		}
	}

	private static string ParseIcon(string displayIcon)
	{
		if (string.IsNullOrEmpty(displayIcon))
		{
			return "";
		}
		string text = displayIcon.Trim();
		int num = text.LastIndexOf(',');
		if (num > 2)
		{
			text = text.Substring(0, num);
		}
		text = text.Trim().Trim('"');
		try
		{
			text = Environment.ExpandEnvironmentVariables(text);
		}
		catch
		{
		}
		return text;
	}
}
