using System.Collections.Generic;

namespace AppTrace;

public class AnalysisResult
{
	public string InputPath = "";

	public string ResolvedPath = "";

	public bool IsDir;

	public string DisplayName = "";

	public string Category = "";

	public string VersionText = "";

	public string Publisher = "";

	public string IconPath = "";

	public bool IsShortcut;

	public string ShortcutTarget = "";

	public List<PathEntry> Entries = new List<PathEntry>();

	public List<PathEntry> RegEntries = new List<PathEntry>();

	public List<DownloadInfo> Downloads = new List<DownloadInfo>();

	public string UninstallString = "";

	public string QuietUninstallString = "";

	public string UninstallKeyPath = "";

	public string UninstallDisplayName = "";

	public string InstallLocationFromReg = "";

	public string InstallDateFromReg = "";

	public long TotalBytes;

	public string Warnings = "";

	public bool SystemProtected;

	public double ElapsedSeconds;

	public string FileSha256 = "";

	public long FileSize;

	public bool SigSigned;

	public bool SigTrusted;

	public string SigSigner = "";

	public string SigIssuer = "";

	public string SigValidFrom = "";

	public string SigValidTo = "";

	public string SigNote = "";

	public List<string> Lockers = new List<string>();

	public List<string> Duplicates = new List<string>();

	public List<TimelineEvent> Timeline = new List<TimelineEvent>();

	public List<FootprintItem> Footprint = new List<FootprintItem>();

	public AdviceLevel TopAdvice = AdviceLevel.Optional;

	public string TopAdviceReason = "";
}
