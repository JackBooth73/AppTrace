using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace AppTrace;

public static class SignatureUtil
{
	private static string Cn(string dn)
	{
		if (string.IsNullOrEmpty(dn))
		{
			return "";
		}
		Match match = Regex.Match(dn, "(?:^|,\\s*)CN=(\"([^\"]+)\"|([^,]+))");
		if (match.Success)
		{
			if (!match.Groups[2].Success)
			{
				return match.Groups[3].Value;
			}
			return match.Groups[2].Value;
		}
		return dn;
	}

	public static void Check(AnalysisResult r, string path)
	{
		r.SigSigned = false;
		r.SigTrusted = false;
		r.SigSigner = "";
		r.SigIssuer = "";
		r.SigValidFrom = "";
		r.SigValidTo = "";
		string text = Path.GetExtension(path).ToLowerInvariant();
		if (text != ".exe" && text != ".dll" && text != ".msi" && text != ".sys" && text != ".ocx")
		{
			r.SigNote = "该文件类型不适用数字签名校验";
			return;
		}
		try
		{
			X509Certificate x509Certificate = X509Certificate.CreateFromSignedFile(path);
			if (x509Certificate == null)
			{
				r.SigNote = "未发现数字签名（无法验证发布者）";
				return;
			}
			r.SigSigned = true;
			X509Certificate2 x509Certificate2 = new X509Certificate2(x509Certificate);
			r.SigSigner = Cn(x509Certificate2.Subject);
			r.SigIssuer = Cn(x509Certificate2.Issuer);
			r.SigValidFrom = x509Certificate2.NotBefore.ToString("yyyy-MM-dd");
			r.SigValidTo = x509Certificate2.NotAfter.ToString("yyyy-MM-dd");
			bool flag = false;
			try
			{
				using X509Chain x509Chain = new X509Chain();
				x509Chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
				x509Chain.ChainPolicy.VerificationFlags = X509VerificationFlags.NoFlag;
				flag = x509Chain.Build(x509Certificate2);
			}
			catch
			{
				flag = false;
			}
			if (x509Certificate2.NotAfter < DateTime.Now)
			{
				r.SigTrusted = false;
				r.SigNote = "证书已过期";
			}
			else if (flag)
			{
				r.SigTrusted = true;
				r.SigNote = "签名有效，证书链受信任";
			}
			else
			{
				r.SigTrusted = false;
				r.SigNote = "已签名，但证书链不受信任（自签名或缺少根证书）";
			}
		}
		catch (CryptographicException)
		{
			r.SigNote = "未发现数字签名（无法验证发布者）";
		}
		catch (Exception ex2)
		{
			r.SigNote = "签名校验失败：" + ex2.Message;
		}
	}
}
