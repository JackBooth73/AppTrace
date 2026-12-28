using System;
using System.Collections.Generic;
using System.IO;

namespace AppTrace;

public static class DuplicateFinder
{
	public static List<string> Find(string targetPath, long size, string hash)
	{
		List<string> list = new List<string>();
		if (size <= 0 || string.IsNullOrEmpty(hash))
		{
			return list;
		}
		string text = Analyzer.NormPathSafe(targetPath);
		List<string> list2 = new List<string>();
		try
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			list2.Add(Path.Combine(folderPath, "Downloads"));
			list2.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
			list2.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
		}
		catch
		{
		}
		foreach (string item in list2)
		{
			if (list.Count >= 8)
			{
				break;
			}
			if (string.IsNullOrEmpty(item) || !Directory.Exists(item))
			{
				continue;
			}
			string[] files;
			try
			{
				files = Directory.GetFiles(item);
			}
			catch
			{
				continue;
			}
			string[] array = files;
			foreach (string text2 in array)
			{
				if (list.Count >= 8)
				{
					break;
				}
				try
				{
					if (!(Analyzer.NormPathSafe(text2) == text))
					{
						FileInfo fileInfo = new FileInfo(text2);
						if (fileInfo.Length == size && Hashing.Sha256(text2) == hash)
						{
							list.Add(text2);
						}
					}
				}
				catch
				{
				}
			}
		}
		return list;
	}
}
