using System;
using System.IO;

namespace AppTrace;

public static class DownloadsMonitor
{
	public static string DownloadsDir
	{
		get
		{
			try
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
			}
			catch
			{
				return "";
			}
		}
	}

	public static bool Interesting(string path)
	{
		try
		{
			string text = Path.GetExtension(path).ToLowerInvariant();
			int result;
			switch (text)
			{
			default:
				result = ((text == ".appx") ? 1 : 0);
				break;
			case ".exe":
			case ".msi":
			case ".zip":
			case ".rar":
			case ".7z":
			case ".msix":
				result = 1;
				break;
			}
			return (byte)result != 0;
		}
		catch
		{
			return false;
		}
	}
}
