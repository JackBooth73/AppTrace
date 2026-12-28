using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace AppTrace;

public static class Analyzer
{
	private class RegHit
	{
		public string KeyName = "";

		public string DisplayName = "";

		public string DisplayVersion = "";

		public string Publisher = "";

		public string InstallLocation = "";

		public string DisplayIcon = "";

		public string UninstallString = "";

		public string QuietUninstallString = "";

		public string InstallDate = "";
	}

	private const StringComparison OIC = StringComparison.OrdinalIgnoreCase;

	private static readonly string[] KeyStopWords = new string[90]
	{
		"setup", "install", "installer", "installation", "portable", "windows", "window", "win64", "win32", "x64",
		"x86", "arm64", "beta", "alpha", "release", "rc", "app", "apps", "the", "for",
		"and", "desktop", "launcher", "client", "update", "updater", "helper", "version", "full", "green",
		"free", "pro", "plus", "official", "steam", "repack", "online", "pc", "microsoft", "common",
		"shared", "data", "files", "program", "programs", "users", "user", "system", "system32", "service",
		"services", "driver", "drivers", "runtime", "framework", "native", "host", "hosts", "core", "main",
		"base", "library", "lib", "libs", "module", "plugin", "plugins", "assets", "resources", "config",
		"settings", "cache", "temp", "logs", "bin", "uninstaller", "uninstall", "unins", "help", "安装包",
		"安装程序", "绿色版", "便携版", "免安装", "安装版", "最新版", "中文版", "启动器", "卸载", "卸载程序"
	};

	public static Dictionary<string, string> ReadZone(string filePath)
	{
		try
		{
			string text = ReadStreamText(filePath + ":Zone.Identifier");
			if (text == null)
			{
				return null;
			}
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			string[] array = text.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
			string[] array2 = array;
			foreach (string text2 in array2)
			{
				int num = text2.IndexOf('=');
				if (num > 0)
				{
					dictionary[text2.Substring(0, num).Trim()] = text2.Substring(num + 1).Trim();
				}
			}
			return dictionary;
		}
		catch
		{
			return null;
		}
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool ReadFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToRead, out uint lpNumberOfBytesRead, IntPtr lpOverlapped);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool CloseHandle(IntPtr hObject);

	private static string ReadStreamText(string streamPath)
	{
		IntPtr intPtr = CreateFileW(streamPath, 2147483648u, 7u, IntPtr.Zero, 3u, 128u, IntPtr.Zero);
		if (intPtr == new IntPtr(-1))
		{
			return null;
		}
		try
		{
			MemoryStream memoryStream = new MemoryStream();
			byte[] array = new byte[4096];
			uint lpNumberOfBytesRead;
			while (ReadFile(intPtr, array, (uint)array.Length, out lpNumberOfBytesRead, IntPtr.Zero) && lpNumberOfBytesRead != 0)
			{
				memoryStream.Write(array, 0, (int)lpNumberOfBytesRead);
				if (memoryStream.Length > 262144)
				{
					break;
				}
			}
			byte[] bytes = memoryStream.ToArray();
			return Encoding.UTF8.GetString(bytes);
		}
		finally
		{
			CloseHandle(intPtr);
		}
	}

	private static void AddAdsDownload(AnalysisResult r, string filePath, string label)
	{
		Dictionary<string, string> dictionary = ReadZone(filePath);
		if (dictionary == null)
		{
			return;
		}
		string value = "";
		string value2 = "";
		string value3 = "";
		dictionary.TryGetValue("ZoneId", out value);
		dictionary.TryGetValue("HostUrl", out value2);
		dictionary.TryGetValue("ReferrerUrl", out value3);
		if (!string.IsNullOrEmpty(value2) || !string.IsNullOrEmpty(value3))
		{
			DownloadInfo downloadInfo = new DownloadInfo();
			downloadInfo.Url = value2 ?? "";
			downloadInfo.Page = value3 ?? "";
			string text = "NTFS Zone.Identifier · " + label;
			if (!string.IsNullOrEmpty(value))
			{
				text = text + " · ZoneId=" + value + ((value == "3") ? "（Internet 下载）" : "");
			}
			downloadInfo.Source = text;
			AddDownload(r, downloadInfo);
		}
	}

	public static void AddDownload(AnalysisResult r, DownloadInfo d)
	{
		if (d == null || (d.Url == "" && d.Page == "" && d.Referrer == ""))
		{
			return;
		}
		foreach (DownloadInfo download in r.Downloads)
		{
			if (download.Url == d.Url && download.Page == d.Page && download.Referrer == d.Referrer && download.Source == d.Source)
			{
				return;
			}
		}
		if (r.Downloads.Count < 24)
		{
			r.Downloads.Add(d);
		}
	}

