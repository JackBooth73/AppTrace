using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace AppTrace;

public class FootprintItem
{
	public string Kind = "";

	public string Name = "";

	public string Detail = "";

	public string Target = "";
}

/// <summary>“它动了系统哪里”：从分析结果与资源管理器中汇总开机自启、服务、计划任务、右键菜单痕迹。</summary>
public static class SystemFootprint
{
	private static readonly string[] ShellRoots = new string[7]
	{
		"*\\shellex\\ContextMenuHandlers",
		"Directory\\shellex\\ContextMenuHandlers",
		"Directory\\Background\\shellex\\ContextMenuHandlers",
		"Folder\\shellex\\ContextMenuHandlers",
		"AllFilesystemObjects\\shellex\\ContextMenuHandlers",
		"Drive\\shellex\\ContextMenuHandlers",
		"\\shellex\\ContextMenuHandlers"
	};

	public static void Build(AnalysisResult r)
	{
		if (r == null)
		{
			return;
		}
		r.Footprint = new List<FootprintItem>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			foreach (PathEntry regEntry in r.RegEntries)
			{
				string text = regEntry.Kind;
				string kind = "";
				string name = "";
				string detail = "";
				string target = "";
				if (text == "开机启动项")
				{
					kind = "开机自启";
					name = (regEntry.IsRegValue ? regEntry.RegValueName : Path.GetFileName(regEntry.Path));
					detail = regEntry.Note;
					target = (regEntry.IsRegValue ? (regEntry.Path + " → " + regEntry.RegValueName) : regEntry.Path);
				}
				else if (text == "系统服务")
				{
					kind = "系统服务";
					name = regEntry.ObjectName;
					detail = regEntry.Note;
					target = "服务 " + regEntry.ObjectName;
				}
				else if (text == "计划任务")
				{
					kind = "计划任务";
					name = regEntry.ObjectName;
					detail = regEntry.Note;
					target = "计划任务 " + regEntry.ObjectName;
				}
				if (kind != "" && hashSet.Add(kind + "|" + target))
				{
					r.Footprint.Add(new FootprintItem
					{
						Kind = kind,
						Name = name,
						Detail = detail,
						Target = target
					});
				}
			}
			foreach (PathEntry entry in r.Entries)
			{
				if (entry.Kind == "开机启动项" && hashSet.Add("开机自启|" + entry.Path))
				{
					r.Footprint.Add(new FootprintItem
					{
						Kind = "开机自启",
						Name = Path.GetFileName(entry.Path),
						Detail = ((entry.Note != "") ? (entry.Note + " · ") : "") + entry.Path,
						Target = entry.Path
					});
				}
			}
		}
		catch
		{
		}
		try
		{
			ScanShellExtensions(r, hashSet);
		}
		catch
		{
		}
	}

	private static void ScanShellExtensions(AnalysisResult r, HashSet<string> seen)
	{
		string text = "";
		try
		{
			if (!string.IsNullOrEmpty(r.InstallLocationFromReg))
			{
				text = Analyzer.NormPathSafe(r.InstallLocationFromReg);
			}
			if (text.Length <= 6 && !r.IsDir && !string.IsNullOrEmpty(r.ResolvedPath))
			{
				string directoryName = Path.GetDirectoryName(r.ResolvedPath);
				if (!string.IsNullOrEmpty(directoryName))
				{
					text = Analyzer.NormPathSafe(directoryName);
				}
			}
		}
		catch
		{
			return;
		}
		if (text.Length <= 6 || text.StartsWith("c:\\windows", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		string nameLow = Path.GetFileName(r.ResolvedPath ?? "").ToLowerInvariant();
		try
		{
			using RegistryKey registryKey = Registry.ClassesRoot;
			if (registryKey == null)
			{
				return;
			}
			foreach (string text2 in ShellRoots)
			{
				try
				{
					using RegistryKey registryKey2 = registryKey.OpenSubKey(text2);
					if (registryKey2 == null)
					{
						continue;
					}
					foreach (string subKeyName in registryKey2.GetSubKeyNames())
					{
						string text3 = "";
						try
						{
							using RegistryKey registryKey3 = registryKey2.OpenSubKey(subKeyName);
							object value = ((registryKey3 != null) ? registryKey3.GetValue("") : null);
							text3 = ((value != null) ? value.ToString().Trim() : "");
						}
						catch
						{
						}
						string text4 = "";
						if (text3.StartsWith("{", StringComparison.Ordinal))
						{
							try
							{
								using RegistryKey registryKey4 = registryKey.OpenSubKey("CLSID\\" + text3 + "\\InprocServer32");
								object value2 = ((registryKey4 != null) ? registryKey4.GetValue("") : null);
								text4 = ((value2 != null) ? Environment.ExpandEnvironmentVariables(value2.ToString().Trim().Trim('"')) : "");
							}
							catch
							{
							}
						}
						if (text4 == "")
						{
							continue;
						}
						string text5 = Analyzer.NormPathSafe(text4);
						bool flag = text5.StartsWith(text + "\\", StringComparison.Ordinal) || text5 == text;
						if (!flag && text5.IndexOf("\\" + nameLow + "\\", StringComparison.Ordinal) >= 0)
						{
							flag = true;
						}
						if (flag && seen.Add("右键菜单|" + text3 + "|" + text5))
						{
							r.Footprint.Add(new FootprintItem
							{
								Kind = "右键菜单",
								Name = subKeyName,
								Detail = text4,
								Target = "HKCR\\CLSID\\" + text3 + "\\InprocServer32 → " + text4
							});
						}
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
}