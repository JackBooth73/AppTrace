using System;
using System.IO;
using System.Text.RegularExpressions;

namespace AppTrace;

/// <summary>“永不删除”保护名单：命中的路径 / 进程在删除计划、执行删除与结束占用进程时都会被跳过。</summary>
public static class Protection
{
	public static string Norm(string p)
	{
		try
		{
			if (string.IsNullOrWhiteSpace(p))
			{
				return "";
			}
			string text = Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'));
			text = Path.GetFullPath(text).TrimEnd('\\', '/');
			return text.ToLowerInvariant();
		}
		catch
		{
			return (p ?? "").Trim().Trim('"').ToLowerInvariant();
		}
	}

	private static bool MatchPattern(string text, string pattern)
	{
		try
		{
			string pattern2 = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
			return Regex.IsMatch(text, pattern2, RegexOptions.IgnoreCase);
		}
		catch
		{
			return false;
		}
	}

	public static bool IsProtectedPath(string path)
	{
		try
		{
			if (string.IsNullOrWhiteSpace(path) || Settings.ProtectPaths == null || Settings.ProtectPaths.Count == 0)
			{
				return false;
			}
			if (path.StartsWith("HKEY_", StringComparison.OrdinalIgnoreCase) || path.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase) || path.StartsWith("HKCU", StringComparison.OrdinalIgnoreCase) || path.StartsWith("HKCR", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			string text = Norm(path);
			if (text.Length == 0)
			{
				return false;
			}
			foreach (string protectPath in Settings.ProtectPaths)
			{
				string text2 = (protectPath ?? "").Trim();
				if (text2.Length == 0)
				{
					continue;
				}
				if (text2.IndexOf('*') >= 0 || text2.IndexOf('?') >= 0)
				{
					string pattern = NormWildcard(text2);
					if (MatchPattern(text, pattern))
					{
						return true;
					}
					continue;
				}
				string text3 = Norm(text2);
				if (text3.Length == 0)
				{
					continue;
				}
				if (text == text3 || (text.Length > text3.Length && text.StartsWith(text3 + "\\", StringComparison.Ordinal)))
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private static string NormWildcard(string p)
	{
		try
		{
			string text = Environment.ExpandEnvironmentVariables(p.Trim().Trim('"'));
			return text.TrimEnd('\\', '/').ToLowerInvariant();
		}
		catch
		{
			return p.ToLowerInvariant();
		}
	}

	public static bool IsProtectedProcess(string nameOrPath)
	{
		try
		{
			if (string.IsNullOrWhiteSpace(nameOrPath) || Settings.ProtectProcesses == null || Settings.ProtectProcesses.Count == 0)
			{
				return false;
			}
			string text = Path.GetFileNameWithoutExtension((nameOrPath ?? "").Trim().Trim('"').Replace('/', '\\'));
			string full = ((nameOrPath ?? "").IndexOf('\\') >= 0) ? Norm(nameOrPath) : "";
			foreach (string protectProcess in Settings.ProtectProcesses)
			{
				string text2 = (protectProcess ?? "").Trim();
				if (text2.Length == 0)
				{
					continue;
				}
				string text3 = Path.GetFileNameWithoutExtension(text2.Replace('/', '\\'));
				if (text.Equals(text3, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				if (text2.IndexOf('*') >= 0 || text2.IndexOf('?') >= 0)
				{
					string text5 = text2.ToLowerInvariant();
					if (MatchPattern(text, text5) || MatchPattern(text + ".exe", text5) || (text5.EndsWith(".exe", StringComparison.Ordinal) && MatchPattern(text, text5.Substring(0, text5.Length - 4))))
					{
						return true;
					}
					continue;
				}
				if (full.Length > 0)
				{
					string text4 = Norm(text2);
					if (text4.Length > 0 && (full == text4 || (full.Length > text4.Length && full.StartsWith(text4 + "\\", StringComparison.Ordinal))))
					{
						return true;
					}
				}
			}
		}
		catch
		{
		}
		return false;
	}
}