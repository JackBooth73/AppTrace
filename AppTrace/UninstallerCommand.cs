using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace AppTrace;

internal static class UninstallerCommand
{
	internal static ProcessStartInfo Parse(string command)
	{
		if (string.IsNullOrWhiteSpace(command) || command.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
			throw new InvalidDataException("卸载命令为空或包含非法字符");
		command = Environment.ExpandEnvironmentVariables(command.Trim());
		Match match = Regex.Match(command, "^\"([^\"]+\\.exe)\"(?:\\s+(.*))?$", RegexOptions.IgnoreCase);
		if (!match.Success)
			match = Regex.Match(command, @"^(.+?\.exe)(?:\s+(.*))?$", RegexOptions.IgnoreCase);
		if (!match.Success)
			match = Regex.Match(command, @"^(msiexec)(?:\s+(.*))?$", RegexOptions.IgnoreCase);
		if (!match.Success) throw new InvalidDataException("无法识别卸载程序路径，请使用软件自带卸载程序");
		string exe = match.Groups[1].Value;
		string args = match.Groups[2].Value;
		if (exe.Equals("msiexec", StringComparison.OrdinalIgnoreCase) || exe.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase))
			exe = Path.Combine(Environment.SystemDirectory, "msiexec.exe");
		if (!Path.IsPathRooted(exe) || !File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			throw new InvalidDataException("卸载程序路径不存在或不是绝对路径");
		if (Path.GetFileName(exe).Equals("cmd.exe", StringComparison.OrdinalIgnoreCase) ||
			Path.GetFileName(exe).Equals("powershell.exe", StringComparison.OrdinalIgnoreCase) ||
			Path.GetFileName(exe).Equals("pwsh.exe", StringComparison.OrdinalIgnoreCase))
			throw new InvalidDataException("卸载命令通过命令解释器执行，请手动卸载");
		if (Path.GetFileName(exe).Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase))
			args = Regex.Replace(args, @"^/i(?=\s|\{)", "/x", RegexOptions.IgnoreCase);
		// Pass arguments directly to the executable. Shell metacharacters are
		// never interpreted by cmd.exe.
		return new ProcessStartInfo(exe, args) { UseShellExecute = true };
	}
}
