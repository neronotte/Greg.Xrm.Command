using System.Globalization;
using System.ServiceModel;
using Autofac;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services;
using Greg.Xrm.Command.Services.Connection;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Spectre.Console;

namespace Greg.Xrm.Command.Commands.Solution
{
	[TestClass]
	public class ProgressCommandExecutorTest
	{
		private static readonly DateTime Now = new(2026, 12, 18, 12, 10, 0, DateTimeKind.Utc);
		private static readonly Guid JobId = Guid.NewGuid();
		private OutputToMemory output = null!;
		private Mock<IOrganizationServiceRepository> connections = null!;
		private Mock<IOrganizationServiceAsync2> crm = null!;
		private Mock<IImportJobRepository> jobs = null!;
		private Mock<IAsyncClock> clock = null!;
		private IAnsiConsole console = null!;
		private StringWriter rendered = null!;
		private TimeSpan elapsed;
		private List<TimeSpan> delays = null!;

		[TestInitialize]
		public void Initialize()
		{
			output = new OutputToMemory();
			connections = new Mock<IOrganizationServiceRepository>(MockBehavior.Strict);
			crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			jobs = new Mock<IImportJobRepository>(MockBehavior.Strict);
			clock = new Mock<IAsyncClock>(MockBehavior.Strict);
			connections.Setup(c => c.GetCurrentConnectionAsync()).ReturnsAsync(crm.Object);
			elapsed = TimeSpan.Zero;
			delays = [];
			clock.SetupGet(c => c.UtcNow).Returns(() => Now + elapsed);
			clock.SetupGet(c => c.Elapsed).Returns(() => elapsed);
			clock.Setup(c => c.DelayAsync(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
				.Returns((TimeSpan delay, CancellationToken token) =>
				{
					token.ThrowIfCancellationRequested();
					delays.Add(delay);
					elapsed += delay;
					return Task.CompletedTask;
				});
			rendered = new StringWriter();
			console = AnsiConsole.Create(new AnsiConsoleSettings
			{
				Out = new AnsiConsoleOutput(rendered),
				Ansi = AnsiSupport.No,
				Interactive = InteractionSupport.No,
				ColorSystem = ColorSystemSupport.NoColors,
			});
			console.Profile.Width = 120;
		}

		[TestCleanup]
		public void Cleanup() => rendered.Dispose();

		private ProgressCommandExecutor Executor() => new(output, connections.Object, jobs.Object, console, clock.Object);

		private static ImportJob Job(double? progress = 50d, DateTime? completed = null, DateTime? started = null) => new(new Entity("importjob", JobId)
		{
			["solutionname"] = "MySolution",
			["startedon"] = started ?? Now.AddMinutes(-10),
			["progress"] = progress,
			["completedon"] = completed,
		});

		private void SetupJob(ImportJob? job)
		{
			jobs.Setup(j => j.GetLatestAsync(crm.Object, It.IsAny<string?>(), It.IsAny<CancellationToken>())).ReturnsAsync(job);
			if (job != null)
				jobs.Setup(j => j.GetByIdAsync(crm.Object, job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job);
		}

		[TestMethod]
		public async Task InstantShouldQueryOnceAndComputeEstimateInUtc()
		{
			SetupJob(Job());
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true, SolutionName = "MySolution", Utc = true }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(50d, result["Progress"]);
			Assert.AreEqual(Now.AddMinutes(10).ToString("O"), result["EstimatedCompletionOn"]);
			Assert.AreEqual(Now.AddMinutes(-10).ToString("O"), result["StartedOn"]);
			Assert.AreEqual(false, result["IsCompleted"]);
			Assert.IsFalse(result.ContainsKey("CompletedOn"));
			StringAssert.Contains(output.ToString(), "Started on (UTC):           2026-12-18 12:00:00 UTC");
			StringAssert.Contains(output.ToString(), "Progress: 50%");
			StringAssert.Contains(output.ToString(), "Estimated completion (UTC): 2026-12-18 12:20:00 UTC");
			Assert.IsFalse(output.ToString().Contains("Completed on (UTC):", StringComparison.Ordinal));
			Assert.IsEmpty(delays);
			Assert.AreEqual(string.Empty, rendered.ToString());
			jobs.Verify(j => j.GetLatestAsync(crm.Object, "MySolution", It.Is<CancellationToken>(t => t.CanBeCanceled)), Times.Once);
			connections.Verify(c => c.GetCurrentConnectionAsync(), Times.Once);
		}

		[TestMethod]
		[DataRow(0d)]
		[DataRow(double.Epsilon)]
		public async Task EstimateShouldBeUnavailableWhenItCannotBeCalculated(double progress)
		{
			SetupJob(Job(progress));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.IsFalse(result.ContainsKey("EstimatedCompletionOn"));
			StringAssert.Contains(output.ToString(), "Estimated completion (local): Not available");
		}

		[TestMethod]
		[DataRow("missing")]
		[DataRow("future")]
		[DataRow("sentinel")]
		public async Task InvalidStartTimesShouldNotProduceAnEstimate(string kind)
		{
			DateTime? started = kind switch { "missing" => null, "future" => Now.AddMinutes(1), _ => DateTime.MinValue };
			SetupJob(new ImportJob(new Entity("importjob") { ["startedon"] = started, ["progress"] = 50d }));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.IsFalse(result.ContainsKey("EstimatedCompletionOn"));
			StringAssert.Contains(output.ToString(), "Estimated completion (local): Not available");
		}

		[TestMethod]
		public async Task UnspecifiedDataverseDatesShouldBeTreatedAsUtc()
		{
			SetupJob(Job(started: DateTime.SpecifyKind(Now.AddMinutes(-10), DateTimeKind.Unspecified)));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true, Utc = true }, CancellationToken.None);
			Assert.AreEqual(Now.AddMinutes(-10).ToString("O"), result["StartedOn"]);
			Assert.AreEqual(Now.AddMinutes(10).ToString("O"), result["EstimatedCompletionOn"]);
		}

