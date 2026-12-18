using System.Globalization;
using System.ServiceModel;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Greg.Xrm.Command.Commands.Solution
{
	public class ProgressCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		IImportJobRepository importJobs,
		IAnsiConsole console,
		IAsyncClock clock) : ICommandExecutor<ProgressCommand>
	{
		public async Task<CommandResult> ExecuteAsync(ProgressCommand command, CancellationToken cancellationToken)
		{
			ImportJob? latest = null;
			try
			{
				cancellationToken.ThrowIfCancellationRequested();
				output.Write("Connecting to the current dataverse environment...");
				var crm = await organizationServiceRepository.GetCurrentConnectionAsync();
				output.WriteLine("Done", ConsoleColor.Green);

				var started = clock.Elapsed;
				var timeout = TimeSpan.FromMinutes(command.MaxAsyncWaitTime);
				Guid? selectedJobId = null;
				TimeSpan Remaining() => timeout - (clock.Elapsed - started);

				async Task<ImportJob> QueryAsync()
				{
					using var queryCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
					if (!command.Instant)
					{
						var remaining = Remaining();
						if (remaining <= TimeSpan.Zero) throw new MonitoringTimeoutException();
						if (remaining.TotalMilliseconds <= uint.MaxValue - 1)
							queryCancellation.CancelAfter(remaining);
					}

					ImportJob? job;
					try
					{
						job = selectedJobId.HasValue
							? await importJobs.GetByIdAsync(crm, selectedJobId.Value, queryCancellation.Token).WaitAsync(queryCancellation.Token)
							: await importJobs.GetLatestAsync(crm, command.SolutionName, queryCancellation.Token, command.Skip).WaitAsync(queryCancellation.Token);
					}
					catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && queryCancellation.IsCancellationRequested)
					{
						throw new MonitoringTimeoutException();
					}

					if (!command.Instant && Remaining() <= TimeSpan.Zero) throw new MonitoringTimeoutException();
					if (job == null)
						throw new InvalidDataException((string.IsNullOrWhiteSpace(command.SolutionName)
							? "No solution import jobs were found."
							: $"No import jobs were found for solution '{command.SolutionName}'.") +
							(command.Skip > 0 ? $" Requested skip: {command.Skip}." : string.Empty));
					var progress = GetProgress(job);
					if (!double.IsFinite(progress) || progress < 0 || progress > 100)
						throw new InvalidDataException("The import job has no valid progress percentage (0-100).");
					selectedJobId ??= job.Id;
					return job;
				}

				latest = await QueryAsync();
				if (command.Instant)
				{
					output.WriteLine(Describe(latest, command.Utc));
				}
				else
				{
					async Task MonitorAsync(Action refresh)
					{
						while (!IsCompleted(latest))
						{
							var remaining = Remaining();
							if (remaining <= TimeSpan.Zero) throw new MonitoringTimeoutException();
							await clock.DelayAsync(remaining < TimeSpan.FromSeconds(5) ? remaining : TimeSpan.FromSeconds(5), cancellationToken);
							latest = await QueryAsync();
							refresh();
						}
					}

					if (console.Profile.Capabilities.Interactive && console.Profile.Capabilities.Ansi)
					{
						await console.Live(Render(latest, command.Utc)).AutoClear(false).StartAsync(context =>
						{
							context.Refresh();
							return MonitorAsync(() => context.UpdateTarget(Render(latest, command.Utc)));
						});
					}
					else
					{
						void WriteSnapshot()
						{
							console.Write(Render(latest, command.Utc));
							console.WriteLine();
						}
						WriteSnapshot();
						await MonitorAsync(WriteSnapshot);
					}
				}

				return CreateResult(latest, command.Utc);
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch (MonitoringTimeoutException ex)
			{
				var message = $"Monitoring timed out after {command.MaxAsyncWaitTime} minutes. The Dataverse import has not been cancelled.";
				output.WriteLine(message, ConsoleColor.Yellow);
				var result = CommandResult.Fail(message, ex);
				if (latest != null)
					foreach (var value in CreateResult(latest, command.Utc)) result[value.Key] = value.Value;
				result["TimedOut"] = true;
				return result;
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				output.WriteLine(ex.Message, ConsoleColor.Red);
				return CommandResult.Fail(ex.Message, ex);
			}
			catch (InvalidDataException ex)
			{
				output.WriteLine(ex.Message, ConsoleColor.Red);
				return CommandResult.Fail(ex.Message, ex);
			}
			catch (TimeoutException ex)
			{
				output.WriteLine(ex.Message, ConsoleColor.Red);
				return CommandResult.Fail(ex.Message, ex);
			}
		}

		private sealed class MonitoringTimeoutException : TimeoutException { }

		private static double GetProgress(ImportJob job) => job.progress
			?? throw new InvalidDataException("The import job has no progress percentage.");

		private static DateTime? AsUtc(DateTime? date) => date == null || date == DateTime.MinValue
			? null
			: date.Value.Kind == DateTimeKind.Local ? date.Value.ToUniversalTime() : DateTime.SpecifyKind(date.Value, DateTimeKind.Utc);

		private static bool IsCompleted(ImportJob job) => AsUtc(job.completedon).HasValue || job.progress >= 100;

		private DateTime? EstimateCompletion(ImportJob job, DateTime? currentTime = null)
		{
			var now = currentTime ?? clock.UtcNow;
			var started = AsUtc(job.startedon);
			var progress = GetProgress(job);
			if (IsCompleted(job) || started == null || started > now || progress <= 0) return null;

			var remainingTicks = (now - started.Value).Ticks * ((100 - progress) / progress);
			if (!double.IsFinite(remainingTicks) || remainingTicks >= DateTime.MaxValue.Ticks - now.Ticks) return null;
			return now.AddTicks((long)Math.Ceiling(remainingTicks));
		}

		private TimeSpan? ElapsedTime(ImportJob job)
		{
			var now = clock.UtcNow;
			var completed = AsUtc(job.completedon);
			var end = completed.HasValue && completed.Value < now ? completed.Value : now;
			var started = AsUtc(job.startedon);
			return started.HasValue && started.Value <= end ? end - started.Value : null;
		}

		private TimeSpan? EstimatedRemainingTime(ImportJob job)
		{
			var now = clock.UtcNow;
			return EstimateCompletion(job, now) - now;
		}

		private static string FormatDuration(TimeSpan? duration) => duration?.ToString("c", CultureInfo.InvariantCulture) ?? "Not available";

		private string Describe(ImportJob job, bool utc, bool includeProgress = true)
		{
			var zone = utc ? "UTC" : "local";
			var completed = IsCompleted(job);
			var endLabel = completed ? $"Completed on ({zone}):" : $"Estimated completion ({zone}):";
			var startLabel = $"Started on ({zone}):".PadRight(endLabel.Length);
			var lines = new List<string>
			{
				$"Solution: {job.solutionname}",
				$"{startLabel} {FormatDate(AsUtc(job.startedon), utc)}",
			};
			if (includeProgress)
				lines.Add($"Progress: {GetProgress(job).ToString("0.##", CultureInfo.InvariantCulture)}%");
			var endDate = completed ? AsUtc(job.completedon) : EstimateCompletion(job);
			lines.Add($"{endLabel} {FormatDate(endDate, utc)}");
			var durationWidth = completed ? "Elapsed time:".Length : "Estimated remaining time:".Length;
			lines.Add($"{"Elapsed time:".PadRight(durationWidth)} {FormatDuration(ElapsedTime(job))}");
			if (!completed)
				lines.Add($"Estimated remaining time: {FormatDuration(EstimatedRemainingTime(job))}");
			return string.Join(Environment.NewLine, lines);
		}

		private static DateTime DisplayDate(DateTime date, bool utc) => utc ? date : date.ToLocalTime();

		private static string FormatDate(DateTime? date, bool utc) => date.HasValue
			? DisplayDate(date.Value, utc).ToString(utc ? "yyyy-MM-dd HH:mm:ss 'UTC'" : "yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)
			: "Not available";

		private IRenderable Render(ImportJob job, bool utc)
		{
			var filled = (int)(GetProgress(job) / 2);
			return new Rows(
				new Text(string.Empty),
				new Text($"[{new string('\u2588', filled)}{new string('-', 50 - filled)}]  {GetProgress(job).ToString("0.##", CultureInfo.InvariantCulture)}%", new Style(job.HasFailed ? Color.Red : Color.Green)),
				new Text(string.Empty),
				new Text(Describe(job, utc, includeProgress: false)));
		}

		private CommandResult CreateResult(ImportJob job, bool utc)
		{
			var result = job.HasFailed ? CommandResult.Fail(ImportJobErrorFormatter.Format(job.data)) : CommandResult.Success();
			if (job.HasFailed) result["ImportError"] = result.ErrorMessage;
			result["SolutionName"] = job.solutionname ?? string.Empty;
			result["Progress"] = GetProgress(job);
			result["IsCompleted"] = IsCompleted(job);
			result["IsFailed"] = job.HasFailed;
			if (AsUtc(job.startedon) is DateTime started) result["StartedOn"] = DisplayDate(started, utc).ToString("O", CultureInfo.InvariantCulture);
			if (IsCompleted(job))
			{
				if (AsUtc(job.completedon) is DateTime completed) result["CompletedOn"] = DisplayDate(completed, utc).ToString("O", CultureInfo.InvariantCulture);
			}
			else if (EstimateCompletion(job) is DateTime estimate)
				result["EstimatedCompletionOn"] = DisplayDate(estimate, utc).ToString("O", CultureInfo.InvariantCulture);
			result["ElapsedTime"] = FormatDuration(ElapsedTime(job));
			if (!IsCompleted(job)) result["EstimatedRemainingTime"] = FormatDuration(EstimatedRemainingTime(job));
			return result;
		}
	}
}
