using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;

namespace AppTrace;

public static class FileLocker
{
	private struct RM_UNIQUE_PROCESS
	{
		public int dwProcessId;

		public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct RM_PROCESS_INFO
	{
		public RM_UNIQUE_PROCESS Process;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
		public string strAppName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
		public string strServiceShortName;

		public int ApplicationType;

		public uint AppStatus;

		public uint TSSessionId;

		[MarshalAs(UnmanagedType.Bool)]
		public bool bRestartable;
	}

	private static readonly string[] Critical = new string[18]
	{
		"system", "idle", "csrss", "wininit", "services", "lsass", "smss", "winlogon", "svchost", "explorer",
		"dwm", "fontdrvhost", "sihost", "taskhostw", "ctfmon", "runtimebroker", "searchhost", "apptrace"
	};

	[DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
	private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, StringBuilder strSessionKey);

	[DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
	private static extern int RmRegisterResources(uint pSessionHandle, uint nFiles, string[] rgsFilenames, uint nApplications, IntPtr rgApplications, uint nServices, IntPtr rgsServiceNames);

	[DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
	private static extern int RmGetList(uint dwSessionHandle, out uint pnProcInfoNeeded, ref uint pnProcInfo, [In][Out] RM_PROCESS_INFO[] rgAffectedApps, ref uint lpdwRebootReasons);

	[DllImport("rstrtmgr.dll")]
	private static extern int RmEndSession(uint pSessionHandle);

	public static List<string> GetLockers(string path, out List<int> pids)
	{
		return GetLockers(path, out pids, out _);
	}

	public static List<string> GetLockers(string path, out List<int> pids, out Dictionary<int, long> startTimes)
	{
		List<string> list = new List<string>();
		pids = new List<int>();
		startTimes = new Dictionary<int, long>();
		try
		{
			if (string.IsNullOrEmpty(path) || (!File.Exists(path) && !Directory.Exists(path)))
			{
				return list;
			}
			StringBuilder strSessionKey = new StringBuilder(33);
			if (RmStartSession(out var pSessionHandle, 0, strSessionKey) != 0)
			{
				return list;
			}
			try
			{
				string[] rgsFilenames = new string[1] { path };
				if (RmRegisterResources(pSessionHandle, 1u, rgsFilenames, 0u, IntPtr.Zero, 0u, IntPtr.Zero) != 0)
				{
					return list;
				}
				uint pnProcInfoNeeded = 0u;
				uint pnProcInfo = 0u;
				uint lpdwRebootReasons = 0u;
				int num = RmGetList(pSessionHandle, out pnProcInfoNeeded, ref pnProcInfo, null, ref lpdwRebootReasons);
				if (num == 234 && pnProcInfoNeeded != 0)
				{
					pnProcInfo = pnProcInfoNeeded;
					RM_PROCESS_INFO[] array = new RM_PROCESS_INFO[pnProcInfo];
					if (RmGetList(pSessionHandle, out pnProcInfoNeeded, ref pnProcInfo, array, ref lpdwRebootReasons) == 0)
					{
						int id = Process.GetCurrentProcess().Id;
						HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
						for (uint num2 = 0u; num2 < pnProcInfo && num2 < array.Length; num2++)
						{
							int dwProcessId = array[num2].Process.dwProcessId;
							if (dwProcessId != id && dwProcessId > 4)
							{
								string text = array[num2].strAppName ?? "";
								if (text == "")
								{
									text = "进程";
								}
								string item = text + "  (PID " + dwProcessId + ")";
								if (!hashSet.Contains(item))
								{
									hashSet.Add(item);
									list.Add(item);
									pids.Add(dwProcessId);
							var time = array[num2].Process.ProcessStartTime;
							startTimes[dwProcessId] = ((long)time.dwHighDateTime << 32) | (uint)time.dwLowDateTime;
								}
							}
						}
					}
				}
			}
			finally
			{
				RmEndSession(pSessionHandle);
			}
		}
		catch
		{
		}
		return list;
	}

	public static int KillLockers(string path, Dictionary<int, long> approved)
	{
		int num = 0;
		try
		{
			GetLockers(path, out var pids, out var currentTimes);
			int id = Process.GetCurrentProcess().Id;
			foreach (int item in pids)
			{
				if (item == id || item <= 4)
				{
					continue;
				}
				try
				{
					if (approved == null || !approved.TryGetValue(item, out long expected) ||
						!currentTimes.TryGetValue(item, out long current) || current != expected) continue;
					using Process process = Process.GetProcessById(item);
					string text = process.ProcessName.ToLowerInvariant();
					if (process.StartTime.ToUniversalTime().ToFileTimeUtc() != expected ||
						Protection.IsProtectedProcess(process.MainModule.FileName) ||
						Protection.IsProtectedPath(process.MainModule.FileName)) continue;
					bool flag = false;
					for (int i = 0; i < Critical.Length; i++)
					{
						if (Critical[i] == text)
						{
							flag = true;
							break;
						}
					}
					if (!flag)
					{
						process.Kill();
						try
						{
							process.WaitForExit(1500);
						}
						catch
						{
						}
						num++;
					}
				}
				catch
				{
				}
			}
			if (num > 0)
			{
				Thread.Sleep(350);
			}
		}
		catch
		{
		}
		return num;
	}
}
