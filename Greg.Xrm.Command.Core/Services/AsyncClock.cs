using System.Diagnostics;

namespace Greg.Xrm.Command.Services
{
	public class AsyncClock : IAsyncClock
	{
		private readonly long started = Stopwatch.GetTimestamp();

		public DateTime UtcNow => DateTime.UtcNow;
		public TimeSpan Elapsed => Stopwatch.GetElapsedTime(started);
		public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) => Task.Delay(delay, cancellationToken);
	}
}
