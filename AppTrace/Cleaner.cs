using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AppTrace;

public static class Cleaner
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct SHFILEOPSTRUCT
	{
		public IntPtr hwnd;

		public uint wFunc;

		public string pFrom;

		public string pTo;

		public ushort fFlags;

		[MarshalAs(UnmanagedType.Bool)]
		public bool fAnyOperationsAborted;

		public IntPtr hNameMappings;

		public string lpszProgressTitle;
	}

	private const StringComparison OIC = StringComparison.OrdinalIgnoreCase;

	private static HashSet<string> _danger;

	private static readonly string[] CriticalProc = new string[26]
	{
		"system", "idle", "csrss", "wininit", "services", "lsass", "smss", "winlogon", "svchost", "explorer",
		"dwm", "fontdrvhost", "sihost", "taskhostw", "ctfmon", "runtimebroker", "searchhost", "startmenuexperiencehost", "textinputhost", "shellhost",
		"lockapp", "registry", "memory compression", "secure system", "audiodg", "spoolsv"
	};

	private static HashSet<string> DangerousSet
	{
		get
		{
			if (_danger != null)
			{
				return _danger;
			}
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			Environment.SpecialFolder[] array = new Environment.SpecialFolder[16]
			{
				Environment.SpecialFolder.Windows,
				Environment.SpecialFolder.System,
				Environment.SpecialFolder.ProgramFiles,
				Environment.SpecialFolder.ProgramFilesX86,
				Environment.SpecialFolder.CommonApplicationData,
				Environment.SpecialFolder.UserProfile,
				Environment.SpecialFolder.ApplicationData,
				Environment.SpecialFolder.LocalApplicationData,
				Environment.SpecialFolder.DesktopDirectory,
				Environment.SpecialFolder.CommonDesktopDirectory,
				Environment.SpecialFolder.Personal,
				Environment.SpecialFolder.Programs,
				Environment.SpecialFolder.CommonPrograms,
				Environment.SpecialFolder.StartMenu,
				Environment.SpecialFolder.CommonStartMenu,
				Environment.SpecialFolder.Startup
			};
			Environment.SpecialFolder[] array2 = array;
			foreach (Environment.SpecialFolder folder in array2)
			{
				string folderPath = Environment.GetFolderPath(folder);
				if (!string.IsNullOrEmpty(folderPath))
				{
					hashSet.Add(Analyzer.NormPathSafe(folderPath));
				}
			}
			string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			string folderPath4 = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			string path = Environment.GetEnvironmentVariable("PUBLIC") ?? "";
			string[] array3 = new string[12]
			{
				Path.Combine(folderPath2, "Programs"),
				Path.Combine(folderPath2, "Temp"),
				Path.Combine(folderPath2, "Microsoft"),
				Path.Combine(folderPath3, "Microsoft"),
				Path.Combine(folderPath4, "Downloads"),
				Path.Combine(folderPath4, "Desktop"),
				Path.Combine(folderPath4, "Documents"),
				Path.Combine(folderPath4, "AppData"),
				Path.Combine(folderPath4, "AppData\\LocalLow"),
				Path.Combine(folderPath4, "AppData\\Roaming"),
				Path.Combine(path, "Desktop"),
				Path.Combine(path, "Documents")
			};
			string[] array4 = array3;
			foreach (string text in array4)
			{
				if (!string.IsNullOrEmpty(text))
				{
					hashSet.Add(Analyzer.NormPathSafe(text));
				}
			}
			string usersRootDir = (string.IsNullOrEmpty(folderPath4) ? "" : Path.GetDirectoryName(folderPath4));
			if (!string.IsNullOrEmpty(usersRootDir))
			{
				hashSet.Add(Analyzer.NormPathSafe(usersRootDir));
				string[] array5 = new string[4] { "Public", "Default", "Default User", "All Users" };
				string[] array6 = array5;
				foreach (string text2 in array6)
				{
					hashSet.Add(Analyzer.NormPathSafe(Path.Combine(usersRootDir, text2)));
				}
			}
			_danger = hashSet;
			return _danger;
		}
	}

	public static bool IsAdmin()
	{
		try
		{
			WindowsIdentity current = WindowsIdentity.GetCurrent();
			WindowsPrincipal windowsPrincipal = new WindowsPrincipal(current);
			return windowsPrincipal.IsInRole(WindowsBuiltInRole.Administrator);
		}
		catch
		{
			return false;
		}
	}

	public static bool IsInside(string child, string parent)
	{
		string text = Analyzer.NormPathSafe(child);
		string text2 = Analyzer.NormPathSafe(parent);
		if (text.Length > text2.Length)
		{
			return text.StartsWith(text2 + "\\");
		}
		return false;
	}

	public static bool IsDangerousPath(string p)
	{
		try
		{
			string text = Analyzer.NormPathSafe(p);
			if (text.Length <= 3)
			{
				return true;
			}
			string pathRoot = Path.GetPathRoot(p);
			if (!string.IsNullOrEmpty(pathRoot) && Analyzer.NormPathSafe(pathRoot) == text)
			{
				return true;
			}
			if (DangerousSet.Contains(text))
			{
				return true;
			}
			string[] array = text.Split('\\');
			if (array.Length >= 2 && array[0].Length == 2 && array[0][1] == ':')
			{
				string text2 = array[1];
				if (text2 == "users")
				{
					if (array.Length <= 3)
					{
						return true;
					}
				}
				else if (array.Length == 2 && (text2 == "windows" || text2 == "program files" || text2 == "program files (x86)" || text2 == "programdata"))
				{
					return true;
				}
			}
			return false;
		}
		catch
		{
			return true;
		}
	}

	public static List<PathEntry> BuildDeletePlan(AnalysisResult r)
	{
		List<PathEntry> list = new List<PathEntry>();
		if (r == null)
		{
			return list;
		}
		if (r.SystemProtected)
		{
			return list;
		}
		List<PathEntry> list2 = new List<PathEntry>();
		foreach (PathEntry entry in r.Entries)
		{
			if (entry.Deletable && entry.Exists && !entry.IsRegistry)
			{
				list2.Add(entry);
			}
		}
		list2.Sort((PathEntry a, PathEntry b) => a.Path.Length.CompareTo(b.Path.Length));
		foreach (PathEntry item in list2)
		{
			if (IsDangerousPath(item.Path))
			{
				continue;
			}
			if (DeletionGuard.ConflictsWithProtection(item.Path))
			{
				continue;
			}
			bool flag = false;
			foreach (PathEntry item2 in list)
			{
				if (item2.IsDir && IsInside(item.Path, item2.Path))
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				list.Add(item);
			}
		}
		foreach (PathEntry regEntry in r.RegEntries)
		{
			if (regEntry.Deletable)
			{
				list.Add(regEntry);
			}
		}
		return list;
	}

	public static List<PathEntry> BuildDialogItems(AnalysisResult r)
	{
		List<PathEntry> list = new List<PathEntry>();
		if (r == null)
		{
			return list;
		}
		if (r.SystemProtected)
		{
			return list;
		}
		foreach (PathEntry entry in r.Entries)
		{
			if (DeletionGuard.ConflictsWithProtection(entry.Path))
			{
				entry.Deletable = false;
				entry.Note = ((entry.Note == "") ? "" : (entry.Note + " · ")) + "已在「保护名单」中，不会删除";
				continue;
			}
			if (entry.Deletable && entry.Exists && !entry.IsRegistry && !IsDangerousPath(entry.Path))
			{
				list.Add(entry);
			}
		}
		foreach (PathEntry entry2 in r.Entries)
		{
			if (entry2.IsRegistry || entry2.Kind != "缓存" || !entry2.Exists || !entry2.IsDir || IsDangerousPath(entry2.Path) || DeletionGuard.ConflictsWithProtection(entry2.Path))
			{
				continue;
			}
			bool flag = false;
			foreach (PathEntry item in list)
			{
				if (string.Equals(item.Path, entry2.Path, StringComparison.OrdinalIgnoreCase))
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				PathEntry pathEntry = new PathEntry();
				pathEntry.Kind = entry2.Kind;
				pathEntry.Path = entry2.Path;
				pathEntry.Note = entry2.Note;
				pathEntry.Bytes = entry2.Bytes;
				pathEntry.IsDir = entry2.IsDir;
				pathEntry.Exists = entry2.Exists;
				pathEntry.Included = entry2.Included;
				pathEntry.Nested = true;
				pathEntry.Deletable = true;
				list.Add(pathEntry);
			}
		}
		foreach (PathEntry regEntry in r.RegEntries)
		{
			if (regEntry.Deletable)
			{
				list.Add(regEntry);
			}
		}
		return list;
	}

	public static List<PathEntry> NormalizeSelection(List<PathEntry> selected)
	{
		List<PathEntry> list = new List<PathEntry>();
		if (selected == null)
		{
			return list;
		}
		foreach (PathEntry item in selected)
		{
			if (item.IsRegistry || item.IsService || item.IsTask)
			{
				list.Add(item);
				continue;
			}
			bool flag = false;
			foreach (PathEntry item2 in selected)
			{
				if (item2 != item && !item2.IsRegistry && !item2.IsService && !item2.IsTask && item2.IsDir && IsInside(item.Path, item2.Path))
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				list.Add(item);
			}
		}
		return list;
	}

	public static List<PathEntry> FilterExisting(List<PathEntry> plan)
	{
		List<PathEntry> list = new List<PathEntry>();
		foreach (PathEntry item in plan)
		{
			bool exists;
			if (item.IsService)
			{
				exists = RegKeyExists("HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Services\\" + item.ObjectName);
			}
			else if (item.IsTask)
			{
				bool? taskExists = TaskExists(item.ObjectName);
				exists = taskExists != false;
			}
			else if (item.IsRegistry)
			{
				exists = item.IsRegValue ? RegValueExists(item.Path, item.RegValueName) : RegKeyExists(item.Path);
			}
			else
			{
				exists = File.Exists(item.Path) || Directory.Exists(item.Path);
			}
			if (exists)
			{
				list.Add(item);
			}
		}
		return list;
	}

	private static void SplitRoot(string full, out RegistryKey root, out string sub)
	{
		root = null;
		sub = "";
		if (!string.IsNullOrEmpty(full))
		{
			string text = full.ToUpperInvariant();
			if (text.StartsWith("HKEY_CURRENT_USER\\"))
			{
				root = Registry.CurrentUser;
				sub = full.Substring(18);
			}
			else if (text.StartsWith("HKEY_LOCAL_MACHINE\\"))
			{
				root = Registry.LocalMachine;
				sub = full.Substring(19);
			}
			else if (text.StartsWith("HKEY_CLASSES_ROOT\\"))
			{
				root = Registry.ClassesRoot;
				sub = full.Substring(18);
			}
			else if (text.StartsWith("HKEY_USERS\\"))
			{
				root = Registry.Users;
				sub = full.Substring(11);
			}
			else if (text.StartsWith("HKEY_CURRENT_CONFIG\\"))
			{
				root = Registry.CurrentConfig;
				sub = full.Substring(19);
			}
			else if (text.StartsWith("HKCU\\"))
			{
				root = Registry.CurrentUser;
				sub = full.Substring(5);
			}
			else if (text.StartsWith("HKLM\\"))
			{
				root = Registry.LocalMachine;
				sub = full.Substring(5);
			}
			else if (text.StartsWith("HKCR\\"))
			{
				root = Registry.ClassesRoot;
				sub = full.Substring(5);
			}
			else if (text.StartsWith("HKU\\"))
			{
				root = Registry.Users;
				sub = full.Substring(4);
			}
		}
	}

	public static bool RegKeyExists(string full)
	{
		try
		{
			SplitRoot(full, out var root, out var sub);
			if (root == null || sub == "")
			{
				return false;
			}
			using RegistryKey registryKey = root.OpenSubKey(sub, writable: false);
			return registryKey != null;
		}
		catch
		{
			return false;
		}
	}

	public static bool RegValueExists(string full, string valueName)
	{
		try
		{
			SplitRoot(full, out var root, out var sub);
			if (root == null)
			{
				return false;
			}
			using RegistryKey registryKey = root.OpenSubKey(sub, writable: false);
			if (registryKey == null)
			{
				return false;
			}
			return registryKey.GetValue(valueName) != null;
		}
		catch
		{
			return false;
		}
	}

	private static string DeleteRegKey(string full)
	{
		try
		{
			SplitRoot(full, out var root, out var sub);
			if (root == null || sub == "")
			{
				return "无效的注册表路径";
			}
			int num = sub.LastIndexOf('\\');
			RegistryKey registryKey;
			string subkey;
			if (num < 0)
			{
				registryKey = root;
				subkey = sub;
			}
			else
			{
				registryKey = root.OpenSubKey(sub.Substring(0, num), writable: true);
				subkey = sub.Substring(num + 1);
			}
			if (registryKey == null)
			{
				return null;
			}
			try
			{
				registryKey.DeleteSubKeyTree(subkey, throwOnMissingSubKey: false);
			}
			finally
			{
				if (!object.ReferenceEquals(registryKey, root))
				{
					registryKey.Close();
				}
			}
			if (RegKeyExists(full))
			{
				return "注册表项仍然存在（可能权限不足）";
			}
			return null;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	private static string DeleteRegValue(string full, string valueName)
	{
		try
		{
			SplitRoot(full, out var root, out var sub);
			if (root == null)
			{
				return "无效的注册表路径";
			}
			using (RegistryKey registryKey = root.OpenSubKey(sub, writable: true))
			{
				if (registryKey == null)
				{
					return null;
				}
				registryKey.DeleteValue(valueName, throwOnMissingValue: false);
			}
			return null;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	public static string WritePlan(List<PathEntry> plan)
	{
		return WritePlan(plan, recycle: false);
	}

	public static string WritePlan(List<PathEntry> plan, bool recycle)
	{
		StringBuilder stringBuilder = new StringBuilder();
		// Preserve the originating user's protection rules when UAC uses a
		// different account. The worker merges these with its own rules.
		foreach (string rule in Settings.ProtectPaths)
			stringBuilder.AppendLine("P\t" + PlanField(rule, "保护路径", required: true));
		foreach (PathEntry item in plan)
		{
			string path = PlanField(item.Path, "路径", required: true);
			if (item.IsService)
			{
				stringBuilder.AppendLine("S\t" + PlanField(item.ObjectName, "服务名", required: true) + "\t" + path);
			}
			else if (item.IsTask)
			{
				stringBuilder.AppendLine("T\t" + PlanField(item.ObjectName, "任务名", required: true) + "\t" + path);
			}
			else if (item.IsRegistry)
			{
				if (item.IsRegValue)
				{
					stringBuilder.AppendLine("V\t" + path + "\t" + PlanField(item.RegValueName, "注册表值名", required: false));
				}
				else
				{
					stringBuilder.AppendLine("R\t" + path);
				}
			}
			else
			{
				stringBuilder.AppendLine((recycle ? "B" : "F") + "\t" + path);
			}
		}
		string text = Path.Combine(Path.GetTempPath(), "apptrace_plan_" + Guid.NewGuid().ToString("N") + ".txt");
		File.WriteAllText(text, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		return text;
	}

	public static bool NeedAdmin(List<PathEntry> plan)
	{
		if (IsAdmin())
		{
			return false;
		}
		string text = Analyzer.NormPathSafe(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
		string text2 = Analyzer.NormPathSafe(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
		string text3 = Analyzer.NormPathSafe(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
		string text4 = Analyzer.NormPathSafe(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
		foreach (PathEntry item in plan)
		{
			if (item.IsService || item.IsTask)
			{
				return true;
			}
			if (item.IsRegistry)
			{
				if (item.Path.StartsWith("HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				continue;
			}
			string text5 = Analyzer.NormPathSafe(item.Path);
			if (text5.StartsWith(text2 + "\\") || text5.StartsWith(text3 + "\\") || text5.StartsWith(text + "\\") || text5.StartsWith(text4 + "\\"))
			{
				return true;
			}
		}
		return false;
	}

	private static string Sanitize(string s)
	{
		if (s == null)
		{
			return "";
		}
		return s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
	}

	private static string PlanField(string value, string label, bool required)
	{
		value = value ?? "";
		if (required && value.Length == 0)
		{
			throw new InvalidDataException(label + "为空，已停止执行清理计划。");
		}
		if (value.IndexOf('\t') >= 0 || value.IndexOf('\r') >= 0 || value.IndexOf('\n') >= 0)
		{
			throw new InvalidDataException(label + "包含计划分隔字符，已停止执行清理计划。");
		}
		return value;
	}

	public static int ApplyPlan(string planFile, string resultFile, bool external = false)
	{
		StringBuilder stringBuilder = new StringBuilder();
		string[] array;
		try
		{
			if (external && (!PlanApproval.IsResultPath(resultFile) || new FileInfo(planFile).Length > 4 * 1024 * 1024))
				return 1;
			array = File.ReadAllLines(planFile, Encoding.UTF8);
		}
		catch
		{
			return 1;
		}
		if (external && (array.Length > 10000 || !PlanApproval.Confirm(array))) return 1;
		foreach (string line in array)
			if (external && line.StartsWith("P\t", StringComparison.Ordinal) && line.Length > 2)
				Settings.ProtectPaths.Add(line.Substring(2));
		FileStream resultStream;
		try { resultStream = new FileStream(resultFile, FileMode.CreateNew, FileAccess.Write, FileShare.Read); }
		catch { return 2; }
		using StreamWriter resultWriter = new StreamWriter(resultStream, new UTF8Encoding(false));
		List<string> list = new List<string>();
		string[] array2 = array;
		foreach (string text in array2)
		{
			if (!string.IsNullOrEmpty(text))
			{
				string[] array3 = text.Split('\t');
				if (array3.Length >= 2 && (array3[0] == "F" || array3[0] == "B") && !IsDangerousPath(array3[1]) && !Protection.IsProtectedPath(array3[1]))
				{
					list.Add(array3[1]);
				}
			}
		}
		// Running applications may contain unsaved work. Never terminate them as
		// a side effect of cleanup; report locked files to the caller instead.
		string[] array4 = array;
		foreach (string text2 in array4)
		{
			if (string.IsNullOrEmpty(text2))
			{
				continue;
			}
			string[] array5 = text2.Split('\t');
			if (array5.Length < 2)
			{
				continue;
			}
			string text3 = array5[0];
			string text4 = array5[1];
			string text5 = ((array5.Length > 2) ? array5[2] : "");
			switch (text3)
			{
			case "F":
			{
				if (!DeletionGuard.CanDelete(text4, out string guardReason))
				{
					stringBuilder.AppendLine("SKIP\tF\t" + Sanitize(text4) + "\t" + Sanitize(guardReason));
					break;
				}
				if (Protection.IsProtectedPath(text4))
				{
					stringBuilder.AppendLine("SKIP\tF\t" + Sanitize(text4) + "\t保护名单");
					break;
				}
				text4 = DeletionGuard.FullPath(text4);
				string text10 = DeletePathForce(text4);
				if (text10 == null)
				{
					stringBuilder.AppendLine("OK\tF\t" + Sanitize(text4));
				}
				else
				{
					stringBuilder.AppendLine("FAIL\tF\t" + Sanitize(text4) + "\t" + Sanitize(text10));
				}
				break;
			}
			case "B":
			{
				if (!DeletionGuard.CanDelete(text4, out string guardReason))
				{
					stringBuilder.AppendLine("SKIP\tB\t" + Sanitize(text4) + "\t" + Sanitize(guardReason));
					break;
				}
				if (Protection.IsProtectedPath(text4))
				{
					stringBuilder.AppendLine("SKIP\tB\t" + Sanitize(text4) + "\t保护名单");
					break;
				}
				text4 = DeletionGuard.FullPath(text4);
				string text8 = RecyclePath(text4);
				if (text8 == null)
				{
					stringBuilder.AppendLine("OK\tB\t" + Sanitize(text4));
				}
				else
				{
					stringBuilder.AppendLine("FAIL\tB\t" + Sanitize(text4) + "\t" + Sanitize(text8));
				}
				break;
			}
			case "S":
			{
				if (text4.Length > 256 || text4.IndexOfAny(new[] { '"', '\\', '/', '\r', '\n', '\t' }) >= 0)
				{
					stringBuilder.AppendLine("SKIP\tS\t" + Sanitize(text4) + "\t服务名无效");
					break;
				}
				string text11 = DeleteService(text4);
				if (text11 == null)
				{
					stringBuilder.AppendLine("OK\tS\t系统服务：" + Sanitize(text4));
				}
				else
				{
					stringBuilder.AppendLine("FAIL\tS\t系统服务：" + Sanitize(text4) + "\t" + Sanitize(text11));
				}
				break;
			}
			case "T":
			{
				if (text4.Length > 1024 || text4.IndexOfAny(new[] { '"', '/', '*', '?', '\r', '\n', '\t' }) >= 0 || text4.Trim('\\').Length == 0)
				{
					stringBuilder.AppendLine("SKIP\tT\t" + Sanitize(text4) + "\t任务名无效");
					break;
				}
				string text7 = DeleteTask(text4);
				if (text7 == null)
				{
					stringBuilder.AppendLine("OK\tT\t计划任务：" + Sanitize(text4));
				}
				else
				{
					stringBuilder.AppendLine("FAIL\tT\t计划任务：" + Sanitize(text4) + "\t" + Sanitize(text7));
				}
				break;
			}
			case "R":
			{
				if (!IsApplicationRegistryPath(text4, false))
				{
					stringBuilder.AppendLine("SKIP\tR\t" + Sanitize(text4) + "\t注册表范围保护");
					break;
				}
				string text9 = DeleteRegKey(text4);
				if (text9 == null)
				{
					stringBuilder.AppendLine("OK\tR\t" + Sanitize(text4));
				}
				else
				{
					stringBuilder.AppendLine("FAIL\tR\t" + Sanitize(text4) + "\t" + Sanitize(text9));
				}
				break;
			}
			case "V":
			{
				if (!IsApplicationRegistryPath(text4, true) || string.IsNullOrWhiteSpace(text5))
				{
					stringBuilder.AppendLine("SKIP\tV\t" + Sanitize(text4 + " → " + text5) + "\t注册表范围保护");
					break;
				}
				string text6 = DeleteRegValue(text4, text5);
				if (text6 == null)
				{
					stringBuilder.AppendLine("OK\tV\t" + Sanitize(text4 + " → " + text5));
				}
				else
				{
					stringBuilder.AppendLine("FAIL\tV\t" + Sanitize(text4 + " → " + text5) + "\t" + Sanitize(text6));
				}
				break;
			}
			}
		}
		try
		{
			resultWriter.Write(stringBuilder.ToString());
			resultWriter.Flush();
		}
		catch
		{
			return 2;
		}
		return 0;
	}

	private static bool IsApplicationRegistryPath(string full, bool value)
	{
		if (string.IsNullOrWhiteSpace(full))
		{
			return false;
		}
		string path = full.Trim().TrimEnd('\\').Replace('/', '\\');
		// Never delete an arbitrary Software subtree or a whole Run key.
		string prefix = @"^(HKEY_CURRENT_USER|HKEY_LOCAL_MACHINE|HKCU|HKLM)\\SOFTWARE\\(WOW6432Node\\)?Microsoft\\Windows\\CurrentVersion\\";
		string suffix = value ? @"Run(Once)?$" : @"(Uninstall|App Paths)\\[^\\]+$";
		return Regex.IsMatch(path, prefix + suffix, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
	}

	private static void KillRelated(List<string> paths)
	{
		if (paths.Count == 0)
		{
			return;
		}
		int id = Process.GetCurrentProcess().Id;
		List<string> list = new List<string>();
		foreach (string path in paths)
		{
			list.Add(Analyzer.NormPathSafe(path));
		}
		Process[] processes;
		try
		{
			processes = Process.GetProcesses();
		}
		catch
		{
			return;
		}
		Process[] array = processes;
		foreach (Process process in array)
		{
			try
			{
				if (process.Id == id || process.Id <= 4)
				{
					continue;
				}
				string text = process.ProcessName.ToLowerInvariant();
				bool flag = false;
				for (int j = 0; j < CriticalProc.Length; j++)
				{
					if (CriticalProc[j] == text)
					{
						flag = true;
						break;
					}
				}
				if (flag)
				{
					continue;
				}
				string text2 = null;
				try
				{
					text2 = process.MainModule.FileName;
				}
				catch
				{
					goto end_IL_0071;
				}
				if (string.IsNullOrEmpty(text2))
				{
					continue;
				}
				string text3 = Analyzer.NormPathSafe(text2);
				if (Protection.IsProtectedProcess(text2) || Protection.IsProtectedPath(text2))
				{
					continue;
				}
				foreach (string item in list)
				{
					if (item.Length > 3 && (text3 == item || text3.StartsWith(item + "\\")))
					{
						try
						{
							process.Kill();
						}
						catch
						{
						}
						break;
					}
				}
				end_IL_0071:;
			}
			catch
			{
			}
			finally
			{
				try
				{
					process.Dispose();
				}
				catch
				{
				}
			}
		}
		Thread.Sleep(350);
	}

	private static void ClearReadOnlyTree(string path)
	{
		string item = Analyzer.LongPath(path);
		Stack<string> stack = new Stack<string>();
		stack.Push(item);
		while (stack.Count > 0)
		{
			string path2 = stack.Pop();
			string[] array;
			try
			{
				array = Directory.GetFiles(path2);
			}
			catch
			{
				array = new string[0];
			}
			string[] array2 = array;
			foreach (string path3 in array2)
			{
				try
				{
					File.SetAttributes(path3, FileAttributes.Normal);
				}
				catch
				{
				}
			}
			string[] array3;
			try
			{
				array3 = Directory.GetDirectories(path2);
			}
			catch
			{
				array3 = new string[0];
			}
			string[] array4 = array3;
			foreach (string text in array4)
			{
				try
				{
					if ((File.GetAttributes(text) & FileAttributes.ReparsePoint) == 0)
					{
						File.SetAttributes(text, FileAttributes.Normal);
						stack.Push(text);
					}
				}
				catch
				{
				}
			}
		}
	}

	private static string RunTool(string exe, string args, int timeoutMs)
	{
		try
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, exe), args);
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.RedirectStandardOutput = true;
			processStartInfo.RedirectStandardError = true;
			processStartInfo.StandardOutputEncoding = Encoding.Default;
			processStartInfo.StandardErrorEncoding = Encoding.Default;
			using Process process = Process.Start(processStartInfo);
			if (process == null)
			{
				return "无法启动 " + exe;
			}
			System.Threading.Tasks.Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
			System.Threading.Tasks.Task<string> errorTask = process.StandardError.ReadToEndAsync();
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
				return exe + " 执行超时";
			}
			System.Threading.Tasks.Task.WaitAll(outputTask, errorTask);
			string text = outputTask.Result + " " + errorTask.Result;
			if (process.ExitCode == 0)
			{
				return "";
			}
			text = (text ?? "").Trim();
			if (text.Length > 160)
			{
				text = text.Substring(0, 158) + "…";
			}
			return (text == "") ? (exe + " 返回错误码 " + process.ExitCode) : text;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	private static bool? TaskExists(string name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return false;
		}
		string result = RunTool("schtasks.exe", "/Query /TN \"" + name.Replace("\"", "") + "\"", 15000);
		if (result == "")
		{
			return true;
		}
		if (result.IndexOf("cannot find", StringComparison.OrdinalIgnoreCase) >= 0
			|| result.IndexOf("could not find", StringComparison.OrdinalIgnoreCase) >= 0
			|| result.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0
			|| result.IndexOf("找不到", StringComparison.Ordinal) >= 0
			|| result.IndexOf("不存在", StringComparison.Ordinal) >= 0)
		{
			return false;
		}
		return null;
	}

	private static string DeleteService(string name)
	{
		try
		{
			if (string.IsNullOrEmpty(name))
			{
				return "无效的服务名";
			}
			RunTool("sc.exe", "stop \"" + name + "\"", 8000);
			string text = RunTool("sc.exe", "delete \"" + name + "\"", 10000);
			if (RegKeyExists("HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Services\\" + name))
			{
				return (text == "") ? "服务仍然存在（可能权限不足）" : text;
			}
			return null;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	private static string DeleteTask(string name)
	{
		try
		{
			if (string.IsNullOrEmpty(name))
			{
				return "无效的计划任务名";
			}
			string text = RunTool("schtasks.exe", "/Delete /TN \"" + name + "\" /F", 15000);
			if (text == "")
			{
				return null;
			}
			if (text.IndexOf("cannot find", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("找不到", StringComparison.Ordinal) >= 0)
			{
				return null;
			}
			return text;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

	private static string RecyclePath(string path)
	{
		try
		{
			if (!File.Exists(path) && !Directory.Exists(path))
			{
				return null;
			}
			SHFILEOPSTRUCT lpFileOp = new SHFILEOPSTRUCT
			{
				wFunc = 3u,
				pFrom = path + "\0",
				pTo = null,
				// Request recycling, and let Windows warn if it would permanently delete.
				fFlags = 0x4444
			};
			int num = SHFileOperation(ref lpFileOp);
			if (num == 0 && !lpFileOp.fAnyOperationsAborted && !File.Exists(path) && !Directory.Exists(path))
			{
				return null;
			}
			return "移动到回收站失败 (0x" + num.ToString("X") + ")";
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}

	public static string BackupRegistry(List<PathEntry> selected, string baseDir)
	{
		try
		{
			List<string> list = new List<string>();
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (PathEntry item in selected)
			{
				if (item.IsRegistry && !item.IsService && !item.IsTask && !string.IsNullOrEmpty(item.Path) && !hashSet.Contains(item.Path))
				{
					hashSet.Add(item.Path);
					list.Add(item.Path);
				}
			}
			if (list.Count == 0)
			{
				return "";
			}
			string quarantineDir = Path.Combine(baseDir, "隔离区");
			string backupName = "注册表备份_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
			string text = Path.Combine(quarantineDir, backupName);
			for (int suffix = 1; Directory.Exists(text) || File.Exists(text); suffix++)
			{
				text = Path.Combine(quarantineDir, backupName + "-" + suffix);
			}
			Directory.CreateDirectory(text);
			int num = 0;
			for (int i = 0; i < list.Count; i++)
			{
				string text2 = list[i];
				string text3 = Sanitize(text2);
				StringBuilder stringBuilder = new StringBuilder();
				string text4 = text3;
				foreach (char c in text4)
				{
					stringBuilder.Append(char.IsLetterOrDigit(c) ? c : '_');
				}
				string path = (i + 1).ToString("00") + "_" + ((stringBuilder.Length > 50) ? stringBuilder.ToString(0, 50) : stringBuilder.ToString()) + ".reg";
				string text5 = Path.Combine(text, path);
				try
				{
					ProcessStartInfo processStartInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"), "export \"" + text2 + "\" \"" + text5 + "\" /y");
					processStartInfo.UseShellExecute = false;
					processStartInfo.CreateNoWindow = true;
					using Process process = Process.Start(processStartInfo);
					if (process == null)
					{
						continue;
					}
					if (!process.WaitForExit(8000))
					{
						try
						{
							process.Kill();
							process.WaitForExit();
						}
						catch
						{
						}
						continue;
					}
					if (process.ExitCode == 0 && File.Exists(text5))
					{
						num++;
						continue;
					}
					try
					{
						File.Delete(text5);
					}
					catch
					{
					}
				}
				catch
				{
				}
			}
			if (num != list.Count)
			{
				try
				{
					Directory.Delete(text, recursive: true);
				}
				catch
				{
				}
				return "";
			}
			try
			{
				StringBuilder stringBuilder2 = new StringBuilder();
				stringBuilder2.AppendLine("溯净 AppTrace 注册表备份清单");
				stringBuilder2.AppendLine("备份时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
				stringBuilder2.AppendLine("恢复方法：双击 .reg 文件导入，或以管理员身份运行 reg import 文件名.reg");
				stringBuilder2.AppendLine();
				foreach (string item2 in list)
				{
					stringBuilder2.AppendLine(item2);
				}
				File.WriteAllText(Path.Combine(text, "备份说明.txt"), stringBuilder2.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			}
			catch
			{
			}
			return (num > 0) ? text : "";
		}
		catch
		{
			return "";
		}
	}

	private static string DeletePathForce(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				try
				{
					FileAttributes attributes = File.GetAttributes(path);
					if ((attributes & FileAttributes.ReadOnly) != 0)
					{
						File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
					}
				}
				catch
				{
				}
				File.Delete(path);
				if (File.Exists(path))
				{
					return "文件仍然存在（可能被占用或权限不足）";
				}
				return null;
			}
			if (Directory.Exists(path))
			{
				Directory.Delete(Analyzer.LongPath(path), recursive: true);
				if (Directory.Exists(path))
				{
					return "目录仍然存在（可能被占用或权限不足）";
				}
				return null;
			}
			return null;
		}
		catch (Exception ex)
		{
			return ex.Message;
		}
	}
}
