using System;
using System.Collections.Generic;
using System.IO;

namespace AppTrace;

public class CheckupItem
{
	public string Path = "";

	public bool IsDir;

	public long Bytes;

	public string Note = "";
}

public class CheckupCategory
{
	public string Name = "";

	public string Desc = "";

	public List<CheckupItem> Items = new List<CheckupItem>();

	public long Bytes;

	public bool Selected = true;
}

/// <summary>电脑体检：临时文件、浏览器缓存、旧安装包、日志与转储等清理建议扫描。</summary>
public static class CheckupScanner
{
	private static long DirSize(string dir)
	{
		long num = 0L;
		try
		{
			Stack<string> stack = new Stack<string>();
			stack.Push(dir);
			while (stack.Count > 0)
			{
				string text = stack.Pop();
				string[] array = null;
				try
				{
					array = Directory.GetFiles(text);
				}
				catch
				{
				}
				if (array != null)
				{
					foreach (string path in array)
					{
						try
						{
							num += new FileInfo(path).Length;
						}
						catch
						{
						}
					}
				}
				string[] array2 = null;
				try
				{
					array2 = Directory.GetDirectories(text);
				}
				catch
				{
				}
				if (array2 != null)
				{
					foreach (string text2 in array2)
					{
						try
						{
							if ((File.GetAttributes(text2) & FileAttributes.ReparsePoint) == 0)
							{
								stack.Push(text2);
							}
						}
						catch
						{
						}
					}
				}
			}
		}
		catch
		{
		}
		return num;
	}

	private static void AddDir(CheckupCategory cat, string dir, string note)
	{
		try
		{
			if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
			{
				return;
			}
			long num = DirSize(dir);
			if (num <= 0)
			{
				return;
			}
			cat.Items.Add(new CheckupItem
			{
				Path = dir,
				IsDir = true,
				Bytes = num,
				Note = note
			});
			cat.Bytes += num;
		}
		catch
		{
		}
	}

