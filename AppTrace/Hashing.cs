using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AppTrace;

public static class Hashing
{
	public static string Sha256(string file)
	{
		try
		{
			using FileStream inputStream = new FileStream(Analyzer.LongPath(file), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536);
			using SHA256Managed sHA256Managed = new SHA256Managed();
			byte[] array = sHA256Managed.ComputeHash(inputStream);
			StringBuilder stringBuilder = new StringBuilder(array.Length * 2);
			for (int i = 0; i < array.Length; i++)
			{
				stringBuilder.Append(array[i].ToString("x2"));
			}
			return stringBuilder.ToString();
		}
		catch
		{
			return "";
		}
	}
}
