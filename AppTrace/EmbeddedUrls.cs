using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace AppTrace;

public static class EmbeddedUrls
{
	private static readonly string[] NoiseHosts = new string[18]
	{
		"w3.org", "microsoft.com", "msdn.microsoft.com", "verisign.com", "digicert.com", "sectigo.com", "globalsign.com", "thawte.com", "usertrust.com", "comodoca.com",
		"godaddy.com", "symantec.com", "entrust.net", "identrust.com", "amazontrust.com", "apple.com", "mozilla.org", "adobe.com"
	};

	public static void Scan(AnalysisResult r, string path)
	{
		try
		{
			string text = Path.GetExtension(path).ToLowerInvariant();
			if (text != ".exe" && text != ".msi" && text != ".dll")
			{
				return;
			}
			FileInfo fileInfo = new FileInfo(path);
			int num = 3145728;
			int num2 = (int)Math.Min(fileInfo.Length, num);
			if (num2 <= 0)
			{
				return;
			}
			byte[] array = new byte[num2];
			using (FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
			{
				int i;
				int num3;
				for (i = 0; i < num2; i += num3)
				{
					num3 = fileStream.Read(array, i, num2 - i);
					if (num3 <= 0)
					{
						break;
					}
				}
				if (i < num2)
				{
					num2 = i;
				}
			}
			string input = Encoding.ASCII.GetString(array, 0, num2);
			MatchCollection matchCollection = Regex.Matches(input, "https?://[A-Za-z0-9\\-._~:/?#\\[\\]@!$&'()*+,;=%]{8,200}");
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			int num4 = 0;
			foreach (Match item in matchCollection)
			{
				if (num4 >= 3)
				{
					break;
				}
				string text2 = item.Value.TrimEnd('.', ',', ';', ')', ']', '\'', '"');
				if (text2.Length < 12)
				{
					continue;
				}
				string text3 = "";
				try
				{
					text3 = new Uri(text2).Host.ToLowerInvariant();
				}
				catch
				{
					continue;
				}
				if (text3 == "")
				{
					continue;
				}
				bool flag = false;
				for (int j = 0; j < NoiseHosts.Length; j++)
				{
					string value = NoiseHosts[j];
					if (text3.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0)
					{
						flag = true;
						break;
					}
				}
				if (flag)
				{
					continue;
				}
				int num5 = text3.LastIndexOf('.');
				if (num5 < 0)
				{
					continue;
				}
				string text4 = text3.Substring(num5 + 1);
				if (text4.Length < 2 || text4.Length > 6)
				{
					continue;
				}
				bool flag2 = true;
				for (int k = 0; k < text4.Length; k++)
				{
					if (text4[k] < 'a' || text4[k] > 'z')
					{
						flag2 = false;
						break;
					}
				}
				if (!flag2 || hashSet.Contains(text2))
				{
					continue;
				}
				hashSet.Add(text2);
				bool flag3 = false;
				foreach (DownloadInfo download in r.Downloads)
				{
					if (download.Url == text2)
					{
						flag3 = true;
						break;
					}
				}
				if (!flag3)
				{
					DownloadInfo downloadInfo = new DownloadInfo();
					downloadInfo.Url = text2;
					downloadInfo.Source = "安装包内嵌网址（仅供参考，不一定是下载来源）";
					Analyzer.AddDownload(r, downloadInfo);
					num4++;
				}
			}
		}
		catch
		{
		}
	}
}
