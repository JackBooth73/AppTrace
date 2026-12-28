using System.Threading;

namespace AppTrace;

internal static class ToolOperationGate
{
	private static int _active;
	internal static bool IsBusy => Volatile.Read(ref _active) != 0;
	internal static bool TryBegin() => Interlocked.CompareExchange(ref _active, 1, 0) == 0;
	internal static void End() => Interlocked.Exchange(ref _active, 0);
}
