using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AppTrace;

public static class ExtraScanner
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

	private static string ExpandCmd(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		try
		{
			return Environment.ExpandEnvironmentVariables(s).Replace("\\SystemRoot\\", Environment.GetEnvironmentVariable("SystemRoot") + "\\");
		}
		catch
		{
			return s;
		}
	}

	public static void ScanSystemEntries(AnalysisResult r, string targetLow, string exeDirLow, bool isDir, bool allowDirMatch)
	{
		try
		{
			using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services");
			if (registryKey != null)
			{
				string[] subKeyNames = registryKey.GetSubKeyNames();
				string[] array = subKeyNames;
				foreach (string text in array)
				{
					try
					{
						using RegistryKey registryKey2 = registryKey.OpenSubKey(text);
						if (registryKey2 == null)
						{
							continue;
						}
						string text2 = ExpandCmd(ReadStr(registryKey2, "ImagePath"));
						if (!(text2 == ""))
						{
							string text3 = Analyzer.NormPathSafe(text2.Replace("\"", ""));
							bool flag = false;
							if (targetLow.Length > 3 && text3.IndexOf(targetLow, StringComparison.Ordinal) >= 0)
							{
								flag = true;
							}
							else if (allowDirMatch && exeDirLow.Length > 6 && text3.IndexOf(exeDirLow, StringComparison.Ordinal) >= 0)
							{
								flag = true;
							}
							if (flag)
							{
								string text4 = ReadStr(registryKey2, "DisplayName");
								string path = "服务：" + text + ((text4 != "" && text4 != text) ? ("（" + text4 + "）") : "");
								r.RegEntries.Add(new PathEntry
								{
									Kind = "系统服务",
									Path = path,
									Note = text2,
									IsService = true,
									ObjectName = text,
									IsRegistry = false,
									Deletable = true
								});
							}
						}
					}
					catch
					{
					}
				}
			}
		}
		catch
		{
		}
		try
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
			string text5 = Path.Combine(folderPath, "System32\\Tasks");
			if (!Directory.Exists(text5))
			{
				return;
			}
			List<string> list = new List<string>();
			CollectTaskFiles(text5, 2, list);
			foreach (string item in list)
			{
				if (r.RegEntries.Count > 60)
				{
					break;
				}
				try
				{
					string text6 = File.ReadAllText(item, Encoding.Unicode);
					if (text6.Length == 0)
					{
						continue;
					}
					string text7 = text6.ToLowerInvariant();
					bool flag2 = false;
					if (targetLow.Length > 3 && text7.IndexOf(targetLow, StringComparison.Ordinal) >= 0)
					{
						flag2 = true;
					}
					else if (allowDirMatch && exeDirLow.Length > 6 && text7.IndexOf(exeDirLow, StringComparison.Ordinal) >= 0)
					{
						flag2 = true;
					}
					if (!flag2)
					{
						continue;
					}
					string text8 = item.Substring(text5.Length).TrimStart('\\');
					string text9 = "\\" + text8;
					string text10 = "";
					Match match = Regex.Match(text6, "<Command>(.*?)</Command>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
					if (match.Success)
					{
						text10 = match.Groups[1].Value.Trim();
					}
					string text11 = "";
					Match match2 = Regex.Match(text6, "<Arguments>(.*?)</Arguments>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
					if (match2.Success)
					{
						text11 = match2.Groups[1].Value.Trim();
					}
					string text12 = (text10 + ((text11 != "") ? (" " + text11) : "")).Trim();
					if (text12.Length > 180)
					{
						text12 = text12.Substring(0, 178) + "…";
					}
					bool flag3 = false;
					foreach (PathEntry regEntry in r.RegEntries)
					{
						if (regEntry.IsTask && regEntry.ObjectName == text9)
						{
							flag3 = true;
							break;
						}
					}
					if (!flag3)
					{
						r.RegEntries.Add(new PathEntry
						{
							Kind = "计划任务",
							Path = "计划任务：" + text9,
							Note = ((text12 != "") ? text12 : "任务计划程序中的任务"),
							IsTask = true,
							ObjectName = text9,
							IsRegistry = false,
							Deletable = true
						});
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
	}

	private static void CollectTaskFiles(string dir, int depth, List<string> list)
	{
		if (depth <= 0 || list.Count > 1200)
		{
			return;
		}
		try
		{
			string[] files = Directory.GetFiles(dir);
			foreach (string item in files)
			{
				list.Add(item);
			}
			string[] directories = Directory.GetDirectories(dir);
			foreach (string dir2 in directories)
			{
				CollectTaskFiles(dir2, depth - 1, list);
			}
		}
		catch
		{
		}
	}
}
