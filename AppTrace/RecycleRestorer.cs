using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AppTrace;

/// <summary>根据 $I 索引文件，把回收站里的文件/文件夹还原到原位置。</summary>
public static class RecycleRestorer
{
	private static string Norm(string p)
	{
		try
		{
			return Path.GetFullPath(p.Trim().Trim('"'));
		}
		catch
		{
			return (p ?? "").Trim();
		}
	}

	private static IEnumerable<string> RecycleDirs()
	{
		DriveInfo[] array = null;
		try
		{
			array = DriveInfo.GetDrives();
		}
		catch
		{
		}
		if (array == null)
		{
			yield break;
		}
		foreach (DriveInfo driveInfo in array)
		{
			string text = null;
			try
			{
				if (driveInfo.DriveType != DriveType.Fixed || !driveInfo.IsReady)
				{
					continue;
				}
				text = Path.Combine(driveInfo.RootDirectory.FullName, "$Recycle.Bin");
			}
			catch
			{
				continue;
			}
			if (string.IsNullOrEmpty(text) || !Directory.Exists(text))
			{
				continue;
			}
			yield return text;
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
					yield return text2;
				}
			}
		}
	}

	public static string ReadOriginalPath(string infoFile)
	{
		try
		{
			byte[] array = File.ReadAllBytes(infoFile);
			if (array.Length < 28)
			{
				return "";
			}
			string text = Encoding.Unicode.GetString(array, 24, array.Length - 24);
			int num = text.IndexOf('\0');
			if (num >= 0)
			{
				text = text.Substring(0, num);
			}
			return text;
		}
		catch
		{
			return "";
		}
	}

	public static bool TryRestore(string originalPath, out string message)
	{
		message = "";
		try
		{
			string want = Norm(originalPath).TrimEnd('\\');
			foreach (string item in RecycleDirs())
			{
				string[] array;
				try
				{
					array = Directory.GetFiles(item, "$I*");
				}
				catch
				{
					continue;
				}
				foreach (string text in array)
				{
					string orig = ReadOriginalPath(text);
					if (orig.Length == 0 || !string.Equals(Norm(orig).TrimEnd('\\'), want, StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					string suffix = Path.GetFileName(text).Substring(2);
					string text2 = Path.Combine(item, "$R" + suffix);
					bool flag = Directory.Exists(text2);
					bool flag2 = !flag && File.Exists(text2);
					if (!flag && !flag2)
					{
						message = "回收站里找不到该文件的数据（可能已被清空）";
						continue;
					}
					if (File.Exists(orig) || Directory.Exists(orig))
					{
						message = "原位置已存在同名文件，未覆盖";
						return false;
					}
					string parent = Path.GetDirectoryName(orig);
					if (!string.IsNullOrEmpty(parent))
					{
						Directory.CreateDirectory(parent);
					}
					if (flag)
					{
						Directory.Move(text2, orig);
					}
					else
					{
						File.Move(text2, orig);
					}
					try
					{
						File.SetAttributes(text, FileAttributes.Normal);
					}
					catch
					{
					}
					try
					{
						File.Delete(text);
					}
					catch
					{
					}
					message = "已恢复到原位置";
					return true;
				}
			}
			if (message.Length == 0)
			{
				message = "回收站中没有找到对应文件";
			}
			return false;
		}
		catch (Exception ex)
		{
			message = ex.Message;
			return false;
		}
	}
}