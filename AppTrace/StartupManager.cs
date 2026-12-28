using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AppTrace;

public class StartupItem
{
	public string Kind = "";

	public string Name = "";

	public string Command = "";

	public string Location = "";

	public string ValueName = "";

	public bool Enabled = true;

	public bool System;

	public string Scope = "";
}

/// <summary>启动项 / 服务 / 计划任务 管理器：查看、禁用、启用、删除（带系统组件安全标识）。</summary>
public static class StartupManager
{
	private class RunDef
	{
		public RegistryHive Hive;

		public string SubKey;

		public bool Once;

		public RunDef(RegistryHive hive, string subKey, bool once)
		{
			Hive = hive;
			SubKey = subKey;
			Once = once;
		}
	}

	private static readonly RunDef[] RunDefs = new RunDef[6]
	{
		new RunDef(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\Run", once: false),
		new RunDef(RegistryHive.CurrentUser, "Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce", once: true),
		new RunDef(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run", once: false),
		new RunDef(RegistryHive.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\RunOnce", once: true),
		new RunDef(RegistryHive.LocalMachine, "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Run", once: false),
		new RunDef(RegistryHive.LocalMachine, "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\RunOnce", once: true)
	};

	private const string BackupSubKey = "Software\\AppTrace\\DisabledStartup";

	private const string SvcPrevSubKey = "Software\\AppTrace\\SvcPrevStart";

	public static List<StartupItem> Scan()
	{
		List<StartupItem> list = new List<StartupItem>();
		ScanStartup(list);
		ScanServices(list);
		ScanTasks(list);
		return list;
	}

	private static string HiveName(RegistryHive hive)
	{
		return (hive == RegistryHive.CurrentUser) ? "HKEY_CURRENT_USER" : "HKEY_LOCAL_MACHINE";
	}

	private static string Expand(string cmd)
	{
		try
		{
			return Environment.ExpandEnvironmentVariables((cmd ?? "").Trim());
		}
		catch
		{
			return cmd ?? "";
		}
	}

	private static bool LooksSystem(string command)
	{
		string text = Expand(command).ToLowerInvariant();
		if (text.IndexOf("\\windows\\", StringComparison.Ordinal) >= 0 || text.IndexOf("\\windows\\system32", StringComparison.Ordinal) >= 0)
		{
			return true;
		}
		if (text.StartsWith("c:\\windows", StringComparison.Ordinal))
		{
			return true;
		}
		if (text.IndexOf("%systemroot%", StringComparison.Ordinal) >= 0)
		{
			return true;
		}
		return false;
	}

	private static void AddRunItems(List<StartupItem> list, HashSet<string> seen)
	{
		foreach (RunDef runDef in RunDefs)
		{
			try
			{
				using RegistryKey registryKey = RegistryKey.OpenBaseKey(runDef.Hive, RegistryView.Registry64);
				using RegistryKey registryKey2 = registryKey.OpenSubKey(runDef.SubKey);
				if (registryKey2 == null)
				{
					continue;
				}
				string[] valueNames = registryKey2.GetValueNames();
				foreach (string text in valueNames)
				{
					if (string.IsNullOrEmpty(text))
					{
						continue;
					}
					string text2 = "";
					try
					{
						text2 = (registryKey2.GetValue(text) as string) ?? "";
					}
					catch
					{
					}
					string location = HiveName(runDef.Hive) + "\\" + runDef.SubKey;
					StartupItem item = new StartupItem
					{
						Kind = "启动项",
						Name = text + (runDef.Once ? "（仅一次）" : ""),
						Command = text2,
						Location = location,
						ValueName = text,
						Enabled = true,
						System = LooksSystem(text2),
						Scope = ((runDef.Hive == RegistryHive.CurrentUser) ? "当前用户" : "所有用户")
					};
					if (seen.Add("run|" + location + "|" + text))
					{
						list.Add(item);
					}
				}
			}
			catch
			{
			}
		}
		try
		{
			using RegistryKey registryKey3 = Registry.CurrentUser.OpenSubKey(BackupSubKey);
			if (registryKey3 != null)
			{
				string[] valueNames2 = registryKey3.GetValueNames();
				foreach (string text3 in valueNames2)
				{
					int num = text3.IndexOf('|');
					if (num <= 0)
					{
						continue;
					}
					string text4 = text3.Substring(0, num);
					string valueName = text3.Substring(num + 1);
					string text5 = (registryKey3.GetValue(text3) as string) ?? "";
					if (seen.Add("run|" + text4 + "|" + valueName))
					{
						list.Add(new StartupItem
						{
							Kind = "启动项",
							Name = valueName,
							Command = text5,
							Location = text4,
							ValueName = valueName,
							Enabled = false,
							System = LooksSystem(text5),
							Scope = (text4.StartsWith("HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase) ? "当前用户" : "所有用户")
						});
					}
				}
			}
		}
		catch
		{
		}
		string[] array = new string[2] { Environment.GetFolderPath(Environment.SpecialFolder.Startup), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup) };
		foreach (string text6 in array)
		{
			if (string.IsNullOrEmpty(text6) || !Directory.Exists(text6))
			{
				continue;
			}
			string[] files = Directory.GetFiles(text6);
			foreach (string text7 in files)
			{
				string fileName = Path.GetFileName(text7);
				if (fileName.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
				{
					if (seen.Add("lnk|" + text7))
					{
						list.Add(new StartupItem
						{
							Kind = "启动项",
							Name = Path.GetFileNameWithoutExtension(fileName),
							Command = text7,
							Location = text7,
							ValueName = "",
							Enabled = true,
							System = false,
							Scope = "启动文件夹"
						});
					}
				}
				else if (fileName.EndsWith(".lnk.disabled", StringComparison.OrdinalIgnoreCase))
				{
					string text8 = text7.Substring(0, text7.Length - 9);
					if (seen.Add("lnk|" + text8))
					{
						list.Add(new StartupItem
						{
							Kind = "启动项",
							Name = Path.GetFileNameWithoutExtension(text8),
							Command = text8,
							Location = text8,
							ValueName = "",
							Enabled = false,
							System = false,
							Scope = "启动文件夹"
						});
					}
				}
			}
		}
	}

	private static void ScanStartup(List<StartupItem> list)
	{
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		AddRunItems(list, seen);
	}

	private static void ScanServices(List<StartupItem> list)
	{
		try
		{
			using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
			using RegistryKey registryKey2 = registryKey.OpenSubKey("SYSTEM\\CurrentControlSet\\Services");
			if (registryKey2 == null)
			{
				return;
			}
			string[] subKeyNames = registryKey2.GetSubKeyNames();
			foreach (string text in subKeyNames)
			{
				try
				{
					using RegistryKey registryKey3 = registryKey2.OpenSubKey(text);
					if (registryKey3 == null)
					{
						continue;
					}
					object value = registryKey3.GetValue("Type");
					int num = ((value is int) ? (int)value : 0);
					if ((num & 0x30) == 0)
					{
						continue;
					}
					string text2 = (registryKey3.GetValue("ImagePath") as string) ?? "";
					if (text2 == "")
					{
						continue;
					}
					string text3 = (registryKey3.GetValue("DisplayName") as string) ?? "";
					if (text3.StartsWith("@", StringComparison.Ordinal))
					{
						text3 = "";
					}
					object value2 = registryKey3.GetValue("Start");
					int num2 = ((value2 is int) ? (int)value2 : 3);
					list.Add(new StartupItem
					{
						Kind = "服务",
						Name = ((text3 != "") ? (text3 + "  ·  " + text) : text),
						Command = text2,
						Location = "HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Services\\" + text,
						ValueName = text,
						Enabled = num2 != 4,
						System = (LooksSystem(text2) || num2 == 0 || num2 == 1),
						Scope = "系统服务"
					});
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

	private static void ScanTasks(List<StartupItem> list)
	{
		try
		{
			string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32\\Tasks");
			if (!Directory.Exists(text))
			{
				return;
			}
			List<string> list2 = new List<string>();
			CollectFiles(text, 4, list2);
			foreach (string item in list2)
			{
				try
				{
					FileInfo fileInfo = new FileInfo(item);
					if (fileInfo.Length > 1500000 || fileInfo.Length < 40)
					{
						continue;
					}
					string text2 = File.ReadAllText(item, Encoding.Unicode);
					if (text2.IndexOf("<Task", StringComparison.OrdinalIgnoreCase) < 0)
					{
						text2 = File.ReadAllText(item);
					}
					string text3 = "";
					Match match = Regex.Match(text2, "<Command>(.*?)</Command>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
					if (match.Success)
					{
						text3 = match.Groups[1].Value.Trim();
					}
					string text4 = "";
					Match match2 = Regex.Match(text2, "<Arguments>(.*?)</Arguments>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
					if (match2.Success)
					{
						text4 = match2.Groups[1].Value.Trim();
					}
					string text5 = (text3 + ((text4 != "") ? (" " + text4) : "")).Trim();
					string text6 = "\\" + item.Substring(text.Length).TrimStart('\\');
					bool system = text6.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase);
					bool flag = !Regex.IsMatch(text2, "<Enabled>\\s*false\\s*</Enabled>", RegexOptions.IgnoreCase);
					list.Add(new StartupItem
					{
						Kind = "计划任务",
						Name = text6,
						Command = ((text5 != "") ? text5 : "（未读取到执行命令）"),
						Location = item,
						ValueName = text6,
						Enabled = flag,
						System = system,
						Scope = (system ? "系统任务" : "用户任务")
					});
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

	private static void CollectFiles(string dir, int depth, List<string> acc)
	{
		if (depth <= 0 || acc.Count > 2500)
		{
			return;
		}
		try
		{
			acc.AddRange(Directory.GetFiles(dir));
			foreach (string item in Directory.GetDirectories(dir))
			{
				CollectFiles(item, depth - 1, acc);
			}
		}
		catch
		{
		}
	}

	private static bool RunTool(string exe, string args, bool elevate, int timeoutMs, out string message)
	{
		message = "";
		try
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(exe, args);
			if (elevate)
			{
				processStartInfo.UseShellExecute = true;
				processStartInfo.Verb = "runas";
				processStartInfo.WindowStyle = ProcessWindowStyle.Hidden;
			}
			else
			{
				processStartInfo.UseShellExecute = false;
				processStartInfo.CreateNoWindow = true;
			}
			using Process process = Process.Start(processStartInfo);
			if (process == null)
			{
				message = "无法启动 " + exe;
				return false;
			}
			if (!process.WaitForExit(timeoutMs))
			{
				try
				{
					process.Kill();
					process.WaitForExit();
				}
				catch
				{
				}
				message = "操作超时";
				return false;
			}
			if (process.ExitCode == 0)
			{
				return true;
			}
			message = ((process.ExitCode == 1223) ? "已取消管理员授权" : ("命令返回错误码 " + process.ExitCode));
			return false;
		}
		catch (System.ComponentModel.Win32Exception ex)
		{
			message = ((ex.NativeErrorCode == 1223) ? "已取消管理员授权" : ex.Message);
			return false;
		}
		catch (Exception ex2)
		{
			message = ex2.Message;
			return false;
		}
	}

	private static bool AdminNeeded(bool ok, string msg)
	{
		return false;
	}

	private static int ReadServiceStart(string name)
	{
		return TryReadServiceStart(name, out int start) ? start : 3;
	}

	private static bool TryReadServiceStart(string name, out int start)
	{
		start = 3;
		try
		{
			using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
			using RegistryKey registryKey2 = registryKey.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\" + name);
			if (registryKey2 == null || !(registryKey2.GetValue("Start") is int value))
			{
				return false;
			}
			start = value;
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static bool DeleteServiceBackup(string name)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(SvcPrevSubKey, writable: true);
			registryKey?.DeleteValue(name, throwOnMissingValue: false);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static void SetServiceStart(string name, int start)
	{
		string text = ((start == 2) ? "auto" : ((start == 3) ? "demand" : "disabled"));
		string message = "";
		try
		{
			using RegistryKey registryKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
			using RegistryKey registryKey2 = registryKey.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\" + name, writable: true);
			if (registryKey2 != null)
			{
				registryKey2.SetValue("Start", start, RegistryValueKind.DWord);
				return;
			}
		}
		catch
		{
		}
		RunTool(Path.Combine(Environment.SystemDirectory, "sc.exe"), "config \"" + name + "\" start= " + text, elevate: !Cleaner.IsAdmin(), 20000, out message);
	}

	public static bool Disable(StartupItem item, out string message)
	{
		message = "";
		try
		{
			if (item.Kind == "服务")
			{
				if (!TryReadServiceStart(item.ValueName, out int num))
				{
					message = "无法读取服务当前启动类型，未修改该服务";
					return false;
				}
				if (num == 4)
				{
					return true;
				}
				bool backupSaved = false;
				try
				{
					using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey(SvcPrevSubKey);
					if (registryKey != null)
					{
						registryKey.SetValue(item.ValueName, num.ToString());
						backupSaved = true;
					}
				}
				catch
				{
				}
				if (!backupSaved)
				{
					message = "保存原始服务启动类型失败，未禁用该服务";
					return false;
				}
				SetServiceStart(item.ValueName, 4);
				if (TryReadServiceStart(item.ValueName, out int currentStart) && currentStart == 4)
				{
					return true;
				}
				message = ((message != "") ? message : "禁用失败（可能需要管理员权限，请右键以管理员身份运行溯净）");
				return false;
			}
			if (item.Kind == "计划任务")
			{
				string exe = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
				bool flag = RunTool(exe, "/Change /TN \"" + item.ValueName + "\" /DISABLE", !Cleaner.IsAdmin(), 20000, out message);
				if (!flag && !Cleaner.IsAdmin())
				{
					flag = RunTool(exe, "/Change /TN \"" + item.ValueName + "\" /DISABLE", true, 30000, out message);
				}
				return flag;
			}
			if (item.Kind == "启动项")
			{
				if (item.ValueName == "")
				{
					string text = item.Location;
					string text2 = text + ".disabled";
					if (File.Exists(text))
					{
						try
						{
							File.Move(text, text2);
							return true;
						}
						catch (Exception ex)
						{
							message = ex.Message;
							return false;
						}
					}
					return true;
				}
				return DisableRunValue(item, out message);
			}
			message = "未知类型";
			return false;
		}
		catch (Exception ex2)
		{
			message = ex2.Message;
			return false;
		}
	}

	private static bool WriteBackup(string keyPath, string valueName, string command)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey(BackupSubKey);
			registryKey.SetValue(keyPath + "|" + valueName, command ?? "", RegistryValueKind.String);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static bool DeleteBackup(string keyPath, string valueName)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(BackupSubKey, writable: true);
			registryKey?.DeleteValue(keyPath + "|" + valueName, throwOnMissingValue: false);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static bool DisableRunValue(StartupItem item, out string message)
	{
		message = "";
		bool flag = item.Location.StartsWith("HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase);
		try
		{
			using RegistryKey registryKey = RegistryKey.OpenBaseKey((flag ? RegistryHive.CurrentUser : RegistryHive.LocalMachine), RegistryView.Registry64);
			using RegistryKey registryKey2 = registryKey.OpenSubKey(item.Location.Substring(item.Location.IndexOf('\\') + 1), writable: true);
			if (registryKey2 == null)
			{
				message = "找不到注册表启动项";
				return false;
			}
			object value = registryKey2.GetValue(item.ValueName);
			string text = ((value != null) ? value.ToString() : item.Command);
			if (!WriteBackup(item.Location, item.ValueName, text))
			{
				message = "写入禁用备份失败";
				return false;
			}
			registryKey2.DeleteValue(item.ValueName, throwOnMissingValue: false);
			if (registryKey2.GetValue(item.ValueName) == null)
			{
				return true;
			}
			DeleteBackup(item.Location, item.ValueName);
			message = "删除启动值失败";
		}
		catch (UnauthorizedAccessException)
		{
			if (flag)
			{
				message = "没有权限修改该启动项";
				return false;
			}
			if (!WriteBackup(item.Location, item.ValueName, item.Command))
			{
				message = "写入禁用备份失败";
				return false;
			}
			string sub = item.Location.Substring(item.Location.IndexOf('\\') + 1);
			bool flag2 = RunTool(Path.Combine(Environment.SystemDirectory, "reg.exe"), "delete \"" + item.Location + "\" /v \"" + item.ValueName + "\" /f", elevate: true, 30000, out message);
			if (!flag2)
			{
				DeleteBackup(item.Location, item.ValueName);
			}
			return flag2;
		}
		catch (Exception ex)
		{
			message = ex.Message;
		}
		return false;
	}

	public static bool Enable(StartupItem item, out string message)
	{
		message = "";
		try
		{
			if (item.Kind == "服务")
			{
				int start = 3;
				try
				{
					using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(SvcPrevSubKey);
					if (registryKey != null && int.TryParse(registryKey.GetValue(item.ValueName) as string, out var result) && result >= 0 && result <= 3)
					{
						start = result;
					}
				}
				catch
				{
				}
				if (!TryReadServiceStart(item.ValueName, out _))
				{
					message = "找不到服务或无法读取服务启动类型";
					return false;
				}
				SetServiceStart(item.ValueName, start);
				if (TryReadServiceStart(item.ValueName, out int currentStart) && currentStart == start)
				{
					DeleteServiceBackup(item.ValueName);
					return true;
				}
				message = ((message != "") ? message : "启用失败（可能需要管理员权限）");
				return false;
			}
			if (item.Kind == "计划任务")
			{
				string exe = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
				bool flag = RunTool(exe, "/Change /TN \"" + item.ValueName + "\" /ENABLE", !Cleaner.IsAdmin(), 20000, out message);
				if (!flag && !Cleaner.IsAdmin())
				{
					flag = RunTool(exe, "/Change /TN \"" + item.ValueName + "\" /ENABLE", true, 30000, out message);
				}
				return flag;
			}
			if (item.Kind == "启动项")
			{
				if (item.ValueName == "")
				{
					string text = item.Location + ".disabled";
					if (File.Exists(text))
					{
						try
						{
							File.Move(text, item.Location);
							return true;
						}
						catch (Exception ex)
						{
							message = ex.Message;
							return false;
						}
					}
					return true;
				}
				bool flag2 = item.Location.StartsWith("HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase);
				try
				{
					using RegistryKey registryKey2 = RegistryKey.OpenBaseKey((flag2 ? RegistryHive.CurrentUser : RegistryHive.LocalMachine), RegistryView.Registry64);
					using RegistryKey registryKey3 = registryKey2.OpenSubKey(item.Location.Substring(item.Location.IndexOf('\\') + 1), writable: true);
					if (registryKey3 == null)
					{
						message = "找不到注册表启动项";
						return false;
					}
					registryKey3.SetValue(item.ValueName, item.Command, RegistryValueKind.String);
					DeleteBackup(item.Location, item.ValueName);
					return true;
				}
				catch (UnauthorizedAccessException)
				{
					bool flag3 = RunTool(Path.Combine(Environment.SystemDirectory, "reg.exe"), "add \"" + item.Location + "\" /v \"" + item.ValueName + "\" /t REG_SZ /d \"" + item.Command.Replace("\"", "\\\"") + "\" /f", elevate: true, 30000, out message);
					if (flag3)
					{
						DeleteBackup(item.Location, item.ValueName);
					}
					return flag3;
				}
			}
			message = "未知类型";
			return false;
		}
		catch (Exception ex2)
		{
			message = ex2.Message;
			return false;
		}
	}

	public static bool Delete(StartupItem item, out string message)
	{
		message = "";
		if (item.System)
		{
			message = "系统组件受保护，已禁止删除（可改为禁用）";
			return false;
		}
		try
		{
			if (item.Kind == "服务")
			{
				string exe = Path.Combine(Environment.SystemDirectory, "sc.exe");
				bool flag = RunTool(exe, "stop \"" + item.ValueName + "\"", !Cleaner.IsAdmin(), 12000, out message);
				flag = RunTool(exe, "delete \"" + item.ValueName + "\"", !Cleaner.IsAdmin(), 15000, out message);
				if (!flag && !Cleaner.IsAdmin())
				{
					flag = RunTool(exe, "delete \"" + item.ValueName + "\"", true, 30000, out message);
				}
				return flag;
			}
			if (item.Kind == "计划任务")
			{
				string exe2 = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
				bool flag2 = RunTool(exe2, "/Delete /TN \"" + item.ValueName + "\" /F", !Cleaner.IsAdmin(), 20000, out message);
				if (!flag2 && !Cleaner.IsAdmin())
				{
					flag2 = RunTool(exe2, "/Delete /TN \"" + item.ValueName + "\" /F", true, 30000, out message);
				}
				return flag2;
			}
			if (item.Kind == "启动项")
			{
				if (item.ValueName == "")
				{
					string path = (item.Enabled ? item.Location : (item.Location + ".disabled"));
					if (File.Exists(path))
					{
						File.Delete(path);
					}
					return true;
				}
				bool flag3 = item.Location.StartsWith("HKEY_CURRENT_USER", StringComparison.OrdinalIgnoreCase);
				try
				{
					using RegistryKey registryKey = RegistryKey.OpenBaseKey((flag3 ? RegistryHive.CurrentUser : RegistryHive.LocalMachine), RegistryView.Registry64);
					using RegistryKey registryKey2 = registryKey.OpenSubKey(item.Location.Substring(item.Location.IndexOf('\\') + 1), writable: true);
					if (registryKey2 != null)
					{
						registryKey2.DeleteValue(item.ValueName, throwOnMissingValue: false);
						if (registryKey2.GetValue(item.ValueName) == null)
						{
							DeleteBackup(item.Location, item.ValueName);
							return true;
						}
					}
				}
				catch (UnauthorizedAccessException)
				{
				}
				bool flag4 = RunTool(Path.Combine(Environment.SystemDirectory, "reg.exe"), "delete \"" + item.Location + "\" /v \"" + item.ValueName + "\" /f", true, 30000, out message);
				if (flag4)
				{
					DeleteBackup(item.Location, item.ValueName);
				}
				return flag4;
			}
			message = "未知类型";
			return false;
		}
		catch (Exception ex)
		{
			message = ex.Message;
			return false;
		}
	}
}
