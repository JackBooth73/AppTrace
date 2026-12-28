namespace AppTrace;

public class PathEntry
{
	public string Kind = "";

	public string Path = "";

	public string Note = "";

	public long Bytes;

	public bool IsDir;

	public bool Exists = true;

	public bool Nested;

	public bool Included = true;

	public bool Deletable;

	public bool IsRegistry;

	public bool IsRegValue;

	public string RegValueName = "";

	public bool IsService;

	public bool IsTask;

	public string ObjectName = "";

	public AdviceLevel Advice = AdviceLevel.Optional;

	public string AdviceReason = "";
}
