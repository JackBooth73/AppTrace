using System;
using System.Collections.Generic;
using System.IO;

namespace AppTrace;

// Shared checks for every file deletion, including elevated plans.
internal static class DeletionGuard
{
	private static bool ContainsPath(string parent, string child)
	{
		return child.Equals(parent, StringComparison.OrdinalIgnoreCase) ||
			child.StartsWith(parent.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
	}

	internal static string FullPath(string path)
	{
		if (string.IsNullOrWhiteSpace(path)) throw new InvalidDataException("路径为空");
		path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')).Replace('/', '\\');
		// Only ordinary absolute local paths are accepted. Device paths and alternate
		// data streams need different validation and are deliberately excluded.
		if (path.Length < 3 || !char.IsLetter(path[0]) || path[1] != ':' || path[2] != '\\' || path.IndexOf(':', 2) >= 0)
			throw new InvalidDataException("需要本地绝对路径");
		foreach (string part in path.Substring(3).Split('\\'))
			if (part == "." || part == ".." || part.EndsWith(" ", StringComparison.Ordinal) || part.EndsWith(".", StringComparison.Ordinal))
				throw new InvalidDataException("路径包含不明确的目录名称");
		return Path.GetFullPath(path).TrimEnd('\\');
	}

	internal static bool ConflictsWithProtection(string path)
	{
		try
		{
			string target = FullPath(path);
			foreach (string raw in Settings.ProtectPaths ?? new List<string>())
			{
				if (string.IsNullOrWhiteSpace(raw)) continue;
				string rule = Environment.ExpandEnvironmentVariables(raw.Trim().Trim('"')).Replace('/', '\\');
				int wildcard = rule.IndexOfAny(new[] { '*', '?' });
				if (wildcard >= 0)
				{
					// A wildcard can match an ancestor or a descendant. Use the fixed
					// directory prefix conservatively when deciding whether to delete a tree.
					int slash = rule.LastIndexOf('\\', wildcard);
					if (slash < 2) return true;
					rule = rule.Substring(0, slash + 1);
				}
				string protectedPath;
				try { protectedPath = FullPath(rule); }
				catch { return true; } // An invalid protection rule must not permit deletion.
				if (ContainsPath(protectedPath, target) || ContainsPath(target, protectedPath)) return true;
			}
			return false;
		}
		catch { return true; }
	}

	internal static bool CanDelete(string path, out string reason)
	{
		reason = "";
		try
		{
			string target = FullPath(path);
			if (target.Length <= 2 || Cleaner.IsDangerousPath(target)) { reason = "危险路径保护"; return false; }
			string windows = FullPath(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
			if (ContainsPath(windows, target) &&
				!ContainsPath(windows + @"\Temp", target) &&
				!ContainsPath(windows + @"\SoftwareDistribution\Download", target))
			{
				reason = "Windows 系统目录保护";
				return false;
			}
			if (ConflictsWithProtection(target)) { reason = "与保护名单路径冲突"; return false; }
			string app = FullPath(AppDomain.CurrentDomain.BaseDirectory);
			if (ContainsPath(app, target) || ContainsPath(target, app)) { reason = "程序目录保护"; return false; }
			// Inspect every existing ancestor, including the target itself.
			string current = target;
			while (!string.IsNullOrEmpty(current))
			{
				if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) { reason = "路径包含链接或重解析点"; return false; }
				current = Path.GetDirectoryName(current);
			}
			if (Directory.Exists(target))
			{
				Stack<string> pending = new Stack<string>();
				pending.Push(target);
				int count = 0;
				while (pending.Count > 0)
				{
					foreach (string child in Directory.EnumerateFileSystemEntries(pending.Pop()))
					{
						if (++count > 100000) { reason = "目录过大，无法可靠核验"; return false; }
						FileAttributes attributes = File.GetAttributes(child);
						if ((attributes & FileAttributes.ReparsePoint) != 0) { reason = "目录包含链接或重解析点"; return false; }
						if ((attributes & FileAttributes.Directory) != 0) pending.Push(child);
					}
				}
			}
			return true;
		}
		catch (Exception ex) { reason = "路径核验失败：" + ex.Message; return false; }
	}
}