		[TestMethod]
		[DataRow(true, 100d)]
		[DataRow(false, 100d)]
		public async Task CompletedJobsShouldShowCompletionWithoutEstimateOrDelay(bool instant, double progress)
		{
			SetupJob(Job(progress, Now));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = instant, Utc = true }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(true, result["IsCompleted"]);
			Assert.AreEqual(Now.ToString("O"), result["CompletedOn"]);
			Assert.IsFalse(result.ContainsKey("EstimatedCompletionOn"));
			var text = output.ToString() + rendered.ToString();
			StringAssert.Contains(text, "Completed on (UTC): 2026-12-18 12:10:00 UTC");
			Assert.IsFalse(text.Contains("Estimated completion", StringComparison.Ordinal));
			Assert.IsEmpty(delays);
			jobs.Verify(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		public async Task HundredPercentShouldStopEvenWhenCompletionDateIsNotAvailable()
		{
			SetupJob(Job(100));
			var result = await Executor().ExecuteAsync(new ProgressCommand(), CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(true, result["IsCompleted"]);
			Assert.IsFalse(result.ContainsKey("CompletedOn"));
			Assert.IsFalse(result.ContainsKey("EstimatedCompletionOn"));
			StringAssert.Contains(rendered.ToString(), new string('\u2588', 50));
			Assert.IsEmpty(delays);
		}

		[TestMethod]
		[DataRow(null, 0)]
		[DataRow("MySolution", 0)]
		[DataRow(null, 2)]
		[DataRow("MySolution", 2)]
		public async Task MonitoringShouldKeepSelectedJobWhenNewerImportsAppear(string? solutionName, int skip)
		{
			var selectedId = Guid.NewGuid();
			Entity Snapshot(double progress) => new("importjob", selectedId)
			{
				["solutionname"] = "MySolution",
				["startedon"] = Now.AddMinutes(-10),
				["progress"] = progress,
			};
			var initial = Enumerable.Range(0, skip)
				.Select(_ => new Entity("importjob", Guid.NewGuid()) { ["progress"] = 100d }).ToList();
			initial.Add(Snapshot(25));
			crm.SetupSequence(c => c.RetrieveMultipleAsync(It.IsAny<Microsoft.Xrm.Sdk.Query.QueryBase>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection(initial))
				.ReturnsAsync(new EntityCollection(Enumerable.Range(0, skip + 1)
					.Select(_ => new Entity("importjob", Guid.NewGuid()) { ["solutionname"] = "NewerImport", ["progress"] = 100d }).ToList()));
			crm.SetupSequence(c => c.RetrieveAsync("importjob", selectedId, It.IsAny<Microsoft.Xrm.Sdk.Query.ColumnSet>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(Snapshot(50))
				.ReturnsAsync(Snapshot(100));

			var executor = new ProgressCommandExecutor(output, connections.Object, new ImportJob.Repository(), console, clock.Object);
			var result = await executor.ExecuteAsync(new ProgressCommand { SolutionName = solutionName, Skip = skip }, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual("MySolution", result["SolutionName"]);
			Assert.AreEqual(100d, result["Progress"]);
			Assert.AreEqual(2, delays.Count);
			StringAssert.Contains(rendered.ToString(), "]  50%");
			Assert.IsFalse(rendered.ToString().Contains("NewerImport", StringComparison.Ordinal));
			crm.Verify(c => c.RetrieveMultipleAsync(It.IsAny<Microsoft.Xrm.Sdk.Query.QueryBase>(), It.IsAny<CancellationToken>()), Times.Once);
			crm.Verify(c => c.RetrieveAsync("importjob", selectedId, It.IsAny<Microsoft.Xrm.Sdk.Query.ColumnSet>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public async Task MonitoringShouldPollSelectedIdEveryFiveSecondsAndRenderFinalState(bool interactive)
		{
			if (interactive)
			{
				console = AnsiConsole.Create(new AnsiConsoleSettings
				{
					Out = new AnsiConsoleOutput(rendered),
					Ansi = AnsiSupport.Yes,
					Interactive = InteractionSupport.Yes,
					ColorSystem = ColorSystemSupport.NoColors,
				});
				console.Profile.Width = 120;
			}
			jobs.Setup(j => j.GetLatestAsync(crm.Object, "MySolution", It.IsAny<CancellationToken>())).ReturnsAsync(Job(25));
			jobs.SetupSequence(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>()))
				.ReturnsAsync(Job(50))
				.ReturnsAsync(Job(100, Now.AddSeconds(10)));
			var result = await Executor().ExecuteAsync(new ProgressCommand { SolutionName = "MySolution", Utc = true }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(100d, result["Progress"]);
			CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5) }, delays);
			jobs.Verify(j => j.GetLatestAsync(crm.Object, "MySolution", It.IsAny<CancellationToken>()), Times.Once);
			jobs.Verify(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>()), Times.Exactly(2));
			StringAssert.Contains(rendered.ToString(), "]  25%");
			StringAssert.Contains(rendered.ToString(), "]  50%");
			Assert.IsFalse(rendered.ToString().Contains("Progress:", StringComparison.Ordinal));
			StringAssert.Contains(rendered.ToString(), new string('\u2588', 12) + new string('-', 38));
			StringAssert.Contains(rendered.ToString(), new string('\u2588', 50));
			StringAssert.Contains(rendered.ToString(), "]  100%");
			StringAssert.Contains(rendered.ToString(), "Completed on (UTC): 2026-12-18 12:10:10 UTC");
			var frames = System.Text.RegularExpressions.Regex.Replace(rendered.ToString(), @"\x1B\[\d+A", "\n");
			var plainText = System.Text.RegularExpressions.Regex.Replace(frames, @"\x1B\[[0-?]*[ -/]*[@-~]", string.Empty);
			var lines = plainText.Split('\n').Select(line => line.TrimEnd()).ToArray();
			var bars = lines.Select((line, index) => (line, index)).Where(item => item.line.StartsWith("[\u2588", StringComparison.Ordinal)).ToArray();
			Assert.IsTrue(bars.Length >= 3);
			foreach (var (_, index) in bars)
			{
				Assert.IsTrue(index > 0);
				Assert.AreEqual(string.Empty, lines[index - 1], "A blank line must precede the progress bar.");
				Assert.AreEqual(string.Empty, lines[index + 1], "A blank line must follow the progress bar.");
				StringAssert.StartsWith(lines[index + 2], "Solution:");
			}
			Assert.IsFalse(plainText.Contains('#'));
		}

		[TestMethod]
		public async Task MissingSolutionShouldQueryAcrossAllSolutionsWithoutResolvingDefault()
		{
			SetupJob(Job());
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			jobs.Verify(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>()), Times.Once);
			connections.Verify(c => c.GetCurrentConnectionAsync(), Times.Once);
			connections.VerifyNoOtherCalls();
		}

		[TestMethod]
		[DataRow(1)]
		[DataRow(120)]
		public async Task TimeoutShouldStopAtExactMinuteLimitAndPreserveLastSnapshot(int minutes)
		{
			SetupJob(Job());
			var result = await Executor().ExecuteAsync(new ProgressCommand { MaxAsyncWaitTime = minutes }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			Assert.AreEqual(true, result["TimedOut"]);
			Assert.AreEqual(50d, result["Progress"]);
			Assert.AreEqual(TimeSpan.FromMinutes(minutes), elapsed);
			Assert.AreEqual(minutes * 12, delays.Count);
			Assert.IsTrue(delays.All(d => d == TimeSpan.FromSeconds(5)));
			jobs.Verify(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>()), Times.Once);
			jobs.Verify(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>()), Times.Exactly(minutes * 12 - 1));
			StringAssert.Contains(output.ToString(), "The Dataverse import has not been cancelled");
		}

		[TestMethod]
		public async Task FinalWaitShouldNotOverrunDeadlineWhenQueriesTakeTime()
		{
			jobs.Setup(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>()))
				.Returns(() => { elapsed += TimeSpan.FromSeconds(2); return Task.FromResult<ImportJob?>(Job()); });
			jobs.Setup(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>()))
				.Returns(() => { elapsed += TimeSpan.FromSeconds(2); return Task.FromResult(Job()); });
			var result = await Executor().ExecuteAsync(new ProgressCommand { MaxAsyncWaitTime = 1 }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			Assert.AreEqual(TimeSpan.FromMinutes(1), elapsed);
			Assert.AreEqual(TimeSpan.FromSeconds(2), delays[^1]);
			Assert.AreEqual(true, result["TimedOut"]);
		}

		[TestMethod]
		[DataRow(null)]
		[DataRow("MissingSolution")]
		public async Task EmptyHistoryShouldFailExplicitlyWithoutPolling(string? solution)
		{
			SetupJob(null);
			var result = await Executor().ExecuteAsync(new ProgressCommand { SolutionName = solution }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, solution == null ? "No solution import jobs" : "MissingSolution");
			Assert.IsEmpty(delays);
			Assert.IsFalse(result.ContainsKey("Progress"));
		}

		[TestMethod]
		[DataRow(null)]
		[DataRow(-1d)]
		[DataRow(101d)]
		[DataRow(double.NaN)]
		[DataRow(double.PositiveInfinity)]
		public async Task InvalidProgressShouldFailExplicitly(double? progress)
		{
			SetupJob(Job(progress));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "progress percentage");
			Assert.IsEmpty(delays);
		}

		[TestMethod]
		public async Task DataverseFaultShouldBeReported()
		{
			jobs.Setup(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>()))
				.ThrowsAsync(new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "Access denied"));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "Access denied");
			StringAssert.Contains(output.ToString(), "Access denied");
		}

		[TestMethod]
		public async Task MissingSelectedJobShouldFailWithoutSelectingAnotherImport()
		{
			SetupJob(Job());
			jobs.Setup(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>()))
				.ThrowsAsync(new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "Selected import no longer exists"));

			var result = await Executor().ExecuteAsync(new ProgressCommand(), CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "Selected import no longer exists");
			jobs.Verify(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>()), Times.Once);
			jobs.Verify(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>()), Times.Once);
			Assert.AreEqual(1, delays.Count);
		}

		[TestMethod]
		public async Task ServiceTimeoutShouldNotBeMisreportedAsMonitoringDeadline()
		{
			jobs.Setup(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException("Dataverse unavailable"));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			Assert.AreEqual("Dataverse unavailable", result.ErrorMessage);
			Assert.IsFalse(result.ContainsKey("TimedOut"));
		}

		[TestMethod]
		public async Task CancellationShouldPropagateBeforeConnection()
		{
			using var cancellation = new CancellationTokenSource();
			cancellation.Cancel();
			await Assert.ThrowsAsync<OperationCanceledException>(() => Executor().ExecuteAsync(new ProgressCommand(), cancellation.Token));
			connections.Verify(c => c.GetCurrentConnectionAsync(), Times.Never);
		}

		[TestMethod]
		public async Task CancellationDuringDelayShouldStopWithoutAnotherQuery()
		{
			SetupJob(Job());
			using var cancellation = new CancellationTokenSource();
			clock.Setup(c => c.DelayAsync(It.IsAny<TimeSpan>(), cancellation.Token)).Returns(() =>
			{
				cancellation.Cancel();
				return Task.FromCanceled(cancellation.Token);
			});
			await Assert.ThrowsAsync<OperationCanceledException>(() => Executor().ExecuteAsync(new ProgressCommand(), cancellation.Token));
			jobs.Verify(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public async Task FailedImportShouldReturnXmlErrorForEngineWithoutPrintingIt(bool instant)
		{
			var failed = new ImportJob(new Entity("importjob")
			{
				["solutionname"] = "MySolution",
				["progress"] = 75d,
				["startedon"] = Now.AddMinutes(-10),
				["completedon"] = Now,
				["data"] = "<importexportxml><entities><entity><result result=\"failure\" errorcode=\"0x8004\" errortext=\"Missing dependency &amp; reference [Widget]\" /></entity></entities></importexportxml>",
			});
			SetupJob(failed);
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = instant }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			Assert.AreEqual(true, result["IsCompleted"]);
			Assert.AreEqual(true, result["IsFailed"]);
			Assert.AreEqual(75d, result["Progress"]);
			StringAssert.Contains(result.ErrorMessage, "[0x8004] Missing dependency & reference [Widget]");
			Assert.AreEqual(result.ErrorMessage, result["ImportError"]);
			var text = output.ToString() + rendered.ToString();
			StringAssert.Contains(text, instant ? "Progress: 75%" : "]  75%");
			StringAssert.Contains(text, "Completed on (local):");
			Assert.IsFalse(text.Contains("Solution import failed.", StringComparison.Ordinal));
			Assert.IsFalse(text.Contains("Missing dependency", StringComparison.Ordinal));
			Assert.IsFalse(result.ContainsKey("EstimatedCompletionOn"));
			Assert.IsEmpty(delays);
		}

		[TestMethod]
		public async Task MonitoringShouldStopOnFailureAndShowErrorInsteadOfEstimate()
		{
			jobs.Setup(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>())).ReturnsAsync(Job(25));
			jobs.Setup(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>()))
				.ReturnsAsync(new ImportJob(new Entity("importjob", JobId)
				{
					["progress"] = 60d,
					["completedon"] = Now,
					["data"] = "<log><result errortext=\"Import stopped\" /></log>",
				}));
			var result = await Executor().ExecuteAsync(new ProgressCommand(), CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "Import stopped");
			Assert.IsFalse(rendered.ToString().Contains("Import stopped", StringComparison.Ordinal));
			Assert.IsFalse(output.ToString().Contains("Import stopped", StringComparison.Ordinal));
			StringAssert.Contains(rendered.ToString(), "]  60%");
			Assert.AreEqual(1, delays.Count);
			jobs.Verify(j => j.GetLatestAsync(crm.Object, null, It.IsAny<CancellationToken>()), Times.Once);
			jobs.Verify(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		[DataRow(null, "data field is empty")]
		[DataRow("<invalid", "Unable to parse import job error XML")]
		[DataRow("<log><detail>Unexpected format</detail></log>", "Unexpected format")]
		[DataRow("<log><ErrorMessage>Nested failure</ErrorMessage></log>", "Nested failure")]
		[DataRow("<!DOCTYPE log [<!ENTITY x SYSTEM 'file:///not-accessed'>]><log>&x;</log>", "Unable to parse import job error XML")]
		public async Task FailedImportsShouldRemainDiagnosableWithMissingOrUnexpectedXml(string? data, string expected)
		{
			SetupJob(new ImportJob(new Entity("importjob") { ["progress"] = 10d, ["completedon"] = Now, ["data"] = data }));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, expected);
			Assert.IsFalse(output.ToString().Contains(expected, StringComparison.Ordinal));
		}

		[TestMethod]
		[DataRow(true, true, false)]
		[DataRow(true, false, false)]
		[DataRow(false, true, false)]
		[DataRow(false, false, false)]
		[DataRow(true, true, true)]
		[DataRow(true, false, true)]
		[DataRow(false, true, true)]
		[DataRow(false, false, true)]
		public async Task TimestampsShouldUseRequestedZoneInSnapshotsMonitoringAndResults(bool instant, bool utc, bool completed)
		{
			SetupJob(Job(completed ? 100 : 50, completed ? Now : null));
			var command = new ProgressCommand { Instant = instant, Utc = utc };
			if (!instant) command.MaxAsyncWaitTime = 1;

			var result = await Executor().ExecuteAsync(command, CancellationToken.None);

			Assert.AreEqual(instant || completed, result.IsSuccess);
			var zone = utc ? "UTC" : "local";
			var format = utc ? "yyyy-MM-dd HH:mm:ss 'UTC'" : "yyyy-MM-dd HH:mm:ss zzz";
			DateTime Display(DateTime value) => utc ? value : value.ToLocalTime();
			var text = output.ToString() + rendered.ToString();
			var startSpacing = new string(' ', completed ? 3 : 11);
			StringAssert.Contains(text, $"Started on ({zone}):{startSpacing}{Display(Now.AddMinutes(-10)).ToString(format, CultureInfo.InvariantCulture)}");
			var timestampLines = text.Split('\n');
			var startedTimestampLine = timestampLines.First(line => line.StartsWith("Started on", StringComparison.Ordinal));
			var endTimestampLine = timestampLines.First(line => line.StartsWith(completed ? "Completed on" : "Estimated completion", StringComparison.Ordinal));
			Assert.AreEqual(endTimestampLine.IndexOf("2026-", StringComparison.Ordinal), startedTimestampLine.IndexOf("2026-", StringComparison.Ordinal));
			Assert.AreEqual(Display(Now.AddMinutes(-10)).ToString("O", CultureInfo.InvariantCulture), result["StartedOn"]);
			if (completed)
			{
				StringAssert.Contains(text, $"Completed on ({zone}): {Display(Now).ToString(format, CultureInfo.InvariantCulture)}");
				Assert.AreEqual(Display(Now).ToString("O", CultureInfo.InvariantCulture), result["CompletedOn"]);
				var lines = text.Split('\n');
				var startedLine = lines.First(line => line.StartsWith("Started on", StringComparison.Ordinal));
				var completedLine = lines.First(line => line.StartsWith("Completed on", StringComparison.Ordinal));
				Assert.AreEqual(completedLine.IndexOf("2026-", StringComparison.Ordinal), startedLine.IndexOf("2026-", StringComparison.Ordinal));
				Assert.IsFalse(result.ContainsKey("EstimatedCompletionOn"));
			}
			else
			{
				StringAssert.Contains(text, $"Estimated completion ({zone}): {Display(Now.AddMinutes(10)).ToString(format, CultureInfo.InvariantCulture)}");
				var finalEstimate = Now.AddMinutes(10) + elapsed + elapsed;
				Assert.AreEqual(Display(finalEstimate).ToString("O", CultureInfo.InvariantCulture), result["EstimatedCompletionOn"]);
				Assert.IsFalse(result.ContainsKey("CompletedOn"));
				if (!instant) Assert.AreEqual(true, result["TimedOut"]);
			}
			Assert.IsFalse(text.Contains(utc ? "Started on (local):" : "Started on (UTC):", StringComparison.Ordinal));
		}

		[TestMethod]
		[DataRow(true, "MySolution")]
		[DataRow(false, "MySolution")]
		[DataRow(true, null)]
		[DataRow(false, null)]
		public async Task SkipShouldApplyOnlyToInitialSelection(bool instant, string? solutionName)
		{
			jobs.Setup(j => j.GetLatestAsync(crm.Object, solutionName, It.IsAny<CancellationToken>(), 2)).ReturnsAsync(Job(50));
			jobs.Setup(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>())).ReturnsAsync(Job(100, Now.AddSeconds(5)));

			var result = await Executor().ExecuteAsync(new ProgressCommand { SolutionName = solutionName, Skip = 2, Instant = instant }, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(instant ? 50d : 100d, result["Progress"]);
			jobs.Verify(j => j.GetLatestAsync(crm.Object, solutionName, It.IsAny<CancellationToken>(), 2), Times.Once);
			jobs.Verify(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>()), Times.Exactly(instant ? 0 : 1));
			Assert.AreEqual(instant ? 0 : 1, delays.Count);
		}

		[TestMethod]
		public async Task MissingHistoricalImportShouldReportRequestedSkip()
		{
			jobs.Setup(j => j.GetLatestAsync(crm.Object, "MySolution", It.IsAny<CancellationToken>(), 5)).ReturnsAsync((ImportJob?)null);
			var result = await Executor().ExecuteAsync(new ProgressCommand { SolutionName = "MySolution", Skip = 5, Instant = true }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "MySolution");
			StringAssert.Contains(result.ErrorMessage, "Requested skip: 5");
			Assert.IsEmpty(delays);
		}

		[TestMethod]
		[DataRow(true, false)]
		[DataRow(false, false)]
		[DataRow(true, true)]
		[DataRow(false, true)]
		public async Task DurationsShouldShowElapsedAlwaysAndRemainingOnlyWhileRunning(bool instant, bool completed)
		{
			if (completed)
				SetupJob(Job(100, Now.AddMinutes(-2)));
			else
			{
				SetupJob(Job(50));
				jobs.Setup(j => j.GetByIdAsync(crm.Object, JobId, It.IsAny<CancellationToken>())).ReturnsAsync(Job(100, Now.AddSeconds(5)));
			}

			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = instant }, CancellationToken.None);
			var text = output.ToString() + rendered.ToString();
			StringAssert.Contains(text, "Elapsed time:");
			StringAssert.Contains(text, completed ? "00:08:00" : "00:10:00");
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(completed ? "00:08:00" : instant ? "00:10:00" : "00:10:05", result["ElapsedTime"]);
			if (completed)
			{
				Assert.IsFalse(text.Contains("Estimated remaining time:", StringComparison.Ordinal));
				Assert.IsFalse(result.ContainsKey("EstimatedRemainingTime"));
			}
			else
			{
				StringAssert.Contains(text, "Estimated remaining time: 00:10:00");
				if (instant) Assert.AreEqual("00:10:00", result["EstimatedRemainingTime"]);
				else Assert.IsFalse(result.ContainsKey("EstimatedRemainingTime"));
			}
		}

		[TestMethod]
		[DataRow(0, false, "00:00:00")]
		[DataRow(2, false, "00:10:00")]
		[DataRow(-2, false, "00:08:00")]
		[DataRow(-2, true, "00:08:00")]
		public async Task ElapsedShouldUseEarlierOfNowAndCompletionIncludingFailures(int completedMinutes, bool failed, string expected)
		{
			var started = completedMinutes == 0 ? Now : Now.AddMinutes(-10);
			SetupJob(Job(failed ? 75 : 100, Now.AddMinutes(completedMinutes), started));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.AreEqual(expected, result["ElapsedTime"]);
			Assert.IsFalse(result.ContainsKey("EstimatedRemainingTime"));
			Assert.IsFalse(output.ToString().Contains("Estimated remaining time:", StringComparison.Ordinal));
		}

		[TestMethod]
		public async Task DurationsShouldPreserveDaysForLongImports()
		{
			SetupJob(Job(50, started: Now.AddDays(-2).AddHours(-3)));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.AreEqual("2.03:00:00", result["ElapsedTime"]);
			Assert.AreEqual("2.03:00:00", result["EstimatedRemainingTime"]);
		}

		[TestMethod]
		public async Task ZeroProgressShouldKeepElapsedButReportRemainingAsUnavailable()
		{
			SetupJob(Job(0));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.AreEqual("00:10:00", result["ElapsedTime"]);
			Assert.AreEqual("Not available", result["EstimatedRemainingTime"]);
			StringAssert.Contains(output.ToString(), "Estimated remaining time: Not available");
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public async Task MissingOrFutureStartShouldNotInventDurations(bool future)
		{
			SetupJob(new ImportJob(new Entity("importjob") { ["progress"] = 50d, ["startedon"] = future ? Now.AddMinutes(1) : null }));
			var result = await Executor().ExecuteAsync(new ProgressCommand { Instant = true }, CancellationToken.None);
			Assert.AreEqual("Not available", result["ElapsedTime"]);
			Assert.AreEqual("Not available", result["EstimatedRemainingTime"]);
			StringAssert.Contains(output.ToString(), "Elapsed time:");
		}

		[TestMethod]
		public void ExecutorShouldResolveWithCoreModule()
		{
			var builder = new ContainerBuilder();
			builder.RegisterModule(new IoCModule());
			builder.RegisterInstance(connections.Object).As<IOrganizationServiceRepository>();
			builder.RegisterInstance(output).As<IOutput>();
			builder.RegisterInstance(console).As<IAnsiConsole>();
			builder.RegisterType<ProgressCommandExecutor>().As<ICommandExecutor<ProgressCommand>>();
			using var container = builder.Build();
			Assert.IsNotNull(container.Resolve<IImportJobRepository>());
			Assert.IsNotNull(container.Resolve<IAsyncClock>());
			Assert.IsNotNull(container.Resolve<ICommandExecutor<ProgressCommand>>());
		}
	}
}