	public static List<CheckupCategory> Scan(Action<string> progress)
	{
		List<CheckupCategory> list = new List<CheckupCategory>();
		DateTime now = DateTime.Now;
		CheckupCategory checkupCategory = new CheckupCategory
		{
			Name = "系统临时文件",
			Desc = "临时目录里的文件与文件夹，程序退出后一般不再需要"
		};
		progress?.Invoke("正在统计临时文件…");
		try
		{
			string path = Path.GetTempPath();
			foreach (string text in SafeFiles(path))
			{
				try
				{
					if (text.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					FileInfo fileInfo = new FileInfo(text);
					checkupCategory.Items.Add(new CheckupItem
					{
						Path = text,
						IsDir = false,
						Bytes = fileInfo.Length,
						Note = "临时文件"
					});
					checkupCategory.Bytes += fileInfo.Length;
				}
				catch
				{
				}
			}
			foreach (string text2 in SafeDirs(path))
			{
				try
				{
					long num = DirSize(text2);
					if (num > 0)
					{
						checkupCategory.Items.Add(new CheckupItem
						{
							Path = text2,
							IsDir = true,
							Bytes = num,
							Note = "临时文件夹"
						});
						checkupCategory.Bytes += num;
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
		AddDir(checkupCategory, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp"), "Windows 临时目录");
		if (checkupCategory.Items.Count > 0)
		{
			checkupCategory.Items.Sort((CheckupItem a, CheckupItem b) => b.Bytes.CompareTo(a.Bytes));
			list.Add(checkupCategory);
		}

		progress?.Invoke("正在统计浏览器缓存…");
		CheckupCategory checkupCategory2 = new CheckupCategory
		{
			Name = "浏览器缓存",
			Desc = "Edge / Chrome / Firefox 的网页缓存，删除后会自动重建，不影响收藏与密码"
		};
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		string[] array = new string[6]
		{
			Path.Combine(folderPath, "Microsoft", "Edge", "User Data", "Default", "Cache"),
			Path.Combine(folderPath, "Microsoft", "Edge", "User Data", "Default", "Code Cache"),
			Path.Combine(folderPath, "Microsoft", "Edge", "User Data", "Default", "GPUCache"),
			Path.Combine(folderPath, "Google", "Chrome", "User Data", "Default", "Cache"),
			Path.Combine(folderPath, "Google", "Chrome", "User Data", "Default", "Code Cache"),
			Path.Combine(folderPath, "Google", "Chrome", "User Data", "Default", "GPUCache")
		};
		foreach (string dir in array)
		{
			AddDir(checkupCategory2, dir, "浏览器缓存");
		}
		try
		{
			string path2 = Path.Combine(folderPath, "Mozilla", "Firefox", "Profiles");
			if (Directory.Exists(path2))
			{
				foreach (string text3 in Directory.GetDirectories(path2))
				{
					AddDir(checkupCategory2, Path.Combine(text3, "cache2"), "Firefox 缓存");
				}
			}
		}
		catch
		{
		}
		if (checkupCategory2.Items.Count > 0)
		{
			list.Add(checkupCategory2);
		}

		progress?.Invoke("正在查找 30 天前的旧安装包…");
		CheckupCategory checkupCategory3 = new CheckupCategory
		{
			Name = "旧安装包",
			Desc = "下载 / 桌面 / 文档里 30 天前保存的 .exe / .msi 安装包，软件装好后一般可以删除"
		};
		List<string> list2 = new List<string>();
		AddDirPath(list2, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
		AddDirPath(list2, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
		AddDirPath(list2, Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
		AddDirPath(list2, "D:\\Downloads");
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string item in list2)
		{
			foreach (string text4 in SafeFiles(item))
			{
				try
				{
					string text5 = Path.GetExtension(text4).ToLowerInvariant();
					if (text5 != ".exe" && text5 != ".msi" && text5 != ".msix" && text5 != ".appx" && text5 != ".msixbundle")
					{
						continue;
					}
					if (text5 == ".exe" && !DeletionAdvisor.LooksLikeInstallerName(Path.GetFileName(text4)))
					{
						continue;
					}
					FileInfo fileInfo2 = new FileInfo(text4);
					if (fileInfo2.Length < 1048576 || !(fileInfo2.LastWriteTime < now.AddDays(-30.0)))
					{
						continue;
					}
					if (!hashSet.Add(fileInfo2.FullName))
					{
						continue;
					}
					checkupCategory3.Items.Add(new CheckupItem
					{
						Path = fileInfo2.FullName,
						IsDir = false,
						Bytes = fileInfo2.Length,
						Note = "修改于 " + fileInfo2.LastWriteTime.ToString("yyyy-MM-dd")
					});
					checkupCategory3.Bytes += fileInfo2.Length;
				}
				catch
				{
				}
			}
		}
		if (checkupCategory3.Items.Count > 0)
		{
			checkupCategory3.Items.Sort((CheckupItem a, CheckupItem b) => b.Bytes.CompareTo(a.Bytes));
			list.Add(checkupCategory3);
		}

		progress?.Invoke("正在统计日志与崩溃转储…");
		CheckupCategory checkupCategory4 = new CheckupCategory
		{
			Name = "日志与崩溃转储",
			Desc = "临时目录中的 .log 日志、程序崩溃转储（CrashDumps），排障时才需要"
		};
		try
		{
			foreach (string text6 in SafeFiles(Path.GetTempPath()))
			{
				try
				{
					if (!text6.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					FileInfo fileInfo3 = new FileInfo(text6);
					checkupCategory4.Items.Add(new CheckupItem
					{
						Path = text6,
						IsDir = false,
						Bytes = fileInfo3.Length,
						Note = "日志文件"
					});
					checkupCategory4.Bytes += fileInfo3.Length;
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		AddDir(checkupCategory4, Path.Combine(folderPath, "CrashDumps"), "程序崩溃转储");
		if (checkupCategory4.Items.Count > 0)
		{
			checkupCategory4.Items.Sort((CheckupItem a, CheckupItem b) => b.Bytes.CompareTo(a.Bytes));
			list.Add(checkupCategory4);
		}

		progress?.Invoke("正在统计系统更新缓存…");
		CheckupCategory checkupCategory5 = new CheckupCategory
		{
			Name = "Windows 更新缓存",
			Desc = "已下载的系统更新安装包缓存（SoftwareDistribution\\Download），清理需要管理员权限"
		};
		AddDir(checkupCategory5, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SoftwareDistribution\\Download"), "Windows 更新下载缓存");
		if (checkupCategory5.Items.Count > 0)
		{
			list.Add(checkupCategory5);
		}
		return list;
	}

	private static void AddDirPath(List<string> list, string dir)
	{
		try
		{
			if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir) && !list.Contains(dir))
			{
				list.Add(dir);
			}
		}
		catch
		{
		}
	}

	private static string[] SafeFiles(string dir)
	{
		try
		{
			return Directory.GetFiles(dir);
		}
		catch
		{
			return new string[0];
		}
	}

	private static string[] SafeDirs(string dir)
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
}