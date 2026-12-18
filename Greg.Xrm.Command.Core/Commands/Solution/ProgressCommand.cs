using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;

namespace Greg.Xrm.Command.Commands.Solution
{
	[Command("solution", "progress", HelpText = "Shows the progress of a solution import selected by recency and optional solution unique name.")]
	public class ProgressCommand : IValidatableObject, ICanProvideUsageExample
	{
		private int maxAsyncWaitTime = 120;
		private bool waitTimeSpecified;

		[Option("solution", "s", Order = 1, HelpText = "Solution unique name. If omitted, shows imports across all solutions, not the configured default solution.")]
		public string? SolutionName { get; set; }

		[Option("instant", "i", Order = 10, DefaultValue = false, HelpText = "Queries import progress once and returns immediately instead of refreshing every five seconds.")]
		public bool Instant { get; set; }

		[Option("max-async-wait-time", "wt", Order = 20, DefaultValue = 120, HelpText = "Maximum monitoring time in minutes. Cannot be specified with --instant true.")]
		[Range(1, int.MaxValue)]
		public int MaxAsyncWaitTime
		{
			get => maxAsyncWaitTime;
			set
			{
				maxAsyncWaitTime = value;
				waitTimeSpecified = true;
			}
		}

		[Option("skip", "skip", Order = 30, DefaultValue = 0, HelpText = "Number of most recent imports to skip after filtering by solution. Use 1 for the penultimate import or 2 for the third most recent.")]
		[Range(0, int.MaxValue)]
		public int Skip { get; set; }

		[Option("utc", "u", Order = 40, DefaultValue = false, HelpText = "Shows timestamps in UTC instead of local time.")]
		public bool Utc { get; set; }

		public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
		{
			if (Instant && waitTimeSpecified)
				yield return new ValidationResult("--max-async-wait-time cannot be specified with --instant true.", [nameof(Instant), nameof(MaxAsyncWaitTime)]);
		}

		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("Monitor the latest solution import, refreshing every five seconds for up to 120 minutes:");
			writer.WriteCodeBlock("pacx solution progress", "Powershell");
			writer.WriteParagraph("Monitor the latest import of a specific solution for up to 30 minutes:");
			writer.WriteCodeBlock("pacx solution progress --solution MySolution --max-async-wait-time 30", "Powershell");
			writer.WriteParagraph("Show a single snapshot without waiting:");
			writer.WriteCodeBlock("pacx solution progress -s MySolution -i", "Powershell");
			writer.WriteParagraph("Show the penultimate import of a solution, with timestamps in UTC:");
			writer.WriteCodeBlock("pacx solution progress --solution MySolution --skip 1 --utc --instant", "Powershell");
			writer.WriteParagraph("Elapsed time is always shown as min(now, completed on) minus started on. Estimated remaining time is shown only while the import is in progress, using elapsed time and progress. Durations use [days.]hh:mm:ss format; unavailable estimates or invalid/missing start times are marked Not available.");
			writer.WriteParagraph("Timestamps use local time by default, including the UTC offset; use --utc to show UTC instead. --skip defaults to 0 (latest import) and applies after the optional solution filter. The solution filter and skip are used only for initial selection; monitoring then tracks that import job by ID even if newer imports start. Estimated completion uses elapsed time and progress; it is unavailable at zero progress or before a valid start time. Monitoring stops when the import completes or reaches 100%. A timeout stops monitoring, not the Dataverse import. A completed import below 100% is reported as failed, including the errors from the import job data XML.");
		}
	}
}
