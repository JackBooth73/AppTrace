using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace AppTrace;

public class PackageItem
{
	public string Name = "";

	public string Path = "";

	public long Bytes;

	public DateTime Modified;

	public string Version = "";

	public string Product = "";

	public string Sha256 = "";

	public int DupCount = 1;

	public bool Installed;
}

/// <summary>安装包仓库：扫描常见目录里的 .exe / .msi 安装包，识别版本、重复与是否已安装。</summary>
public static class PackageRepo
{
	public static List<string> Roots()
	{
		List<string> list = new List<string>();
		try
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			string text = Path.Combine(folderPath, "Downloads");
			if (Directory.Exists(text))
			{
				list.Add(text);
			}
			text = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
			if (Directory.Exists(text))
			{
				list.Add(text);
			}
			text = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
			if (Directory.Exists(text))
			{
				list.Add(text);
			}
			if (Directory.Exists("D:\\Downloads"))
			{
				list.Add("D:\\Downloads");
			}
		}
		catch
		{
		}
		return list;
	}

	private static bool IsPackageExt(string ext)
	{
		switch (ext.ToLowerInvariant())
		{
		case ".exe":
		case ".msi":
		case ".msix":
		case ".appx":
		case ".msixbundle":
			return true;
		default:
			return false;
		}
	}

	private static void Collect(string dir, int depth, List<string> acc)
	{
		if (depth < 0 || acc.Count > 3000)
		{
			return;
		}
		try
		{
			foreach (string text in Directory.GetFiles(dir))
			{
				string extension = Path.GetExtension(text).ToLowerInvariant();
				if (extension == ".exe")
				{
					if (DeletionAdvisor.LooksLikeInstallerName(Path.GetFileName(text)))
					{
						acc.Add(text);
					}
				}
				else if (IsPackageExt(extension))
				{
					acc.Add(text);
				}
			}
			foreach (string item in Directory.GetDirectories(dir))
			{
				try
				{
					if ((File.GetAttributes(item) & FileAttributes.ReparsePoint) == 0)
					{
						Collect(item, depth - 1, acc);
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

	private static string Key(string s)
	{
		if (string.IsNullOrEmpty(s))
		{
			return "";
		}
		System.Text.StringBuilder stringBuilder = new System.Text.StringBuilder();
		foreach (char c in s.ToLowerInvariant())
		{
			if (char.IsLetterOrDigit(c))
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	public static List<PackageItem> Scan(Action<string> progress)
	{
		List<string> list = new List<string>();
		foreach (string item in Roots())
		{
			Collect(item, 2, list);
		}
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<PackageItem> list2 = new List<PackageItem>();
		foreach (string item2 in list)
		{
			if (!seen.Add(item2))
			{
				continue;
			}
			try
			{
				FileInfo fileInfo = new FileInfo(item2);
				PackageItem packageItem = new PackageItem
				{
					Name = fileInfo.Name,
					Path = fileInfo.FullName,
					Bytes = fileInfo.Length,
					Modified = fileInfo.LastWriteTime
				};
				if (Path.GetExtension(item2).Equals(".exe", StringComparison.OrdinalIgnoreCase))
				{
					try
					{
						FileVersionInfo versionInfo = FileVersionInfo.GetVersionInfo(item2);
						packageItem.Version = (versionInfo.FileVersion ?? "").Trim();
						packageItem.Product = (versionInfo.ProductName ?? "").Trim();
					}
					catch
					{
					}
				}
				list2.Add(packageItem);
			}
			catch
			{
			}
		}
		list2.Sort((PackageItem a, PackageItem b) => b.Bytes.CompareTo(a.Bytes));
		int num = 0;
		foreach (PackageItem item3 in list2)
		{
			num++;
			if (item3.Bytes > 0 && item3.Bytes <= 2147483648L)
			{
				progress?.Invoke("正在计算指纹 " + num + "/" + list2.Count + "：" + item3.Name);
				item3.Sha256 = Hashing.Sha256(item3.Path);
			}
		}
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (PackageItem item4 in list2)
		{
			if (item4.Sha256 != "")
			{
				dictionary.TryGetValue(item4.Sha256, out var value);
				dictionary[item4.Sha256] = value + 1;
			}
		}
		foreach (PackageItem item5 in list2)
		{
			if (item5.Sha256 != "" && dictionary.TryGetValue(item5.Sha256, out var value2))
			{
				item5.DupCount = value2;
			}
		}
		progress?.Invoke("正在比对已安装应用…");
		List<string> list3 = new List<string>();
		try
		{
			foreach (InstalledApp item6 in InstalledApps.Scan())
			{
				string text = Key(item6.Name);
				if (text.Length >= 3)
				{
					list3.Add(text);
				}
			}
		}
		catch
		{
		}
		foreach (PackageItem item7 in list2)
		{
			string text2 = Key(Path.GetFileNameWithoutExtension(item7.Name));
			if (text2.Length < 3)
			{
				continue;
			}
			foreach (string item8 in list3)
			{
				if (text2.Contains(item8) || item8.Contains(text2))
				{
					item7.Installed = true;
					break;
				}
			}
		}
		return list2;
	}
}