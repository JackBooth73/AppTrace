using System;
using System.Collections.Generic;

namespace AppTrace;

public sealed class DiskUsageEntry
{
	public string Path = "";

	public string Name = "";

	public bool IsDirectory;

	public long Size;

	public long FileCount;

	public long DirectoryCount;

	public int ErrorCount;

	public string Note = "";

	public DateTime LastWriteTime;

	public DiskUsageEntry Parent;

	public readonly List<DiskUsageEntry> Children = new List<DiskUsageEntry>();

	public AdviceLevel Advice = AdviceLevel.Optional;

	public string AdviceReason = "";

	public bool IsAppDir;

	public bool InsideApp;
}

public sealed class DiskScanProgress
{
	public string CurrentPath = "";

	public long Bytes;

	public long Files;

	public long Directories;
}
