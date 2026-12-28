using System;
using System.Diagnostics;

namespace AppTrace;

public static class RestorePointHelper
{
	public static bool TryCreate(out string msg)
	{
		msg = "";
		try
		{
			ProcessStartInfo processStartInfo = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -NonInteractive -Command \"Checkpoint-Computer -Description 'AppTrace' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop\"");
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.RedirectStandardOutput = true;
			processStartInfo.RedirectStandardError = true;
			using Process process = Process.Start(processStartInfo);
			if (process == null)
			{
				msg = "无法启动";
				return false;
			}
			var output = process.StandardOutput.ReadToEndAsync();
			var errors = process.StandardError.ReadToEndAsync();
			if (!process.WaitForExit(60000))
			{
				try { process.Kill(); } catch { }
				msg = "创建还原点超时";
				return false;
			}
			if (process.HasExited && process.ExitCode == 0)
			{
				msg = "系统还原点已创建";
				return true;
			}
			msg = "创建失败（可能未开启系统保护或频率受限）";
			return false;
		}
		catch (Exception ex)
		{
			msg = ex.Message;
			return false;
		}
	}
}