	public static string ResolveShortcut(string lnk, out string args, out string workingDir)
	{
		args = "";
		workingDir = "";
		try
		{
			Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
			object obj = Activator.CreateInstance(typeFromProgID);
			try
			{
				object obj2 = typeFromProgID.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, obj, new object[1] { lnk });
				try
				{
					string text = (string)typeFromProgID.InvokeMember("TargetPath", BindingFlags.GetProperty, null, obj2, null);
					args = ((string)typeFromProgID.InvokeMember("Arguments", BindingFlags.GetProperty, null, obj2, null)) ?? "";
					workingDir = ((string)typeFromProgID.InvokeMember("WorkingDirectory", BindingFlags.GetProperty, null, obj2, null)) ?? "";
					return text ?? "";
				}
				finally
				{
					Marshal.FinalReleaseComObject(obj2);
				}
			}
			finally
			{
				Marshal.FinalReleaseComObject(obj);
			}
		}
		catch
		{
			return "";
		}
	}

	public static string ResolveShortcutTarget(string lnk)
	{
		string args;
		string workingDir;
		return ResolveShortcut(lnk, out args, out workingDir);
	}

	private static bool LooksLikeFile(string p)
	{
		if (string.IsNullOrEmpty(p))
		{
			return false;
		}
		string text = Path.GetExtension(p).ToLowerInvariant();
		switch (text)
		{
		default:
			return text == ".msi";
		case ".exe":
		case ".bat":
		case ".cmd":
		case ".ps1":
		case ".vbs":
		case ".lnk":
			return true;
		}
	}

	private static string FindPathInArgs(string args)
	{
		if (string.IsNullOrEmpty(args))
		{
			return null;
		}
		try
		{
			foreach (Match item in Regex.Matches(args, "\"([^\"]+)\""))
			{
				string value = item.Groups[1].Value;
				if (LooksLikeFile(value) && (File.Exists(value) || Directory.Exists(value)))
				{
					return value;
				}
			}
			string[] array = args.Split(' ');
			foreach (string text in array)
			{
				string text2 = text.Trim('"');
				if (LooksLikeFile(text2) && (File.Exists(text2) || Directory.Exists(text2)))
				{
					return text2;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	public static string CleanStr(string s)
	{
		if (s == null)
		{
			return "";
		}
		s = s.Trim();
		if (s == "Unknown" || s == "未知")
		{
			return "";
		}
		return s;
	}

	public static string Norm(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder(s.Length);
		foreach (char c in s)
		{
			if (char.IsLetterOrDigit(c) || (c >= '一' && c <= '鿿'))
			{
				stringBuilder.Append(char.ToLowerInvariant(c));
			}
		}
		return stringBuilder.ToString();
	}

	private static bool HasCjk(string s)
	{
		for (int i = 0; i < s.Length; i++)
		{
			if (s[i] >= '一' && s[i] <= '鿿')
			{
				return true;
			}
		}
		return false;
	}

	public static string TrimSlash(string p)
	{
		if (p == null)
		{
			return "";
		}
		p = p.Trim();
		if (p.Length > 3)
		{
			p = p.TrimEnd('\\');
		}
		return p;
	}

	public static string NormPath(string p)
	{
		p = TrimSlash(Path.GetFullPath(p));
		return p.ToLowerInvariant();
	}

	public static string NormPathSafe(string p)
	{
		try
		{
			return NormPath(p);
		}
		catch
		{
			return TrimSlash(p).ToLowerInvariant();
		}
	}

	public static string LongPath(string p)
	{
		if (string.IsNullOrEmpty(p))
		{
			return p;
		}
		if (p.StartsWith("\\\\?\\"))
		{
			return p;
		}
		if (p.Length >= 240 && !p.StartsWith("\\\\"))
		{
			return "\\\\?\\" + p;
		}
		return p;
	}

	private static string[] SafeGetDirs(string dir)
	{
		try
		{
			return Directory.GetDirectories(dir);
		}
		catch
		{
			return new string[0];
		}
	}

	private static string ReadStr(RegistryKey k, string name)
	{
		try
		{
			object value = k.GetValue(name);
			if (value == null)
			{
				return "";
			}
			return value.ToString().Trim();
		}
		catch
		{
			return "";
		}
	}

	private static bool IsStopWord(string n)
	{
		for (int i = 0; i < KeyStopWords.Length; i++)
		{
			if (KeyStopWords[i] == n)
			{
				return true;
			}
		}
		return false;
	}

	private static void AddKey(List<string> keys, string s)
	{
		string text = Norm(s);
		if (text.Length >= 2 && (HasCjk(text) || text.Length >= 3) && !IsStopWord(text) && !keys.Contains(text))
		{
			keys.Add(text);
		}
	}

	private static List<string> BuildKeys(string fileNoExt, string product, string fileDesc, string display)
	{
		List<string> list = new List<string>();
		string[] array = new string[4] { fileNoExt, product, fileDesc, display };
		string[] array2 = array;
		foreach (string s in array2)
		{
			AddKey(list, s);
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(fileNoExt).Append(' ').Append(product)
			.Append(' ')
			.Append(fileDesc)
			.Append(' ')
			.Append(display);
		string[] array3 = Regex.Split(stringBuilder.ToString(), "[\\s\\-_\\.\\(\\)\\[\\]【】（）]+");
		List<string> list2 = new List<string>();
		string[] array4 = array3;
		foreach (string text in array4)
		{
			string text2 = text.Trim();
			if (text2.Length != 0 && !Regex.IsMatch(text2, "^[0-9]+(\\.[0-9]+)*$"))
			{
				string text3 = Norm(text2);
				if (text3.Length >= 3 && !IsStopWord(text3))
				{
					list2.Add(text3);
				}
			}
		}
		if (list2.Count > 0)
		{
			StringBuilder stringBuilder2 = new StringBuilder();
			foreach (string item in list2)
			{
				stringBuilder2.Append(item);
			}
			AddKey(list, stringBuilder2.ToString());
		}
		foreach (string item2 in list2)
		{
			if (item2.Length >= 4 || (item2.Length >= 2 && HasCjk(item2)))
			{
				AddKey(list, item2);
			}
		}
		list.Sort((string a, string b) => b.Length.CompareTo(a.Length));
		if (list.Count > 14)
		{
			list = list.GetRange(0, 14);
		}
		return list;
	}

	private static string FormatChromeTime(string s)
	{
		if (!long.TryParse(s, out var result) || result <= 0)
		{
			return "";
		}
		try
		{
			DateTime dateTime = new DateTime(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddTicks(result * 10).ToLocalTime();
			if (dateTime.Year < 2000 || dateTime.Year > 2100)
			{
				return "";
			}
			return dateTime.ToString("yyyy-MM-dd HH:mm");
		}
		catch
		{
			return "";
		}
	}

	private static void ScanBrowsers(AnalysisResult r, string targetPath, string droppedPath, bool isDir, List<string> keys)
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		List<string[]> list = new List<string[]>();
		list.Add(new string[2]
		{
			"Microsoft Edge",
			Path.Combine(folderPath, "Microsoft\\Edge\\User Data")
		});
		list.Add(new string[2]
		{
			"Google Chrome",
			Path.Combine(folderPath, "Google\\Chrome\\User Data")
		});
		list.Add(new string[2]
		{
			"Brave",
			Path.Combine(folderPath, "BraveSoftware\\Brave-Browser\\User Data")
		});
		list.Add(new string[2]
		{
			"360 极速浏览器",
			Path.Combine(folderPath, "360Chrome\\Chrome\\User Data")
		});
		list.Add(new string[2]
		{
			"360 极速浏览器X",
			Path.Combine(folderPath, "360ChromeX\\Chrome\\User Data")
		});
		list.Add(new string[2]
		{
			"QQ 浏览器",
			Path.Combine(folderPath, "Tencent\\QQBrowser\\User Data")
		});
		list.Add(new string[2]
		{
			"Opera",
			Path.Combine(folderPath2, "Opera Software\\Opera Stable")
		});
		list.Add(new string[2]
		{
			"Chromium",
			Path.Combine(folderPath, "Chromium\\User Data")
		});
		list.Add(new string[2]
		{
			"Vivaldi",
			Path.Combine(folderPath, "Vivaldi\\User Data")
		});
		list.Add(new string[2]
		{
			"360 安全浏览器",
			Path.Combine(folderPath2, "360se6\\User Data")
		});
		list.Add(new string[2]
		{
			"2345 浏览器",
			Path.Combine(folderPath2, "2345Explorer\\User Data")
		});
		list.Add(new string[2]
		{
			"猎豹浏览器",
			Path.Combine(folderPath, "liebao\\User Data")
		});
		list.Add(new string[2]
		{
			"夸克浏览器",
			Path.Combine(folderPath, "Quark\\User Data")
		});
		list.Add(new string[2]
		{
			"夸克浏览器",
			Path.Combine(folderPath, "QuarkPC\\User Data")
		});
		list.Add(new string[2]
		{
			"搜狗浏览器",
			Path.Combine(folderPath2, "SogouExplorer\\User Data")
		});
		foreach (string[] item in list)
		{
			string text = item[1];
			try
			{
				if (!Directory.Exists(text))
				{
					continue;
				}
				if (File.Exists(Path.Combine(text, "History")))
				{
					ScanChromiumHistory(Path.Combine(text, "History"), item[0], "默认配置", r, targetPath, droppedPath, isDir, keys);
				}
				string[] array = SafeGetDirs(text);
				foreach (string text2 in array)
				{
					try
					{
						if (File.Exists(Path.Combine(text2, "History")))
						{
							string fileName = Path.GetFileName(text2);
							if (!fileName.StartsWith("System Profile", StringComparison.OrdinalIgnoreCase) && !fileName.StartsWith("Guest Profile", StringComparison.OrdinalIgnoreCase))
							{
								ScanChromiumHistory(Path.Combine(text2, "History"), item[0], fileName, r, targetPath, droppedPath, isDir, keys);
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
		try
		{
			string path = Path.Combine(folderPath2, "Mozilla\\Firefox\\Profiles");
			if (!Directory.Exists(path))
			{
				return;
			}
			string[] directories = Directory.GetDirectories(path);
			foreach (string text3 in directories)
			{
				string text4 = Path.Combine(text3, "places.sqlite");
				if (File.Exists(text4))
				{
					ScanFirefoxHistory(text4, Path.GetFileName(text3), r, targetPath, droppedPath, isDir, keys);
				}
			}
		}
		catch
		{
		}
	}

	private static void ScanChromiumHistory(string histPath, string browserName, string profileName, AnalysisResult r, string targetPath, string droppedPath, bool isDir, List<string> keys)
	{
		string text = Path.Combine(Path.GetTempPath(), "apptrace_h_" + Guid.NewGuid().ToString("N") + ".db");
		try
		{
			File.Copy(histPath, text, overwrite: true);
			List<string[]> list = Native.Query(text, "SELECT IFNULL(d.target_path,''), IFNULL(d.tab_url,''), IFNULL(d.referrer,''), IFNULL(d.site_url,''), IFNULL(c.url,''), CAST(IFNULL(d.start_time,0) AS TEXT) FROM downloads d LEFT JOIN downloads_url_chains c ON c.id = d.id ORDER BY d.id DESC");
			if (list == null)
			{
				list = Native.Query(text, "SELECT IFNULL(d.target_path,''), IFNULL(d.tab_url,''), '', '', IFNULL(c.url,''), CAST(IFNULL(d.start_time,0) AS TEXT) FROM downloads d LEFT JOIN downloads_url_chains c ON c.id = d.id ORDER BY d.id DESC");
			}
			if (list == null)
			{
				return;
			}
			string fileName = Path.GetFileName(targetPath);
			string text2 = NormPathSafe(targetPath);
			string text3 = NormPathSafe(droppedPath);
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (string[] item2 in list)
			{
				string text4 = item2[0];
				if (text4 == "")
				{
					continue;
				}
				string text5 = NormPathSafe(text4);
				string text6 = "";
				try
				{
					text6 = Path.GetFileName(text4);
				}
				catch
				{
				}
				int num = 0;
				if (text5 == text2 || text5 == text3)
				{
					num = 2;
				}
				else if (isDir && text5.Length > text2.Length && text5.StartsWith(text2 + "\\"))
				{
					num = 2;
				}
				else if (!isDir && fileName.Length >= 4 && string.Equals(text6, fileName, StringComparison.OrdinalIgnoreCase))
				{
					num = 2;
				}
				else
				{
					string text7 = Norm(text6);
					if (text7.Length >= 3)
					{
						for (int i = 0; i < keys.Count; i++)
						{
							string text8 = keys[i];
							if (text8.Length >= 4 && text7.Contains(text8))
							{
								num = 1;
								break;
							}
						}
					}
				}
				if (num == 0)
				{
					continue;
				}
				string text9 = item2[4];
				string text10 = item2[1];
				string text11 = item2[2];
				string text12 = item2[3];
				DownloadInfo downloadInfo = new DownloadInfo();
				bool flag = text9.StartsWith("blob:", StringComparison.OrdinalIgnoreCase);
				if (text9 != "" && !flag)
				{
					downloadInfo.Url = text9;
				}
				if (text10 != "")
				{
					downloadInfo.Page = text10;
				}
				else if (text12 != "")
				{
					downloadInfo.Page = text12;
				}
				if (text11 != "" && Norm(text11) != Norm(downloadInfo.Page))
				{
					downloadInfo.Referrer = text11;
				}
				if (flag && downloadInfo.Page == "" && text10 != "")
				{
					downloadInfo.Page = text10;
				}
				if (!(downloadInfo.Url == "") || !(downloadInfo.Page == ""))
				{
					downloadInfo.Source = browserName + " 下载记录 · " + profileName + ((num == 1) ? " · 按文件名匹配（仅供参考）" : "") + (flag ? " · blob 内嵌下载" : "");
					downloadInfo.Time = FormatChromeTime(item2[5]);
					string item = (downloadInfo.Url + "|" + downloadInfo.Page + "|" + downloadInfo.Referrer).ToLowerInvariant();
					if (!hashSet.Contains(item))
					{
						hashSet.Add(item);
						AddDownload(r, downloadInfo);
					}
				}
			}
		}
		catch
		{
		}
		finally
		{
			try
			{
				File.Delete(text);
			}
			catch
			{
			}
		}
	}

	private static void ScanFirefoxHistory(string dbPath, string prof, AnalysisResult r, string targetPath, string droppedPath, bool isDir, List<string> keys)
	{
		string text = Path.Combine(Path.GetTempPath(), "apptrace_ff_" + Guid.NewGuid().ToString("N") + ".db");
		try
		{
			File.Copy(dbPath, text, overwrite: true);
			List<string[]> list = Native.Query(text, "SELECT IFNULL(a.content,''), IFNULL(p.url,'') FROM moz_annos a JOIN moz_places p ON p.id = a.place_id JOIN moz_anno_attributes t ON t.id = a.anno_attribute_id WHERE t.name LIKE 'downloads/destinationFileURI%'");
			if (list == null)
			{
				return;
			}
			string text2 = NormPathSafe(targetPath);
			string text3 = NormPathSafe(droppedPath);
			string fileName = Path.GetFileName(targetPath);
			foreach (string[] item in list)
			{
				string text4 = item[0];
				string page = item[1];
				if (!(text4 == ""))
				{
					string text5 = "";
					try
					{
						text5 = ((!text4.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) ? text4 : new Uri(text4).LocalPath);
					}
					catch
					{
						continue;
					}
					string text6 = NormPathSafe(text5);
					bool flag = text6 == text2 || text6 == text3;
					if (!flag && !isDir && fileName.Length >= 4 && string.Equals(Path.GetFileName(text5), fileName, StringComparison.OrdinalIgnoreCase))
					{
						flag = true;
					}
					if (flag)
					{
						DownloadInfo downloadInfo = new DownloadInfo();
						downloadInfo.Page = page;
						downloadInfo.Source = "Firefox 下载记录 · " + prof;
						AddDownload(r, downloadInfo);
					}
				}
			}
		}
		catch
		{
		}
		finally
		{
			try
			{
				File.Delete(text);
			}
			catch
			{
			}
		}
	}

	private static void ScanInstallerCandidates(AnalysisResult r, List<string> keys, string targetPath)
	{
		if (keys.Count == 0)
		{
			return;
		}
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		string[] array = new string[3]
		{
			Path.Combine(folderPath, "Downloads"),
			Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
			Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
		};
		string text = NormPathSafe(targetPath);
		int num = 0;
		string[] array2 = array;
		foreach (string text2 in array2)
		{
			if (num >= 4)
			{
				break;
			}
			if (!Directory.Exists(text2))
			{
				continue;
			}
			string[] files;
			try
			{
				files = Directory.GetFiles(text2);
			}
			catch
			{
				continue;
			}
			string[] array3 = files;
			foreach (string text3 in array3)
			{
				if (num >= 4)
				{
					break;
				}
				switch (Path.GetExtension(text3).ToLowerInvariant())
				{
				case ".lnk":
				case ".url":
				case ".exe.tmp":
					continue;
				}
				if (NormPathSafe(text3) == text)
				{
					continue;
				}
				string text4 = Norm(Path.GetFileNameWithoutExtension(text3));
				if (text4.Length < 2)
				{
					continue;
				}
				bool flag = false;
				for (int k = 0; k < keys.Count; k++)
				{
					string text5 = keys[k];
					if (text5.Length >= 3 && text4.Contains(text5))
					{
						flag = true;
						break;
					}
				}
				if (!flag)
				{
					continue;
				}
				Dictionary<string, string> dictionary = ReadZone(text3);
				if (dictionary == null)
				{
					continue;
				}
				string value = "";
				string value2 = "";
				dictionary.TryGetValue("HostUrl", out value);
				dictionary.TryGetValue("ReferrerUrl", out value2);
				if (!string.IsNullOrEmpty(value) || !string.IsNullOrEmpty(value2))
				{
					DownloadInfo downloadInfo = new DownloadInfo();
					downloadInfo.Url = value ?? "";
					downloadInfo.Page = value2 ?? "";
					downloadInfo.Source = (text2.EndsWith("Downloads", StringComparison.OrdinalIgnoreCase) ? "下载目录里的安装包：" : "桌面上的文件：") + Path.GetFileName(text3);
					try
					{
						downloadInfo.Time = File.GetLastWriteTime(text3).ToString("yyyy-MM-dd HH:mm");
					}
					catch
					{
					}
					AddDownload(r, downloadInfo);
					num++;
				}
			}
		}
	}

	private static string ParseIconPath(string displayIcon)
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
		return text.Trim().Trim('"');
	}

	private static bool UninstallStrongMatch(RegHit h, string targetLow, string exeDirLow)
	{
		string text = TrimSlash((h.InstallLocation ?? "").Trim().Trim('"'));
		if (text.Length > 3 && !IsUnderWindows(text) && !IsContainerDir(text))
		{
			string text2 = NormPathSafe(text);
			if (targetLow == text2 || targetLow.StartsWith(text2 + "\\"))
			{
				return true;
			}
		}
		string text3 = ParseIconPath(h.DisplayIcon);
		if (text3.Length > 3)
		{
			string text4 = NormPathSafe(text3);
			if (text4 == targetLow || text4.StartsWith(exeDirLow + "\\") || (exeDirLow.Length > 3 && text4 == exeDirLow))
			{
				return true;
			}
		}
		return false;
	}

	private static void ScanRegistry(AnalysisResult r, string targetPath, bool isDir, List<string> keys)
	{
		string text = NormPathSafe(targetPath);
		string text2 = (isDir ? text : NormPathSafe(Path.GetDirectoryName(targetPath) ?? ""));
		string text3 = Path.GetFileName(targetPath).ToLowerInvariant();
		HashSet<string> hashSet = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
		List<RegHit> list = new List<RegHit>();
		List<RegHit> list2 = new List<RegHit>();
		RegistryHive[] array = new RegistryHive[3]
		{
			RegistryHive.CurrentUser,
			RegistryHive.LocalMachine,
			RegistryHive.LocalMachine
		};
		string[] array2 = new string[3] { "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall", "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall", "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Uninstall" };
		for (int i = 0; i < array.Length; i++)
		{
			try
			{
				using RegistryKey registryKey = RegistryKey.OpenBaseKey(array[i], RegistryView.Registry64);
				using RegistryKey registryKey2 = registryKey.OpenSubKey(array2[i]);
				if (registryKey2 == null)
				{
					continue;
				}
				string[] subKeyNames = registryKey2.GetSubKeyNames();
				string[] array3 = subKeyNames;
				foreach (string name in array3)
				{
					try
					{
						using RegistryKey registryKey3 = registryKey2.OpenSubKey(name);
						if (registryKey3 == null || ReadStr(registryKey3, "SystemComponent") == "1" || ReadStr(registryKey3, "ParentKeyName") != "")
						{
							continue;
						}
						RegHit regHit = new RegHit();
						regHit.KeyName = registryKey3.Name;
						regHit.DisplayName = ReadStr(registryKey3, "DisplayName");
						regHit.DisplayVersion = ReadStr(registryKey3, "DisplayVersion");
						regHit.Publisher = ReadStr(registryKey3, "Publisher");
						regHit.InstallLocation = ReadStr(registryKey3, "InstallLocation");
						regHit.DisplayIcon = ReadStr(registryKey3, "DisplayIcon");
						regHit.UninstallString = ReadStr(registryKey3, "UninstallString");
						regHit.QuietUninstallString = ReadStr(registryKey3, "QuietUninstallString");
						regHit.InstallDate = ReadStr(registryKey3, "InstallDate");
						if (regHit.UninstallString == "" && regHit.DisplayName == "")
						{
							continue;
						}
						if (UninstallStrongMatch(regHit, text, text2))
						{
							list.Add(regHit);
							continue;
						}
						string text4 = Norm(regHit.DisplayName);
						if (text4.Length >= 2 && (text4 == Norm(r.DisplayName) || hashSet.Contains(text4)))
						{
							list2.Add(regHit);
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
		RegHit regHit2 = null;
		if (list.Count > 0)
		{
			regHit2 = list[0];
			int num = (regHit2.InstallLocation ?? "").Length;
			for (int k = 1; k < list.Count; k++)
			{
				int length = (list[k].InstallLocation ?? "").Length;
				if (length > num)
				{
					num = length;
					regHit2 = list[k];
				}
			}
		}
		else if (list2.Count > 0)
		{
			regHit2 = list2[0];
		}
		if (regHit2 != null)
		{
			r.UninstallString = regHit2.UninstallString;
			r.QuietUninstallString = regHit2.QuietUninstallString;
			r.InstallDateFromReg = regHit2.InstallDate;
			r.UninstallKeyPath = regHit2.KeyName;
			r.UninstallDisplayName = regHit2.DisplayName;
			string text5 = TrimSlash((regHit2.InstallLocation ?? "").Trim().Trim('"'));
			if (text5.Length > 3 && Directory.Exists(text5) && !IsUnderWindows(text5) && !IsContainerDir(text5))
			{
				r.InstallLocationFromReg = text5;
			}
			string text6 = regHit2.DisplayName;
			if (regHit2.DisplayVersion != "")
			{
				text6 = text6 + "  v" + regHit2.DisplayVersion;
			}
			if (regHit2.Publisher != "")
			{
				text6 = text6 + "  ·  " + regHit2.Publisher;
			}
			if (r.InstallLocationFromReg == "")
			{
				text6 += "  ·  安装位置未登记";
			}
			r.RegEntries.Add(new PathEntry
			{
				Kind = "卸载信息",
				Path = regHit2.KeyName,
				Note = text6,
				IsRegistry = true,
				Deletable = true
			});
		}
		if (!isDir && text3.EndsWith(".exe"))
		{
			RegistryHive[] array4 = new RegistryHive[3]
			{
				RegistryHive.LocalMachine,
				RegistryHive.LocalMachine,
				RegistryHive.CurrentUser
			};
			string[] array5 = new string[3]
			{
				"SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\App Paths\\" + text3,
				"SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\App Paths\\" + text3,
				"Software\\Microsoft\\Windows\\CurrentVersion\\App Paths\\" + text3
			};
			for (int l = 0; l < 3; l++)
			{
				try
				{
					using RegistryKey registryKey4 = RegistryKey.OpenBaseKey(array4[l], RegistryView.Registry64);
					using RegistryKey registryKey5 = registryKey4.OpenSubKey(array5[l]);
					if (registryKey5 != null)
					{
						string text7 = ReadStr(registryKey5, "");
						if (!(text7 == "") && NormPathSafe(text7.Trim().Trim('"')) == text)
						{
							r.RegEntries.Add(new PathEntry
							{
								Kind = "App Paths",
								Path = registryKey5.Name,
								Note = "默认值 → " + text7,
								IsRegistry = true,
								Deletable = true
							});
							break;
						}
					}
				}
				catch
				{
				}
			}
		}
		RegistryHive[] array6 = new RegistryHive[3]
		{
			RegistryHive.CurrentUser,
			RegistryHive.LocalMachine,
			RegistryHive.LocalMachine
		};
		string[] array7 = new string[3] { "Software\\Microsoft\\Windows\\CurrentVersion\\Run", "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run", "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Run" };
		for (int m = 0; m < 3; m++)
		{
			try
			{
				using RegistryKey registryKey6 = RegistryKey.OpenBaseKey(array6[m], RegistryView.Registry64);
				using RegistryKey registryKey7 = registryKey6.OpenSubKey(array7[m]);
				if (registryKey7 == null)
				{
					continue;
				}
				string[] array3 = registryKey7.GetValueNames();
				foreach (string text8 in array3)
				{
					string text9 = ReadStr(registryKey7, text8);
					if (!(text9 == ""))
					{
						string text10 = text9.ToLowerInvariant();
						bool flag = false;
						if (text.Length > 3 && text10.IndexOf(text, StringComparison.Ordinal) >= 0)
						{
							flag = true;
						}
						else if (text2.Length > 6 && !IsUnderWindows(text2) && !IsContainerDir(text2) && text10.IndexOf(text2, StringComparison.Ordinal) >= 0)
						{
							flag = true;
						}
						if (flag)
						{
							r.RegEntries.Add(new PathEntry
							{
								Kind = "开机启动项",
								Path = registryKey7.Name,
								RegValueName = text8,
								IsRegValue = true,
								Note = text9,
								IsRegistry = true,
								Deletable = true
							});
						}
					}
				}
			}
			catch
			{
			}
		}
		HashSet<string> hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (PathEntry regEntry in r.RegEntries)
		{
			hashSet2.Add(regEntry.Path);
		}
		RegistryHive[] array8 = new RegistryHive[3]
		{
			RegistryHive.CurrentUser,
			RegistryHive.LocalMachine,
			RegistryHive.LocalMachine
		};
		string[] array9 = new string[3] { "Software", "SOFTWARE", "SOFTWARE\\WOW6432Node" };
		for (int n = 0; n < 3; n++)
		{
			try
			{
				using RegistryKey registryKey8 = RegistryKey.OpenBaseKey(array8[n], RegistryView.Registry64);
				using RegistryKey registryKey9 = registryKey8.OpenSubKey(array9[n]);
				if (registryKey9 == null)
				{
					continue;
				}
				string[] array3 = registryKey9.GetSubKeyNames();
				foreach (string text11 in array3)
				{
					string text12 = Norm(text11);
					if (text12.Length < 2 || !hashSet.Contains(text12))
					{
						continue;
					}
					try
					{
						using RegistryKey registryKey10 = registryKey9.OpenSubKey(text11);
						if (registryKey10 != null)
						{
							string name2 = registryKey10.Name;
							if (!hashSet2.Contains(name2))
							{
								hashSet2.Add(name2);
								r.RegEntries.Add(new PathEntry
								{
									Kind = "注册表配置",
									Path = name2,
									Note = "名称与程序匹配的配置项 · 点击可复制",
									IsRegistry = true,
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
			catch
			{
			}
		}
	}

	private static bool DirMatchesName(string dirName, List<string> keys)
	{
		string text = Norm(dirName);
		if (text.Length < 2)
		{
			return false;
		}
		for (int i = 0; i < keys.Count; i++)
		{
			string text2 = keys[i];
			if (text == text2)
			{
				return true;
			}
			if (text2.Length >= 5 && text.Length >= 5 && (text.StartsWith(text2) || text.Contains(text2)))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsCacheDirName(string nm)
	{
		switch (nm)
		{
		case "cache":
		case "caches":
		case "cacheddata":
		case "cachestorage":
		case "cache_data":
			return true;
		default:
			if (nm.EndsWith("cache"))
			{
				return true;
			}
			switch (nm)
			{
			case "service worker":
			case "crashpad":
			case "crashdumps":
			case "dumps":
			case "minidumps":
				return true;
			case "logs":
			case "log":
			case "temp":
			case "tmp":
			case "blob_storage":
				return true;
			default:
				return false;
			}
		}
	}

	private static bool IsContainerDir(string dir)
	{
		if (string.IsNullOrEmpty(dir))
		{
			return true;
		}
		if (IsUnderWindows(dir))
		{
			return true;
		}
		string text = NormPathSafe(dir);
		if (text.Length <= 3)
		{
			return true;
		}
		string text2 = "";
		try
		{
			text2 = Path.GetFileName(text);
		}
		catch
		{
		}
		switch (text2)
		{
		case "downloads":
		case "desktop":
		case "documents":
		case "桌面":
		case "下载":
		case "文档":
			return true;
		default:
			switch (text + "\\")
			{
			case "c:\\downloads\\":
			case "d:\\downloads\\":
			case "e:\\downloads\\":
			case "f:\\downloads\\":
				return true;
			default:
			{
				List<string> list = new List<string>();
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.Personal));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.Programs));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu));
				list.Add(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu));
				string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
				string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
				string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				list.Add(Path.Combine(folderPath, "Programs"));
				list.Add(Path.Combine(folderPath, "Temp"));
				list.Add(Path.Combine(folderPath, "Microsoft"));
				list.Add(Path.Combine(folderPath2, "Microsoft"));
				list.Add(Path.Combine(folderPath3, "Downloads"));
				list.Add(Path.Combine(folderPath3, "Desktop"));
				list.Add(Path.Combine(folderPath3, "Documents"));
				foreach (string item in list)
				{
					if (!string.IsNullOrEmpty(item) && NormPathSafe(item) == text)
					{
						return true;
					}
				}
				return false;
			}
			}
		}
	}

	private static bool IsUnderWindows(string p)
	{
		try
		{
			string text = NormPathSafe(p);
			string text2 = NormPathSafe(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
			return text == text2 || text.StartsWith(text2 + "\\");
		}
		catch
		{
			return false;
		}
	}

	/// <summary>是否为系统 / 用户关键目录根（磁盘根、Windows、Program Files、ProgramData、Users 及其用户配置文件根）。</summary>
	private static bool IsSystemCriticalRoot(string p)
	{
		try
		{
			if (string.IsNullOrEmpty(p))
			{
				return false;
			}
			string text = NormPathSafe(p);
			if (text.Length == 2 && text[1] == ':')
			{
				return true;
			}
			string text2 = NormPathSafe(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
			if (!string.IsNullOrEmpty(text2) && text == text2)
			{
				return true;
			}
			string[] array = new string[3]
			{
				Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
				Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
				Environment.GetEnvironmentVariable("ProgramData") ?? ""
			};
			string[] array2 = array;
			foreach (string text3 in array2)
			{
				if (!string.IsNullOrEmpty(text3) && text == NormPathSafe(text3))
				{
					return true;
				}
			}
			string text4 = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			if (!string.IsNullOrEmpty(text4))
			{
				string text5 = Path.GetDirectoryName(text4);
				if (!string.IsNullOrEmpty(text5))
				{
					string text6 = NormPathSafe(text5);
					if (text == text6)
					{
						return true;
					}
					if (text.StartsWith(text6 + "\\", StringComparison.Ordinal))
					{
						string text7 = text.Substring(text6.Length + 1);
						if (text7.Length > 0 && text7.IndexOf('\\') < 0)
						{
							return true;
						}
					}
				}
			}
			return false;
		}
		catch
		{
			return false;
		}
	}

	private static string ShortDirName(string p)
	{
		try
		{
			return Path.GetFileName(TrimSlash(p));
		}
		catch
		{
			return p;
		}
	}

	private static void ScanCaches(PathEntry parentDir, List<PathEntry> raw)
	{
		List<string> list = new List<string>();
		List<int> list2 = new List<int>();
		list.Add(parentDir.Path);
		list2.Add(0);
		int num = 0;
		int num2 = 0;
		string text = ShortDirName(parentDir.Path);
		while (num < list.Count && num2 < 8)
		{
			string text2 = list[num];
			int num3 = list2[num];
			num++;
			if (num3 >= 1)
			{
				string nm = Path.GetFileName(text2).ToLowerInvariant();
				if (IsCacheDirName(nm))
				{
					raw.Add(new PathEntry
					{
						Kind = "缓存",
						Path = text2,
						IsDir = true,
						Deletable = false,
						Note = "缓存目录 · 位于「" + text + "」内"
					});
					num2++;
					continue;
				}
			}
			if (num3 >= 3)
			{
				continue;
			}
			string[] array = SafeGetDirs(text2);
			string[] array2 = array;
			foreach (string text3 in array2)
			{
				try
				{
					if ((File.GetAttributes(text3) & FileAttributes.ReparsePoint) != 0)
					{
						continue;
					}
				}
				catch
				{
					continue;
				}
				if (list.Count > 3000)
				{
					break;
				}
				list.Add(text3);
				list2.Add(num3 + 1);
			}
		}
	}

	private static List<string> FindDataDirs(AnalysisResult r, string targetPath, bool isDir, List<string> keys, string installDir)
	{
		List<string> result = new List<string>();
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
		string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
		string text = Path.Combine(folderPath, "Programs");
		string installLow = ((installDir != null) ? NormPathSafe(installDir) : "");
		Action<string> action = (string dir) =>
		{
			string text9 = NormPathSafe(dir);
			if (text9.Length > 3 && (!(installLow != "") || (!(text9 == installLow) && !text9.StartsWith(installLow + "\\"))) && !seen.Contains(text9))
			{
				seen.Add(text9);
				result.Add(TrimSlash(dir));
			}
		};
		string[] array = new string[4] { folderPath2, folderPath, folderPath3, text };
		string[] array2 = new string[7] { "temp", "packages", "connecteddevicesplatform", "publishers", "virtualstore", "history", "regid" };
		string[] array3 = array;
		foreach (string text2 in array3)
		{
			if (!Directory.Exists(text2))
			{
				continue;
			}
			string[] array4 = SafeGetDirs(text2);
			foreach (string text3 in array4)
			{
				string fileName = Path.GetFileName(text3);
				string text4 = fileName.ToLowerInvariant();
				bool flag = false;
				for (int num3 = 0; num3 < array2.Length; num3++)
				{
					if (text4 == array2[num3])
					{
						flag = true;
						break;
					}
				}
				if (flag)
				{
					continue;
				}
				if (DirMatchesName(fileName, keys))
				{
					action(text3);
					continue;
				}
				string[] array5 = SafeGetDirs(text3);
				foreach (string text5 in array5)
				{
					string fileName2 = Path.GetFileName(text5);
					if (DirMatchesName(fileName2, keys))
					{
						action(text5);
					}
				}
			}
		}
		if (!isDir)
		{
			string text6 = Path.GetFileName(targetPath).ToLowerInvariant();
			string text7 = null;
			switch (text6)
			{
			case "chrome.exe":
				text7 = "L|Google\\Chrome";
				break;
			case "msedge.exe":
				text7 = "L|Microsoft\\Edge";
				break;
			case "brave.exe":
				text7 = "L|BraveSoftware\\Brave-Browser";
				break;
			case "firefox.exe":
				text7 = "R|Mozilla\\Firefox";
				break;
			case "opera.exe":
				text7 = "R|Opera Software\\Opera Stable";
				break;
			case "telegram.exe":
				text7 = "R|Telegram Desktop";
				break;
			case "code.exe":
				text7 = "R|Code";
				break;
			}
			if (text7 != null)
			{
				string text8 = (text7.StartsWith("L|") ? Path.Combine(folderPath, text7.Substring(2)) : Path.Combine(folderPath2, text7.Substring(2)));
				if (Directory.Exists(text8))
				{
					action(text8);
				}
			}
		}
		if (result.Count > 10)
		{
			result = result.GetRange(0, 10);
		}
		return result;
	}

	private static void CollectLnks(string dir, int depth, List<string> list)
	{
		if (depth <= 0 || list.Count > 600)
		{
			return;
		}
		try
		{
			if (Directory.Exists(dir))
			{
				string[] files = Directory.GetFiles(dir, "*.lnk");
				foreach (string item in files)
				{
					list.Add(item);
				}
				string[] directories = Directory.GetDirectories(dir);
				foreach (string dir2 in directories)
				{
					CollectLnks(dir2, depth - 1, list);
				}
			}
		}
		catch
		{
		}
	}

	private static void ScanStartMenuFolders(string root, List<string> keys, List<PathEntry> raw)
	{
		if (!Directory.Exists(root))
		{
			return;
		}
		string[] array = SafeGetDirs(root);
		foreach (string text in array)
		{
			if (DirMatchesName(Path.GetFileName(text), keys))
			{
				raw.Add(new PathEntry
				{
					Kind = "开始菜单",
					Path = text,
					IsDir = true,
					Deletable = true
				});
				continue;
			}
			string[] array2 = SafeGetDirs(text);
			foreach (string path in array2)
			{
				if (DirMatchesName(Path.GetFileName(path), keys))
				{
					raw.Add(new PathEntry
					{
						Kind = "开始菜单",
						Path = path,
						IsDir = true,
						Deletable = true
					});
				}
			}
		}
	}

	private static void ScanShortcuts(AnalysisResult r, string droppedPath, string targetLow, List<string> keys, List<PathEntry> raw)
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
		string folderPath2 = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
		string folderPath3 = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
		string folderPath4 = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
		string folderPath5 = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
		string folderPath6 = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);
		List<string> list = new List<string>();
		CollectLnks(folderPath, 1, list);
		CollectLnks(folderPath2, 1, list);
		CollectLnks(folderPath3, 3, list);
		CollectLnks(folderPath4, 3, list);
		CollectLnks(folderPath5, 1, list);
		CollectLnks(folderPath6, 1, list);
		string text = NormPathSafe(droppedPath);
		string text2 = NormPathSafe(folderPath5);
		string text3 = NormPathSafe(folderPath6);
		foreach (string item in list)
		{
			if (NormPathSafe(item) == text)
			{
				continue;
			}
			string text4 = ResolveShortcutTarget(item);
			if (!(text4 == "") && NormPathSafe(text4) == targetLow)
			{
				string text5 = NormPathSafe(item);
				if ((text2.Length > 3 && text5.StartsWith(text2 + "\\")) || (text3.Length > 3 && text5.StartsWith(text3 + "\\")))
				{
					raw.Add(new PathEntry
					{
						Kind = "开机启动项",
						Path = item,
						Note = "启动文件夹快捷方式",
						Deletable = true
					});
				}
				else
				{
					raw.Add(new PathEntry
					{
						Kind = "快捷方式",
						Path = item,
						Deletable = true
					});
				}
			}
		}
		ScanStartMenuFolders(folderPath3, keys, raw);
		ScanStartMenuFolders(folderPath4, keys, raw);
	}

	public static long DirSize(string dir)
	{
		long num = 0L;
		Stack<string> stack = new Stack<string>();
		stack.Push(LongPath(dir));
		while (stack.Count > 0)
		{
			string path = stack.Pop();
			string[] array;
			try
			{
				array = Directory.GetFiles(path);
			}
			catch
			{
				array = new string[0];
			}
			for (int i = 0; i < array.Length; i++)
			{
				try
				{
					num += new FileInfo(array[i]).Length;
				}
				catch
				{
				}
			}
			string[] array2;
			try
			{
				array2 = Directory.GetDirectories(path);
			}
			catch
			{
				array2 = new string[0];
			}
			for (int j = 0; j < array2.Length; j++)
			{
				try
				{
					FileAttributes attributes = File.GetAttributes(array2[j]);
					if ((attributes & FileAttributes.ReparsePoint) == 0)
					{
						stack.Push(array2[j]);
					}
				}
				catch
				{
				}
			}
		}
		return num;
	}

	private static void FinalizeEntries(AnalysisResult r, List<PathEntry> raw, Action<string> progress)
	{
		List<PathEntry> list = new List<PathEntry>();
		Dictionary<string, PathEntry> dictionary = new Dictionary<string, PathEntry>(StringComparer.OrdinalIgnoreCase);
		foreach (PathEntry item in raw)
		{
			if (string.IsNullOrEmpty(item.Path))
			{
				continue;
			}
			string text = NormPathSafe(item.Path);
			if (text == "")
			{
				continue;
			}
			if (dictionary.ContainsKey(text))
			{
				PathEntry pathEntry = dictionary[text];
				if (pathEntry.Kind == "缓存" && item.Kind != "缓存")
				{
					pathEntry.Kind = item.Kind;
					pathEntry.Note = item.Note;
					pathEntry.Deletable = item.Deletable;
					pathEntry.IsDir = item.IsDir;
				}
				else if (item.Deletable)
				{
					pathEntry.Deletable = true;
				}
			}
			else
			{
				item.Path = TrimSlash(item.Path);
				dictionary[text] = item;
				list.Add(item);
			}
		}
		for (int i = 0; i < list.Count; i++)
		{
			PathEntry pathEntry2 = list[i];
			if (pathEntry2.IsDir)
			{
				pathEntry2.Exists = Directory.Exists(pathEntry2.Path);
				if (!pathEntry2.Exists && File.Exists(pathEntry2.Path))
				{
					pathEntry2.IsDir = false;
					pathEntry2.Exists = true;
				}
			}
			else
			{
				pathEntry2.Exists = File.Exists(pathEntry2.Path);
				if (!pathEntry2.Exists && Directory.Exists(pathEntry2.Path))
				{
					pathEntry2.IsDir = true;
					pathEntry2.Exists = true;
				}
			}
		}
		for (int j = 0; j < list.Count; j++)
		{
			PathEntry pathEntry3 = list[j];
			string text2 = NormPathSafe(pathEntry3.Path);
			for (int k = 0; k < list.Count; k++)
			{
				if (j == k)
				{
					continue;
				}
				PathEntry pathEntry4 = list[k];
				if (pathEntry4.IsDir)
				{
					string text3 = NormPathSafe(pathEntry4.Path);
					if (text2.Length > text3.Length && text2.StartsWith(text3 + "\\"))
					{
						pathEntry3.Nested = true;
						pathEntry3.Included = false;
						break;
					}
				}
			}
			if (pathEntry3.Nested)
			{
				if (pathEntry3.Kind == "缓存")
				{
					pathEntry3.Note = "缓存目录 · 已计入上级，不重复统计";
				}
				else
				{
					pathEntry3.Note = ((pathEntry3.Note == "") ? "" : (pathEntry3.Note + " · ")) + "已包含在上级目录中，不重复统计";
				}
			}
			if (pathEntry3.Exists && IsUnderWindows(pathEntry3.Path))
			{
				pathEntry3.Deletable = false;
				pathEntry3.Note = ((pathEntry3.Note == "") ? "" : (pathEntry3.Note + " · ")) + "系统目录文件，已禁止一键删除";
			}
		}
		for (int l = 0; l < list.Count; l++)
		{
			PathEntry pathEntry5 = list[l];
			if (!pathEntry5.Exists)
			{
				pathEntry5.Bytes = 0L;
				continue;
			}
			if (progress != null)
			{
				string text4 = ((pathEntry5.Path.Length > 44) ? ("…" + pathEntry5.Path.Substring(pathEntry5.Path.Length - 42)) : pathEntry5.Path);
				progress("统计占用空间：" + text4);
			}
			if (pathEntry5.IsDir)
			{
				pathEntry5.Bytes = DirSize(pathEntry5.Path);
				continue;
			}
			try
			{
				pathEntry5.Bytes = new FileInfo(LongPath(pathEntry5.Path)).Length;
			}
			catch
			{
				pathEntry5.Bytes = 0L;
			}
		}
		long num = 0L;
		foreach (PathEntry item2 in list)
		{
			if (item2.Exists && item2.Included)
			{
				num += item2.Bytes;
			}
		}
		r.TotalBytes = num;
		r.Entries = list;
	}

	public static AnalysisResult Analyze(string droppedPath, Action<string> progress)
	{
		if (progress == null)
		{
			progress = (string s) =>
			{
			};
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		droppedPath = TrimSlash(Path.GetFullPath(droppedPath.Trim().Trim('"')));
		AnalysisResult analysisResult = new AnalysisResult();
		analysisResult.InputPath = droppedPath;
		if (!File.Exists(droppedPath) && !Directory.Exists(droppedPath))
		{
			throw new FileNotFoundException("路径不存在：" + droppedPath);
		}
		progress("读取文件信息…");
		string text = Path.GetExtension(droppedPath).ToLowerInvariant();
		string text2 = droppedPath;
		if (text == ".lnk")
		{
			analysisResult.IsShortcut = true;
			string text3 = ResolveShortcut(droppedPath, out var args, out var _);
			if (!string.IsNullOrEmpty(text3) && (File.Exists(text3) || Directory.Exists(text3)))
			{
				text2 = TrimSlash(text3);
			}
			switch (Path.GetFileName(text2).ToLowerInvariant())
			{
			case "cmd.exe":
			case "powershell.exe":
			case "pwsh.exe":
			case "wscript.exe":
			case "cscript.exe":
				if (!string.IsNullOrEmpty(args))
				{
					string text4 = FindPathInArgs(args);
					if (text4 != null && (File.Exists(text4) || Directory.Exists(text4)))
					{
						text2 = TrimSlash(Path.GetFullPath(text4));
					}
				}
				break;
			}
			analysisResult.ShortcutTarget = text2;
		}
		analysisResult.ResolvedPath = text2;
		bool flag = Directory.Exists(text2);
		bool flag2 = !flag && File.Exists(text2);
		analysisResult.IsDir = flag;
		string text5 = (flag ? "" : Path.GetExtension(text2).ToLowerInvariant());
		if (IsUnderWindows(text2) || IsSystemCriticalRoot(text2))
		{
			analysisResult.SystemProtected = true;
		}
		FileVersionInfo fileVersionInfo = null;
		if (flag2)
		{
			try
			{
				fileVersionInfo = FileVersionInfo.GetVersionInfo(text2);
			}
			catch
			{
			}
		}
		string fileName = Path.GetFileName(text2);
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text2);
		string text6 = ((fileVersionInfo != null) ? CleanStr(fileVersionInfo.ProductName) : "");
		string text7 = ((fileVersionInfo != null) ? CleanStr(fileVersionInfo.FileDescription) : "");
		string text8 = ((fileVersionInfo != null) ? CleanStr(fileVersionInfo.CompanyName) : "");
		string versionText = ((fileVersionInfo != null) ? CleanStr(fileVersionInfo.FileVersion) : "");
		if (text8 == "Unknown Company" || text8 == "未知公司")
		{
			text8 = "";
		}
		ref string displayName = ref analysisResult.DisplayName;
		string text9;
		if (flag)
		{
			text9 = fileName;
		}
		else if (text6 != "")
		{
			text9 = text6;
		}
		else if (text7 != "")
		{
			text9 = text7;
		}
		else
		{
			text9 = ((!(text == ".lnk")) ? fileNameWithoutExtension : Path.GetFileNameWithoutExtension(droppedPath));
		}
		string display = (displayName = text9);
		analysisResult.Publisher = text8;
		analysisResult.VersionText = versionText;
		analysisResult.IconPath = text2;
		List<string> keys = BuildKeys(fileNameWithoutExtension, text6, text7, display);
		if (text == ".lnk")
		{
			AddKey(keys, Path.GetFileNameWithoutExtension(droppedPath));
		}
		if (flag)
		{
			AddKey(keys, fileName);
		}
		progress("检查 NTFS 下载来源标记…");
		AddAdsDownload(analysisResult, droppedPath, analysisResult.IsShortcut ? "快捷方式" : "拖入的文件");
		if (!string.Equals(text2, droppedPath, StringComparison.OrdinalIgnoreCase))
		{
			AddAdsDownload(analysisResult, text2, "程序本体");
		}
		if (text == ".url")
		{
			try
			{
				string[] array = File.ReadAllLines(droppedPath);
				foreach (string text10 in array)
				{
					string text11 = text10.Trim();
					if (text11.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))
					{
						AddDownload(analysisResult, new DownloadInfo
						{
							Url = text11.Substring(4).Trim(),
							Source = ".url 网络快捷方式指向的网址"
						});
						break;
					}
				}
			}
			catch
			{
			}
		}
		progress("扫描浏览器下载记录…");
		ScanBrowsers(analysisResult, text2, droppedPath, flag, keys);
		ScanInstallerCandidates(analysisResult, keys, text2);
		if (flag2)
		{
			progress("检查安装包内嵌网址…");
			EmbeddedUrls.Scan(analysisResult, text2);
		}
		progress("检索注册表卸载信息与启动项…");
		ScanRegistry(analysisResult, text2, flag, keys);
		progress("扫描 Windows 服务与计划任务…");
		string text12 = NormPathSafe(text2);
		string text13 = (flag ? text12 : NormPathSafe(Path.GetDirectoryName(text2) ?? ""));
		bool allowDirMatch = !flag && text13.Length > 6 && !IsContainerDir(text13) && !IsUnderWindows(text13);
		ExtraScanner.ScanSystemEntries(analysisResult, text12, text13, flag, allowDirMatch);
		progress("定位程序目录与用户数据目录…");
		List<PathEntry> list = new List<PathEntry>();
		if (analysisResult.IsShortcut)
		{
			list.Add(new PathEntry
			{
				Kind = "快捷方式",
				Path = droppedPath,
				Note = "拖入的快捷方式",
				Deletable = true
			});
		}
		if (flag2)
		{
			string kind = ((text5 == ".exe") ? "程序本体" : "文件");
			list.Add(new PathEntry
			{
				Kind = kind,
				Path = text2,
				Deletable = true
			});
		}
		string text14 = null;
		if (analysisResult.InstallLocationFromReg != "" && Directory.Exists(analysisResult.InstallLocationFromReg))
		{
			text14 = analysisResult.InstallLocationFromReg;
		}
		if (text14 == null)
		{
			if (flag)
			{
				text14 = text2;
			}
			else if (flag2 && text5 == ".exe")
			{
				string text15 = Path.GetDirectoryName(text2);
				if (!string.IsNullOrEmpty(text15))
				{
					string text16 = Path.GetFileName(text15).ToLowerInvariant();
					switch (text16)
					{
					default:
						if (!text16.StartsWith("app-"))
						{
							break;
						}
						goto case "application";
					case "application":
					case "app":
					case "bin":
					case "binary":
					case "binaries":
					case "current":
					{
						string directoryName = Path.GetDirectoryName(text15);
						if (!string.IsNullOrEmpty(directoryName) && !IsContainerDir(directoryName))
						{
							text15 = directoryName;
						}
						break;
					}
					}
					if (!IsContainerDir(text15))
					{
						text14 = text15;
					}
				}
			}
		}
		if (text14 != null && Directory.Exists(text14))
		{
			if (flag)
			{
				list.Add(new PathEntry
				{
					Kind = "所选文件夹",
					Path = text14,
					IsDir = true,
					Deletable = true
				});
			}
			else
			{
				list.Add(new PathEntry
				{
					Kind = "安装目录",
					Path = text14,
					IsDir = true,
					Deletable = true
				});
			}
		}
		List<string> list2 = FindDataDirs(analysisResult, text2, flag, keys, text14);
		List<PathEntry> list3 = new List<PathEntry>();
		foreach (string item2 in list2)
		{
			PathEntry pathEntry = new PathEntry();
			pathEntry.Kind = "用户数据";
			pathEntry.Path = item2;
			pathEntry.IsDir = true;
			pathEntry.Deletable = true;
			PathEntry item = pathEntry;
			list.Add(item);
			list3.Add(item);
		}
		progress("查找快捷方式与开始菜单…");
		ScanShortcuts(analysisResult, droppedPath, text12, keys, list);
		foreach (PathEntry item3 in list3)
		{
			ScanCaches(item3, list);
		}
		FinalizeEntries(analysisResult, list, progress);
		progress("计算文件指纹、校验数字签名…");
		if (flag2)
		{
			try
			{
				analysisResult.FileSize = new FileInfo(text2).Length;
			}
			catch
			{
			}
			if (analysisResult.FileSize <= 536870912)
			{
				analysisResult.FileSha256 = Hashing.Sha256(text2);
			}
			SignatureUtil.Check(analysisResult, text2);
			if (analysisResult.FileSha256 != "")
			{
				analysisResult.Duplicates = DuplicateFinder.Find(text2, analysisResult.FileSize, analysisResult.FileSha256);
			}
			analysisResult.Lockers = FileLocker.GetLockers(text2, out var _);
		}
		progress("整理时间线…");
		TimelineBuilder.Build(analysisResult, text2, flag);
		if (analysisResult.UninstallKeyPath != "" || analysisResult.InstallLocationFromReg != "")
		{
			analysisResult.Category = "已安装应用";
		}
		else if (flag)
		{
			analysisResult.Category = "文件夹";
		}
		else
		{
			switch (text5)
			{
			case ".exe":
				analysisResult.Category = "便携程序 / 可执行文件";
				break;
			case ".lnk":
				analysisResult.Category = "快捷方式";
				break;
			case ".msi":
				analysisResult.Category = "安装包";
				break;
			default:
				analysisResult.Category = "文件 · " + ((text5 == "") ? "无扩展名" : text5.TrimStart('.').ToUpperInvariant());
				break;
			}
		}
		if (analysisResult.SystemProtected)
		{
			analysisResult.Warnings = "该路径位于 Windows 系统 / 用户关键目录，已禁止一键删除，仅作分析展示。";
		}
		SystemFootprint.Build(analysisResult);
		DeletionAdvisor.ApplyToResult(analysisResult);
		stopwatch.Stop();
		analysisResult.ElapsedSeconds = stopwatch.Elapsed.TotalSeconds;
		return analysisResult;
	}
}
