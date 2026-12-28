using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace AppTrace;

public static class DiskUsageScanner
{
	private sealed class ScanContext
	{
		public Action<DiskScanProgress> Progress;

		public readonly Stopwatch Watch = Stopwatch.StartNew();

		public long Bytes;

		public long Files;

		public long Directories;

		public void Report(string path, bool force = false)
		{
			if (Progress == null || (!force && Watch.ElapsedMilliseconds < 160))
			{
				return;
			}
			Watch.Restart();
			Progress(new DiskScanProgress
			{
				CurrentPath = path,
				Bytes = Bytes,
				Files = Files,
				Directories = Directories
			});
		}
	}

	public static DiskUsageEntry Scan(string path, Action<DiskScanProgress> progress, CancellationToken cancellationToken)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			throw new ArgumentException("路径不能为空", "path");
		}
		string fullPath = System.IO.Path.GetFullPath(path.Trim().Trim('"'));
		if (!Directory.Exists(fullPath))
		{
			throw new DirectoryNotFoundException("找不到磁盘或文件夹：" + fullPath);
		}
		DiskUsageEntry root = new DiskUsageEntry
		{
			Path = fullPath,
			Name = DisplayName(fullPath),
			IsDirectory = true,
			LastWriteTime = SafeWriteTime(fullPath)
		};
		ScanContext context = new ScanContext
		{
			Progress = progress
		};
		ScanDirectory(root, context, cancellationToken);
		DeletionAdvisor.ClassifyTree(root);
		context.Report(fullPath, force: true);
		return root;
	}

	private static void ScanDirectory(DiskUsageEntry entry, ScanContext context, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		context.Report(entry.Path);
		string[] files = null;
		try
		{
			files = Directory.GetFiles(entry.Path);
		}
		catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException || ex is System.Security.SecurityException)
		{
			entry.ErrorCount++;
			entry.Note = "部分文件无权访问或无法读取";
		}
		if (files != null)
		{
			foreach (string file in files)
			{
				cancellationToken.ThrowIfCancellationRequested();
				try
				{
					FileInfo info = new FileInfo(file);
					long length = info.Length;
					entry.Children.Add(new DiskUsageEntry
					{
						Path = file,
						Name = info.Name,
						IsDirectory = false,
						Size = length,
						LastWriteTime = SafeWriteTime(file),
						Parent = entry
					});
					entry.Size += length;
					entry.FileCount++;
					context.Bytes += length;
					context.Files++;
					if ((context.Files & 63L) == 0L)
					{
						context.Report(file);
					}
				}
				catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException || ex is System.Security.SecurityException || ex is NotSupportedException)
				{
					entry.ErrorCount++;
				}
			}
		}

		string[] directories = null;
		try
		{
			directories = Directory.GetDirectories(entry.Path);
		}
		catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException || ex is System.Security.SecurityException)
		{
			entry.ErrorCount++;
			entry.Note = "部分子文件夹无权访问或无法读取";
		}
		if (directories != null)
		{
			foreach (string directory in directories)
			{
				cancellationToken.ThrowIfCancellationRequested();
				DiskUsageEntry child = new DiskUsageEntry
				{
					Path = directory,
					Name = DisplayName(directory),
					IsDirectory = true,
					Parent = entry,
					LastWriteTime = SafeWriteTime(directory)
				};
				entry.Children.Add(child);
				entry.DirectoryCount++;
				context.Directories++;
				try
				{
					FileAttributes attributes = File.GetAttributes(directory);
					if ((attributes & FileAttributes.ReparsePoint) != 0)
					{
						child.Note = "已跳过目录联接或符号链接，避免重复统计";
						continue;
					}
					ScanDirectory(child, context, cancellationToken);
					entry.Size += child.Size;
					entry.FileCount += child.FileCount;
					entry.DirectoryCount += child.DirectoryCount;
					entry.ErrorCount += child.ErrorCount;
				}
				catch (OperationCanceledException)
				{
					throw;
				}
				catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException || ex is System.Security.SecurityException || ex is NotSupportedException)
				{
					child.ErrorCount++;
					child.Note = "无法读取此文件夹";
					entry.ErrorCount++;
				}
			}
		}
		entry.Children.Sort(CompareEntries);
	}

	private static int CompareEntries(DiskUsageEntry a, DiskUsageEntry b)
	{
		int bySize = b.Size.CompareTo(a.Size);
		if (bySize != 0)
		{
			return bySize;
		}
		return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
	}

	private static string DisplayName(string path)
	{
		string fullPath = System.IO.Path.GetFullPath(path);
		string trimmed = fullPath.TrimEnd('\\', '/');
		if (trimmed.Length == 2 && trimmed[1] == ':')
		{
			return fullPath;
		}
		string name = System.IO.Path.GetFileName(trimmed);
		return string.IsNullOrEmpty(name) ? fullPath : name;
	}

	private static DateTime SafeWriteTime(string path)
	{
		try
		{
			return File.Exists(path) ? File.GetLastWriteTime(path) : Directory.GetLastWriteTime(path);
		}
		catch
		{
			return DateTime.MinValue;
		}
	}
}
