using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace AppTrace;

/// <summary>删除建议三级：可选删除（默认）/ 建议删除 / 不建议删除。</summary>
public enum AdviceLevel
{
	Optional = 0,
	Recommended = 1,
	Keep = 2
}

public sealed class AdviceInfo
{
	public AdviceLevel Level;

	public string Reason = "";

	public string Label => DeletionAdvisor.Label(Level);
}

/// <summary>
/// 只读的「删除建议」规则引擎：根据路径、文件名、扩展名给出 建议删除 / 可删除 / 不建议删除 三级结论与理由。
/// 仅提供参考，不执行任何删除操作。
/// </summary>
public static class DeletionAdvisor
{
	private static readonly string WinDir = Norm(Environment.GetEnvironmentVariable("SystemRoot") ?? "C:\\Windows");

	private static readonly string Profile = Norm(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

	private static readonly string Roaming = Norm(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

	private static readonly string LocalAppData = Norm(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

	private static readonly string ProgramData = Norm(Environment.GetEnvironmentVariable("ProgramData") ?? "C:\\ProgramData");

	private static readonly string ProgramFiles = Norm(Environment.GetEnvironmentVariable("ProgramFiles") ?? "C:\\Program Files");

	private static readonly string ProgramFilesX86 = Norm(Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? "C:\\Program Files (x86)");

	private static readonly string TempRoot = Norm(Path.GetTempPath());

	private static readonly string[] CacheSegments = new string[11]
	{
		"cache", "caches", "cache2", "code cache", "gpucache", "shadercache",
		"cachestorage", "graphicscache", "mediacache", "webcache", "temporary internet files"
	};

	private static readonly string[] PersonalDirs = new string[13]
	{
		"\\desktop", "\\documents", "\\pictures", "\\music", "\\videos", "\\favorites",
		"\\contacts", "\\links", "\\saved games", "\\onedrive", "\\searches", "\\3d objects", "\\my documents"
	};

	private static readonly string[] PersonalExts = new string[26]
	{
		".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf", ".txt", ".md", ".rtf", ".csv",
		".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".heic", ".psd",
		".mp3", ".wav", ".flac", ".mp4", ".mkv", ".avi", ".mov"
	};

	public static string Label(AdviceLevel level)
	{
		if (level == AdviceLevel.Recommended)
		{
			return "建议删除";
		}
		if (level == AdviceLevel.Optional)
		{
			return "可删除";
		}
		return "不建议删除";
	}

	public static Color ColorOf(AdviceLevel level)
	{
		if (level == AdviceLevel.Recommended)
		{
			return Theme.Orange;
		}
		if (level == AdviceLevel.Optional)
		{
			return Theme.Teal;
		}
		return Theme.ChipGray;
	}

	private static AdviceInfo Make(AdviceLevel level, string reason)
	{
		return new AdviceInfo
		{
			Level = level,
			Reason = reason
		};
	}

	private static string Norm(string path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return "";
		}
		try
		{
			path = Path.GetFullPath(path);
		}
		catch
		{
		}
		return path.TrimEnd('\\', '/').ToLowerInvariant();
	}

	private static bool Under(string p, string dir)
	{
		if (string.IsNullOrEmpty(dir))
		{
			return false;
		}
		return p == dir || p.StartsWith(dir + "\\", StringComparison.Ordinal);
	}

	private static bool HasSeg(string p, string seg)
	{
		string token = "\\" + seg + "\\";
		return p.IndexOf(token, StringComparison.Ordinal) >= 0 || p.EndsWith("\\" + seg, StringComparison.Ordinal);
	}

	private static bool IsDriveRootChild(string p)
	{
		if (p.Length < 4 || p[1] != ':')
		{
			return false;
		}
		return p.IndexOf('\\', 3) < 0;
	}

	private static string NameOf(string p)
	{
		int num = p.LastIndexOf('\\');
		return (num >= 0) ? p.Substring(num + 1) : p;
	}

	private static string ExtOf(string name)
	{
		int num = name.LastIndexOf('.');
		return (num > 0) ? name.Substring(num) : "";
	}

	/// <summary>文件名是否像安装包（setup / installer / 安装 / 升级包等）。用于区分安装包与普通应用程序。</summary>
	public static bool LooksLikeInstallerName(string fileName)
	{
		if (string.IsNullOrEmpty(fileName))
		{
			return false;
		}
		string s = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
		string[] array = new string[15]
		{
			"setup", "install", "installer", "redist", "webinstall", "offline", "fullinstall", "update", "updater",
			"patch", "upgrade", "bootstrapper", "安装", "安装包", "升级"
		};
		for (int i = 0; i < array.Length; i++)
		{
			if (s.IndexOf(array[i], StringComparison.Ordinal) >= 0)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>取规范化路径中「盘符:\」之后的第一级名称（小写）。</summary>
	private static string DriveRootName(string p)
	{
		if (p.Length < 3 || p[1] != ':' || p[2] != '\\')
		{
			return "";
		}
		int num = p.IndexOf('\\', 3);
		return (num < 0) ? p.Substring(3) : p.Substring(3, num - 3);
	}

	private const string StrictDriveRootFolderReason = "磁盘根目录下的文件夹（软件、游戏或个人资料）：不属于缓存 / 临时文件，不建议删除；如为已安装软件请用卸载处理";

	private const string StrictPlainFolderReason = "普通文件夹：不属于缓存或临时文件，不建议删除（确认是残留请手动处理）";

	public const string InsideAppReason = "位于应用程序 / 软件目录内：请通过卸载或程序自带的卸载 / 管理功能处理，不建议单独删除";

	private static bool HasCacheSegment(string p)
	{
		for (int i = 0; i < CacheSegments.Length; i++)
		{
			if (HasSeg(p, CacheSegments[i]))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsPersonalExt(string ext)
	{
		for (int i = 0; i < PersonalExts.Length; i++)
		{
			if (ext == PersonalExts[i])
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>对磁盘/文件夹扫描结果树中的每个节点写入删除建议。</summary>
	public static void ClassifyTree(DiskUsageEntry root)
	{
		if (root == null)
		{
			return;
		}
		List<DiskUsageEntry> list = new List<DiskUsageEntry>();
		Stack<DiskUsageEntry> stack = new Stack<DiskUsageEntry>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			DiskUsageEntry diskUsageEntry = stack.Pop();
			list.Add(diskUsageEntry);
			AdviceInfo adviceInfo = (Protection.IsProtectedPath(diskUsageEntry.Path) ? Make(AdviceLevel.Keep, "在「保护名单」中：任何清理 / 删除都会跳过它") : Judge(diskUsageEntry.Path, diskUsageEntry.IsDirectory, diskUsageEntry.Size, strict: true));
			if (!string.IsNullOrEmpty(diskUsageEntry.Note) && diskUsageEntry.Note.IndexOf("联接", StringComparison.Ordinal) >= 0 && adviceInfo.Level != AdviceLevel.Keep)
			{
				adviceInfo = Make(AdviceLevel.Optional, "目录联接 / 符号链接（未重复统计）：删除链接本身不影响目标位置");
			}
			diskUsageEntry.Advice = adviceInfo.Level;
			diskUsageEntry.AdviceReason = adviceInfo.Reason;
			for (int i = 0; i < diskUsageEntry.Children.Count; i++)
			{
				stack.Push(diskUsageEntry.Children[i]);
			}
		}
		// 1) 应用程序目录识别（自底向上）：包含 dll / 非安装包 exe 等的「普通文件夹」视为应用 / 软件目录
		for (int j = list.Count - 1; j >= 0; j--)
		{
			DiskUsageEntry diskUsageEntry2 = list[j];
			if (!diskUsageEntry2.IsDirectory || diskUsageEntry2.Advice != AdviceLevel.Keep)
			{
				continue;
			}
			if (diskUsageEntry2.AdviceReason != StrictDriveRootFolderReason && diskUsageEntry2.AdviceReason != StrictPlainFolderReason)
			{
				continue;
			}
			bool flag = false;
			for (int k = 0; k < diskUsageEntry2.Children.Count; k++)
			{
				DiskUsageEntry diskUsageEntry3 = diskUsageEntry2.Children[k];
				if (diskUsageEntry3.IsDirectory)
				{
					if (diskUsageEntry3.IsAppDir)
					{
						flag = true;
						break;
					}
					continue;
				}
				string text = (string.IsNullOrEmpty(diskUsageEntry3.Name) ? Path.GetFileName(diskUsageEntry3.Path) : diskUsageEntry3.Name) ?? "";
				string text2 = ExtOf(text.ToLowerInvariant());
				if (text2 == ".dll" || text2 == ".ocx" || text2 == ".sys" || text2 == ".ax" || text2 == ".com" || text2 == ".scr")
				{
					flag = true;
					break;
				}
				if (text2 == ".exe" && !LooksLikeInstallerName(text))
				{
					flag = true;
					break;
				}
			}
			if (flag)
			{
				diskUsageEntry2.IsAppDir = true;
				diskUsageEntry2.AdviceReason = "应用程序 / 软件目录：包含可执行程序，属于已安装或便携软件，请通过卸载处理，不建议直接删除";
			}
		}
		// 2) 应用程序目录内的普通文件 / 安装包不再标「可删除」（缓存 / 临时仍保留建议删除）
		for (int l = 0; l < list.Count; l++)
		{
			DiskUsageEntry diskUsageEntry4 = list[l];
			if (diskUsageEntry4.Parent == null || (!diskUsageEntry4.Parent.IsAppDir && !diskUsageEntry4.Parent.InsideApp))
			{
				continue;
			}
			diskUsageEntry4.InsideApp = true;
			if (diskUsageEntry4.Advice == AdviceLevel.Optional)
			{
				diskUsageEntry4.Advice = AdviceLevel.Keep;
				diskUsageEntry4.AdviceReason = InsideAppReason;
			}
		}
	}

	/// <summary>分析完成后为顶层对象、路径条目与注册表条目写入删除建议。</summary>
	public static void ApplyToResult(AnalysisResult r)
	{
		if (r == null)
		{
			return;
		}
		AdviceInfo adviceInfo = JudgeTop(r);
		r.TopAdvice = adviceInfo.Level;
		r.TopAdviceReason = adviceInfo.Reason;
		if (r.Entries != null)
		{
			for (int i = 0; i < r.Entries.Count; i++)
			{
				PathEntry pathEntry = r.Entries[i];
				AdviceInfo adviceInfo2 = Protection.IsProtectedPath(pathEntry.Path) ? Make(AdviceLevel.Keep, "在「保护名单」中：任何清理 / 删除都会跳过它") : JudgeEntry(pathEntry);
				pathEntry.Advice = adviceInfo2.Level;
				pathEntry.AdviceReason = adviceInfo2.Reason;
			}
		}
		if (r.RegEntries != null)
		{
			for (int j = 0; j < r.RegEntries.Count; j++)
			{
				PathEntry pathEntry2 = r.RegEntries[j];
				pathEntry2.Advice = AdviceLevel.Keep;
				pathEntry2.AdviceReason = "注册表 / 服务 / 计划任务项：请随「彻底卸载」统一清理，不建议手动删除";
			}
		}
	}

	/// <summary>对拖入的文件/文件夹/快捷方式给出顶层删除建议。</summary>
	private static AdviceInfo JudgeTop(AnalysisResult r)
	{
		if (Protection.IsProtectedPath((r.ResolvedPath != "") ? r.ResolvedPath : r.InputPath) || Protection.IsProtectedPath(r.InputPath))
		{
			return Make(AdviceLevel.Keep, "在「保护名单」中：任何清理 / 删除都会跳过它");
		}
		if (r.SystemProtected)
		{
			return Make(AdviceLevel.Keep, "位于 Windows 系统目录，属于系统文件：删除会导致系统异常，不建议删除");
		}
		if (r.IsShortcut)
		{
			string path = (r.ResolvedPath != "") ? r.ResolvedPath : r.InputPath;
			AdviceInfo adviceInfo = Judge(path, r.IsDir, r.TotalBytes);
			if (adviceInfo.Level == AdviceLevel.Recommended)
			{
				return adviceInfo;
			}
			return Make(AdviceLevel.Optional, "快捷方式本身可以删除（不影响已安装的软件）；要彻底移除这个软件请用底部「彻底卸载 / 强制删除」，可一并清理安装目录、注册表与启动项");
		}
		if (!r.IsDir && r.Lockers != null && r.Lockers.Count > 0)
		{
			return Make(AdviceLevel.Keep, "文件正被进程占用：请先结束占用进程再判断；若属于已安装软件，建议走「彻底卸载」");
		}
		AdviceInfo adviceInfo2 = Judge((r.ResolvedPath != "") ? r.ResolvedPath : r.InputPath, r.IsDir, r.TotalBytes);
		bool isInstalled = r.UninstallKeyPath != "" || r.InstallLocationFromReg != "" || r.UninstallString != "";
		bool hasProgram = false;
		if (r.Entries != null)
		{
			for (int i = 0; i < r.Entries.Count; i++)
			{
				string kind = r.Entries[i].Kind;
				if (kind == "程序本体" || kind == "卸载信息" || kind == "安装目录")
				{
					hasProgram = true;
					break;
				}
			}
		}
		if (isInstalled && adviceInfo2.Level != AdviceLevel.Recommended)
		{
			return Make(AdviceLevel.Optional, "已安装的软件：可以清理，但建议用底部「彻底卸载 / 强制删除」统一移除程序、快捷方式、注册表与启动项；单独删文件会留下注册表 / 服务残留");
		}
		if (hasProgram && r.IsDir && adviceInfo2.Level == AdviceLevel.Optional)
		{
			return Make(AdviceLevel.Optional, "包含可执行程序的软件目录：可以删除，但建议先用底部「彻底卸载 / 强制删除」统一处理，避免遗留注册表 / 服务 / 启动项");
		}
		return adviceInfo2;
	}

	/// <summary>对分析结果中的单条路径记录给出建议。</summary>
	public static AdviceInfo JudgeEntry(PathEntry e)
	{
		if (e == null)
		{
			return Make(AdviceLevel.Optional, "");
		}
		if (e.IsRegistry || e.IsService || e.IsTask || e.Kind == "注册表配置" || e.Kind == "卸载信息" || e.Kind == "开机启动项" || e.Kind == "App Paths" || e.Kind == "系统服务" || e.Kind == "计划任务")
		{
			return Make(AdviceLevel.Keep, "注册表 / 服务 / 启动项：请随底部「彻底卸载」统一处理，不建议手动删除");
		}
		if (!e.Exists)
		{
			return Make(AdviceLevel.Optional, "该项目已不存在（可能已被清理）");
		}
		switch (e.Kind)
		{
		case "缓存":
			return Make(AdviceLevel.Recommended, "应用缓存：可安全清理，程序需要时会自动重建");
		case "用户数据":
			return Make(AdviceLevel.Optional, "用户数据 / 存档 / 配置：删除会重置设置或丢失存档，请确认");
		case "快捷方式":
		case "开始菜单":
		case "开始菜单文件夹":
			return Make(AdviceLevel.Optional, "快捷方式 / 开始菜单入口：删除不影响程序本体");
		}
		AdviceInfo adviceInfo = Judge(e.Path, e.IsDir, e.Bytes);
		if (adviceInfo.Level == AdviceLevel.Optional)
		{
			if (e.Kind == "程序本体")
			{
				return Make(AdviceLevel.Optional, "程序本体：可删除，但建议用底部「彻底卸载」一并清理注册表 / 启动项 / 服务，避免残留");
			}
			if (e.Kind == "安装目录")
			{
				return Make(AdviceLevel.Optional, "安装目录：可删除，建议用「彻底卸载」统一处理，避免遗留注册表 / 服务 / 启动项");
			}
		}
		return adviceInfo;
	}

	/// <summary>核心规则：根据路径、是否目录判断三级删除建议。</summary>
	public static AdviceInfo Judge(string path, bool isDir, long bytes, bool strict = false)
	{
		string p = Norm(path);
		if (p.Length == 0)
		{
			return Make(AdviceLevel.Optional, "普通项目：请自行确认后再处理");
		}
		if (Protection.IsProtectedPath(path))
		{
			return Make(AdviceLevel.Keep, "在「保护名单」中：任何清理 / 删除都会跳过它");
		}
		string name = NameOf(p);
		string ext = ExtOf(name);
		string parentOfProfile = (Profile != "") ? Norm(Path.GetDirectoryName(Profile)) : "";

		// ---------- 建议删除：可再生成的临时 / 缓存 / 残留 ----------
		if (HasSeg(p, "$recycle.bin"))
		{
			return Make(AdviceLevel.Recommended, "回收站内容：清空回收站即可释放空间");
		}
		if (Under(p, TempRoot) || Under(p, WinDir + "\\temp") || p.IndexOf("\\appdata\\local\\temp\\", StringComparison.Ordinal) >= 0)
		{
			return Make(AdviceLevel.Recommended, isDir ? "临时文件夹：里面的临时文件可随时清理（占用中的文件会被跳过）" : "临时文件：删除后不影响系统和软件运行");
		}
		if (isDir && (name == "temp" || name == "tmp"))
		{
			return Make(AdviceLevel.Recommended, "临时文件夹：一般可整体清理（占用中的文件会被跳过）");
		}
		if (Under(p, WinDir + "\\softwaredistribution\\download") || Under(p, WinDir + "\\softwaredistribution\\deliveryoptimization"))
		{
			return Make(AdviceLevel.Recommended, "Windows 更新 / 传递优化缓存：系统会按需重新下载");
		}
		if (HasSeg(p, "windows.old") || HasSeg(p, "$windows.~bt") || HasSeg(p, "$windows.~ws"))
		{
			return Make(AdviceLevel.Recommended, "旧版 Windows 升级备份：确认不回退系统后可删除");
		}
		if (Under(p, LocalAppData + "\\crashdumps") || Under(p, WinDir + "\\minidump") || Under(p, WinDir + "\\livekernelreports") || Under(p, ProgramData + "\\microsoft\\windows\\wer") || Under(p, LocalAppData + "\\microsoft\\windows\\wer") || name == "memory.dmp")
		{
			return Make(AdviceLevel.Recommended, "崩溃转储 / Windows 错误报告：只在排障时需要，一般可删除");
		}
		if (name.StartsWith("thumbcache_", StringComparison.Ordinal) || name.StartsWith("iconcache_", StringComparison.Ordinal))
		{
			return Make(AdviceLevel.Recommended, "缩略图 / 图标缓存：删除后系统会自动重建");
		}
		if (HasCacheSegment(p))
		{
			return Make(AdviceLevel.Recommended, "缓存目录（浏览器 / 应用缓存）：删除后会自动重新生成");
		}
		if (HasSeg(p, "inetcache"))
		{
			return Make(AdviceLevel.Recommended, "网页缓存（Internet 临时文件）：可安全清理");
		}
		if (p.IndexOf("\\npm-cache\\", StringComparison.Ordinal) >= 0 || p.IndexOf("\\pip\\cache\\", StringComparison.Ordinal) >= 0 || p.IndexOf("\\yarn\\cache\\", StringComparison.Ordinal) >= 0 || p.IndexOf("\\.cache\\", StringComparison.Ordinal) >= 0 || p.IndexOf("\\go-build\\", StringComparison.Ordinal) >= 0 || name == "npm-cache")
		{
			return Make(AdviceLevel.Recommended, "开发工具缓存：可重新下载或生成，删掉不影响功能");
		}
		if (!isDir)
		{
			if (ext == ".tmp" || ext == ".temp" || ext == ".part" || ext == ".crdownload" || ext == ".download")
			{
				return Make(AdviceLevel.Recommended, "临时文件 / 未下载完的残留文件：可以删除");
			}
			if (ext == ".dmp")
			{
				return Make(AdviceLevel.Recommended, "转储文件（dump）：只在排障时需要，可以删除");
			}
		}
		if (HasSeg(p, "squirreltemp") || HasSeg(p, "onedrivetemp"))
		{
			return Make(AdviceLevel.Recommended, "安装器 / 同步临时目录：可以清理");
		}

		// ---------- 不建议删除：系统关键文件 / 引导 ----------
		if (name == "pagefile.sys" || name == "hiberfil.sys" || name == "swapfile.sys" || name == "bootmgr" || name == "bootmgr.efi" || name == "bootnxt" || name == "bootstat.dat")
		{
			return Make(AdviceLevel.Keep, "系统虚拟内存 / 休眠 / 引导文件：请通过系统设置调整，不建议直接删除");
		}
		if (isDir && (name == "system volume information" || name == "$winreagent" || name == "msocache" || name == "config.msi" || name == "windowsapps"))
		{
			return Make(AdviceLevel.Keep, "系统还原 / 恢复 / 安装缓存目录：删除会导致系统或应用异常，不建议删除");
		}
		if (isDir && IsDriveRootChild(p) && (name == "efi" || name == "boot" || name == "recovery"))
		{
			return Make(AdviceLevel.Keep, "系统引导 / 恢复分区目录：删除会导致系统无法启动，禁止删除");
		}
		if (p.Length == 2 && p[1] == ':')
		{
			return Make(AdviceLevel.Keep, "磁盘根目录：不能整体删除");
		}
		if (IsDriveRootChild(p) && name == "users")
		{
			return Make(AdviceLevel.Keep, "用户目录（Users）：包含所有用户的桌面、文档、配置等个人数据，删除会导致数据丢失、无法登录系统，禁止删除");
		}
		if (IsDriveRootChild(p) && (name == "windows" || name == "documents and settings"))
		{
			return Make(AdviceLevel.Keep, "Windows 系统目录：删除会导致系统故障或无法启动，不建议删除");
		}
		string rootName = DriveRootName(p);
		if (rootName == "program files" || rootName == "program files (x86)" || rootName == "drivers" || rootName == "inetpub" || rootName.StartsWith("$", StringComparison.Ordinal))
		{
			string text;
			switch (rootName)
			{
			case "program files":
			case "program files (x86)":
				text = "已安装程序的目录：请通过「卸载程序」或软件自带的卸载功能移除，不建议直接删文件";
				break;
			case "drivers":
				text = "驱动安装包 / 备份目录：重装或恢复驱动时可能需要，不建议删除";
				break;
			case "inetpub":
				text = "IIS 网站服务目录：删除会导致站点 / 服务异常，不建议删除";
				break;
			default:
				text = "Windows 系统保留目录：由系统管理，不建议手动删除";
				break;
			}
			return Make(AdviceLevel.Keep, text);
		}

		// ---------- 可删除：Windows 目录内少数低风险项（需先于系统目录整体判定） ----------
		if (Under(p, WinDir + "\\prefetch"))
		{
			return Make(AdviceLevel.Optional, "系统预读取缓存（Prefetch）：删除影响很小（帮助不大）");
		}
		if (Under(p, WinDir + "\\logs") || Under(p, WinDir + "\\debug"))
		{
			return Make(AdviceLevel.Optional, "系统日志 / 调试记录：可以删除（帮助不大）");
		}
		if (Under(p, WinDir + "\\installer"))
		{
			return Make(AdviceLevel.Keep, "Windows Installer（MSI）缓存：删除会导致已装软件无法卸载或修复");
		}
		if (Under(p, WinDir + "\\winsxs"))
		{
			return Make(AdviceLevel.Keep, "系统组件存储 WinSxS：请用系统「磁盘清理」，不建议手动删除");
		}
		if (Under(p, WinDir + "\\softwaredistribution"))
		{
			return Make(AdviceLevel.Keep, "Windows 更新状态目录：仅 Download 子目录可清理，其余不建议手动删");
		}
		if (Under(p, WinDir))
		{
			return Make(AdviceLevel.Keep, "Windows 系统目录：删除会导致系统故障或无法启动，不建议删除");
		}

		// ---------- 不建议删除：已安装程序 / 安装包缓存 ----------
		if (Under(p, ProgramFiles) || Under(p, ProgramFilesX86))
		{
			return Make(AdviceLevel.Keep, "已安装程序的目录：请通过「卸载程序」或软件自带的卸载功能移除，不建议直接删文件");
		}
		if (Under(p, ProgramData + "\\package cache"))
		{
			return Make(AdviceLevel.Optional, "安装程序包缓存：删除后修复 / 更新时可能重新下载");
		}
		if (rootName == "programdata" && !Under(p, ProgramData))
		{
			return Make(AdviceLevel.Keep, "应用数据目录（ProgramData）：删除会丢失软件的配置与数据，不建议删除");
		}
		if (Under(p, LocalAppData + "\\programs"))
		{
			return Make(AdviceLevel.Keep, "用户级已安装程序目录：请用「彻底卸载」处理，不建议直接删文件");
		}
		if (!isDir && (ext == ".lnk" || ext == ".url"))
		{
			return Make(AdviceLevel.Optional, "快捷方式：删除后只是少了入口，不影响已安装的程序");
		}

		// ---------- 不建议删除：用户配置文件 / 个人目录 / 应用数据 ----------
		if (parentOfProfile != "" && Under(p, parentOfProfile + "\\default"))
		{
			return Make(AdviceLevel.Keep, "系统默认用户配置目录：删除会影响新建用户，不建议删除");
		}
		if (Under(p, Profile) && (name == "ntuser.dat" || name == "ntuser.dat.log" || name == "ntuser.ini" || name == "usrclass.dat" || name == "usrclass.dat.log"))
		{
			return Make(AdviceLevel.Keep, "当前用户的注册表配置单元：删除会损坏用户配置，禁止删除");
		}
		string rel = Under(p, Profile) ? p.Substring(Profile.Length) : "";
		if (rel != "")
		{
			for (int i = 0; i < PersonalDirs.Length; i++)
			{
				if (rel == PersonalDirs[i] || rel.StartsWith(PersonalDirs[i] + "\\", StringComparison.Ordinal))
				{
					return Make(AdviceLevel.Keep, "个人文件目录（桌面 / 文档 / 图片 / 音乐等）：删除后不可恢复，不建议删除");
				}
			}
		}
		if (parentOfProfile != "" && (Under(p, parentOfProfile + "\\public\\documents") || Under(p, parentOfProfile + "\\public\\pictures") || Under(p, parentOfProfile + "\\public\\music") || Under(p, parentOfProfile + "\\public\\videos") || Under(p, parentOfProfile + "\\public\\desktop")))
		{
			return Make(AdviceLevel.Keep, "公共个人文件目录：删除后不可恢复，不建议删除");
		}
		if (Under(p, Roaming) || Under(p, LocalAppData) || Under(p, ProgramData) || Under(p, Profile + "\\appdata"))
		{
			return Make(AdviceLevel.Keep, "应用配置 / 用户数据目录：删除可能丢失设置、存档或登录状态，建议在应用内清理或通过卸载处理");
		}

		// ---------- 可删除：下载目录 ----------
		if (rel == "\\downloads" || rel.StartsWith("\\downloads\\", StringComparison.Ordinal))
		{
			if (!isDir && (ext == ".msi" || ext == ".msix" || ext == ".appx" || ext == ".msixbundle"))
			{
				return Make(AdviceLevel.Optional, "下载的安装包：软件如果已经安装，安装包可以删除");
			}
			if (!isDir && ext == ".exe")
			{
				if (LooksLikeInstallerName(name))
				{
					return Make(AdviceLevel.Optional, "下载的安装包：软件如果已经安装，安装包可以删除");
				}
				return Make(AdviceLevel.Keep, "下载的可执行程序：看起来是应用 / 便携软件而不是安装包，不建议当作残留删除");
			}
			if (isDir)
			{
				return Make(AdviceLevel.Optional, "下载文件夹中的子文件夹：确认不再需要后可删除（建议先打开看看）");
			}
			if (ext == ".iso" || ext == ".img" || ext == ".vhd" || ext == ".vhdx" || ext == ".wim")
			{
				return Make(AdviceLevel.Optional, "下载的磁盘镜像：确认不再需要后可删除");
			}
			if (ext == ".zip" || ext == ".rar" || ext == ".7z" || ext == ".tar" || ext == ".gz" || ext == ".xz" || ext == ".bz2")
			{
				return Make(AdviceLevel.Optional, "下载的压缩包：已解压或不再需要时可删除");
			}
			return Make(AdviceLevel.Optional, "下载文件夹中的内容：删除后不可恢复，请确认不再需要");
		}

		// ---------- 不建议删除：Users 目录及其下的用户配置文件（兜底保护） ----------
		string usersRoot = (parentOfProfile != "") ? parentOfProfile : Norm((Environment.GetEnvironmentVariable("SystemDrive") ?? "C:") + "\\Users");
		if (usersRoot != "" && Under(p, usersRoot))
		{
			string sub = p.Substring(usersRoot.Length);
			if (sub == "")
			{
				return Make(AdviceLevel.Keep, "用户目录（Users）：包含所有用户的桌面、文档、配置等个人数据，删除会导致数据丢失、无法登录系统，禁止删除");
			}
			string[] segs = sub.TrimStart('\\').Split('\\');
			if (segs.Length == 1)
			{
				if (segs[0] == "public" || segs[0] == "default" || segs[0] == "default user" || segs[0] == "all users")
				{
					return Make(AdviceLevel.Keep, "系统公共 / 默认用户配置目录：删除会影响所有用户与新用户登录，不建议删除");
				}
				return Make(AdviceLevel.Keep, "用户配置文件目录（Users\\" + segs[0] + "）：包含桌面、文档、AppData 等个人数据与用户配置，删除会导致数据丢失、无法登录，禁止删除");
			}
			return Make(AdviceLevel.Keep, "用户目录（Users）下的用户数据 / 配置文件：删除可能丢失个人文件或破坏用户配置，不建议删除；如需清理请进入具体子目录确认");
		}

		// ---------- 可删除：驱动 / 安装残留 ----------
		if (IsDriveRootChild(p) && (name == "perflogs" || name == "amd" || name == "nvidia" || name == "intel" || name == "msdownld.tmp"))
		{
			return Make(AdviceLevel.Optional, "驱动解压残留 / 系统性能日志目录：通常可以删除");
		}

		// ---------- 严格模式（磁盘容量分析）：只有缓存 / 临时文件 / 安装包等才标「可删除」，其余一律「不建议删除」 ----------
		if (strict)
		{
			bool inDownloads = HasSeg(p, "downloads") || HasSeg(p, "下载") || HasSeg(p, "下载目录");
			if (!isDir)
			{
				if (ext == ".msi" || ext == ".msix" || ext == ".appx" || ext == ".msixbundle")
				{
					return Make(AdviceLevel.Optional, inDownloads ? "下载的安装包：软件如果已经安装，安装包可以删除" : "安装包：软件如果已经安装，安装包可以删除");
				}
				if (ext == ".exe")
				{
					if (LooksLikeInstallerName(name))
					{
						return Make(AdviceLevel.Optional, inDownloads ? "下载的安装包：软件如果已经安装，安装包可以删除" : "安装包：确认不再需要后可删除（已安装的软件建议走卸载）");
					}
					return Make(AdviceLevel.Keep, "可执行程序（应用 / 便携软件）：不是缓存或安装包，不建议直接删除；如需移除请走卸载或程序自带的卸载程序");
				}
				if (ext == ".iso" || ext == ".img" || ext == ".vhd" || ext == ".vhdx" || ext == ".wim")
				{
					return Make(AdviceLevel.Optional, "磁盘镜像文件：确认不再需要后可删除");
				}
				if (ext == ".zip" || ext == ".rar" || ext == ".7z" || ext == ".tar" || ext == ".gz" || ext == ".xz" || ext == ".bz2")
				{
					return Make(AdviceLevel.Optional, "压缩包：已解压或不再需要时可删除");
				}
				if (ext == ".log")
				{
					return Make(AdviceLevel.Optional, "日志文件：删除不影响运行（排障时需要请保留）");
				}
				if (ext == ".bak" || ext == ".old" || ext == ".orig")
				{
					return Make(AdviceLevel.Optional, "备份 / 旧版本文件：确认不需要后可删除");
				}
				if (IsPersonalExt(ext))
				{
					if (inDownloads)
					{
						return Make(AdviceLevel.Optional, "下载文件夹中的内容：删除后不可恢复，请确认不再需要");
					}
					return Make(AdviceLevel.Keep, "个人 / 资料文件：删除后不可恢复，不建议删除");
				}
				if (inDownloads)
				{
					return Make(AdviceLevel.Optional, "下载文件夹中的内容：删除后不可恢复，请确认不再需要");
				}
				return Make(AdviceLevel.Keep, "普通文件：不属于缓存、临时文件或安装包，不建议删除");
			}
			if (inDownloads)
			{
				return Make(AdviceLevel.Optional, "下载文件夹中的文件夹：确认不再需要后可删除（建议先打开看看）");
			}
			if (IsDriveRootChild(p))
			{
				return Make(AdviceLevel.Keep, StrictDriveRootFolderReason);
			}
			return Make(AdviceLevel.Keep, StrictPlainFolderReason);
		}

		// ---------- 可删除：普通文件 ----------
		if (!isDir)
		{
			if (ext == ".lnk" || ext == ".url")
			{
				return Make(AdviceLevel.Optional, "快捷方式：删除后只是少了入口，不影响已安装的程序");
			}
			if (ext == ".log")
			{
				return Make(AdviceLevel.Optional, "日志文件：删除不影响运行（排障时需要请保留）");
			}
			if (ext == ".bak" || ext == ".old" || ext == ".orig")
			{
				return Make(AdviceLevel.Optional, "备份 / 旧版本文件：确认不需要后可删除");
			}
			if (ext == ".iso" || ext == ".img" || ext == ".vhd" || ext == ".vhdx" || ext == ".wim")
			{
				return Make(AdviceLevel.Optional, "磁盘镜像文件：体积大，确认不再需要后可删除");
			}
			if (ext == ".zip" || ext == ".rar" || ext == ".7z" || ext == ".tar" || ext == ".gz" || ext == ".xz" || ext == ".bz2")
			{
				return Make(AdviceLevel.Optional, "压缩包：已解压或不再需要时可删除");
			}
			if (ext == ".exe" || ext == ".msi" || ext == ".msix" || ext == ".appx")
			{
				return Make(AdviceLevel.Optional, "可执行程序 / 安装包：确认不再需要后再删除（已安装的软件建议走卸载）");
			}
			if (ext == ".dll" || ext == ".sys" || ext == ".ocx" || ext == ".drv")
			{
				return Make(AdviceLevel.Optional, "程序组件：若属于某个已安装软件，建议通过卸载处理；确认是残留后再删");
			}
			if (IsPersonalExt(ext))
			{
				return Make(AdviceLevel.Optional, "个人 / 资料文件：删除后不可恢复，请确认后再删");
			}
			return Make(AdviceLevel.Optional, "普通文件：确认不再需要后可删除（删除后不可恢复）");
		}

		// ---------- 可删除：普通文件夹 ----------
		if (rel != "")
		{
			return Make(AdviceLevel.Optional, "用户目录下的普通文件夹：删除后不可恢复，请确认内容");
		}
		if (IsDriveRootChild(p))
		{
			return Make(AdviceLevel.Optional, "磁盘根目录下的普通文件夹：非系统文件，确认内容不再需要后可删除（建议先打开看看是什么）");
		}
		return Make(AdviceLevel.Optional, "非系统文件夹：确认内容不再需要后可删除（删除后不可恢复）");
	}
}