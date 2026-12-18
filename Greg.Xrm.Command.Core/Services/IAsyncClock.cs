namespace Greg.Xrm.Command.Services
{
	public interface IAsyncClock
	{
		DateTime UtcNow { get; }
		TimeSpan Elapsed { get; }
		Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
	}
}
