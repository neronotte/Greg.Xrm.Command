using System.Globalization;
using System.ServiceModel;
using Autofac;
using CsvHelper;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Newtonsoft.Json.Linq;
using ListCommand = Greg.Xrm.Command.Commands.Solution.HistoryCommand;
using ListCommandExecutor = Greg.Xrm.Command.Commands.Solution.HistoryCommandExecutor;

namespace Greg.Xrm.Command.Commands.SolutionTests
{
	[TestClass]
	public class HistoryCommandExecutorTest
	{
		private static readonly DateTime Start = new(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
		private OutputToMemory output = null!;
		private Mock<IOrganizationServiceRepository> connections = null!;
		private Mock<IOrganizationServiceAsync2> crm = null!;
		private Mock<ISolutionHistoryRepository> history = null!;

		[TestInitialize]
		public void Initialize()
		{
			output = new OutputToMemory();
			connections = new Mock<IOrganizationServiceRepository>(MockBehavior.Strict);
			crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			history = new Mock<ISolutionHistoryRepository>(MockBehavior.Strict);
			connections.Setup(c => c.GetCurrentConnectionAsync()).ReturnsAsync(crm.Object);
		}

		private ListCommandExecutor Executor() => new(output, connections.Object, history.Object);

		private static Entity Row() => new("msdyn_solutionhistory")
		{
			["msdyn_name"] = "MySolution",
			["msdyn_starttime"] = Start,
			["msdyn_endtime"] = Start.AddMinutes(2),
			["msdyn_solutionversion"] = "1.2.3.4",
			["msdyn_publishername"] = "MyPublisher",
			["msdyn_operation"] = new OptionSetValue(0),
			["msdyn_suboperation"] = new OptionSetValue(3),
			["msdyn_status"] = new OptionSetValue(1),
			["msdyn_result"] = true,
			["msdyn_errorcode"] = "0",
		};

		private void SetupRows(params Entity[] entities) => history
			.Setup(repository => repository.GetAsync(crm.Object, It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(entities.Select(entity => new SolutionHistory(entity)).ToArray());

		[TestMethod]
		public async Task TableShouldShowPortalColumnsAndForwardFilterAndPagination()
		{
			SetupRows(Row());
			using var cancellation = new CancellationTokenSource();
			var result = await Executor().ExecuteAsync(new ListCommand { SolutionName = "MySolution", Skip = 20, Take = 10 }, cancellation.Token);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(1, result["Count"]);
			Assert.AreEqual(20, result["Skip"]);
			Assert.AreEqual(10, result["Take"]);
			var text = output.ToString();
			foreach (var value in new[] { "Name", "Start time", "End time", "Version", "Publisher name", "Operation", "Suboperation", "Result", "Error code", "MySolution", "MyPublisher", "1.2.3.4", "Import", "Update", "Success" })
				StringAssert.Contains(text, value);
			StringAssert.Contains(text, Start.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
			history.Verify(repository => repository.GetAsync(crm.Object, "MySolution", 20, 10, cancellation.Token), Times.Once);
			connections.Verify(c => c.GetCurrentConnectionAsync(), Times.Once);
			connections.VerifyNoOtherCalls();
		}

		[TestMethod]
		public async Task JsonShouldBeParseableArrayWithoutDiagnosticsOrEngineSummary()
		{
			SetupRows(Row());
			var result = await Executor().ExecuteAsync(new ListCommand { Format = ListCommand.OutputFormat.Json }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.IsEmpty(result);
			var array = JArray.Parse(output.ToString());
			Assert.AreEqual(1, array.Count);
			var row = (JObject)array[0];
			CollectionAssert.AreEquivalent(new[] { "Name", "StartTime", "EndTime", "Version", "PublisherName", "Operation", "Suboperation", "Result", "ErrorCode" }, row.Properties().Select(property => property.Name).ToArray());
			Assert.AreEqual("MySolution", (string?)row["Name"]);
			Assert.AreEqual("Import", (string?)row["Operation"]);
			Assert.AreEqual("Update", (string?)row["Suboperation"]);
			Assert.AreEqual("Success", (string?)row["Result"]);
			Assert.AreEqual("1.2.3.4", (string?)row["Version"]);
			Assert.AreEqual("MyPublisher", (string?)row["PublisherName"]);
			Assert.AreEqual(JTokenType.Null, row["ErrorCode"]!.Type);
			Assert.AreEqual(new DateTimeOffset(Start).ToLocalTime(), row["StartTime"]!.ToObject<DateTimeOffset>());
			Assert.AreEqual(new DateTimeOffset(Start.AddMinutes(2)).ToLocalTime(), row["EndTime"]!.ToObject<DateTimeOffset>());
			history.Verify(repository => repository.GetAsync(crm.Object, null, 0, 50, CancellationToken.None), Times.Once);
		}

		[TestMethod]
		[DataRow("Comma, quote \" newline\r\nnext", "Comma, quote \" newline\r\nnext")]
		[DataRow("[Widget]", "[Widget]")]
		[DataRow("=1+1", "'=1+1")]
		[DataRow("+1", "'+1")]
		[DataRow("@formula", "'@formula")]
		public async Task CsvShouldRoundTripSpecialCharactersAndEscapeFormulas(string name, string expected)
		{
			var entity = Row();
			entity["msdyn_name"] = name;
			SetupRows(entity);
			var result = await Executor().ExecuteAsync(new ListCommand { Format = ListCommand.OutputFormat.CSV }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.IsEmpty(result);
			using var reader = new CsvReader(new StringReader(output.ToString()), CultureInfo.InvariantCulture);
			Assert.IsTrue(reader.Read());
			reader.ReadHeader();
			CollectionAssert.AreEqual(new[] { "Name", "Start time", "End time", "Version", "Publisher name", "Operation", "Suboperation", "Result", "Error code" }, reader.HeaderRecord);
			Assert.IsTrue(reader.Read());
			Assert.AreEqual(expected, reader.GetField("Name"));
			Assert.AreEqual("Import", reader.GetField("Operation"));
			Assert.AreEqual("Success", reader.GetField("Result"));
			Assert.AreEqual(string.Empty, reader.GetField("Error code"));
			Assert.IsFalse(reader.Read());
		}

		[TestMethod]
		[DataRow(0, 0, "Import", "None")]
		[DataRow(1, 1, "Uninstall", "New")]
		[DataRow(2, 2, "Export", "Upgrade")]
		[DataRow(0, 3, "Import", "Update")]
		[DataRow(1, 4, "Uninstall", "Delete")]
		[DataRow(3, 5, "Publish", "InlineUpgrade")]
		[DataRow(4, 6, "PublishAll", "WaitingForMissingPackages")]
		[DataRow(5, 7, "LanguageProvision", "InstalledMissingPackages")]
		[DataRow(6, 8, "ImportTranslation", "FailedInstallingMissingPackages")]
		[DataRow(7, 0, "RibbonMetadataGeneration", "None")]
		[DataRow(8, 0, "WorkflowSetState", "None")]
		[DataRow(9, 0, "None", "None")]
		[DataRow(10, 0, "ExportLite", "None")]
		[DataRow(11, 0, "UpdatingMissingPackages", "None")]
		[DataRow(99, 99, "Unknown (99)", "Unknown (99)")]
		public async Task ChoiceValuesShouldHaveReadableLabels(int operation, int suboperation, string operationLabel, string suboperationLabel)
		{
			var entity = Row();
			entity["msdyn_operation"] = new OptionSetValue(operation);
			entity["msdyn_suboperation"] = new OptionSetValue(suboperation);
			SetupRows(entity);
			await Executor().ExecuteAsync(new ListCommand { Format = ListCommand.OutputFormat.Json }, CancellationToken.None);
			var row = JArray.Parse(output.ToString())[0];
			Assert.AreEqual(operationLabel, (string?)row["Operation"]);
			Assert.AreEqual(suboperationLabel, (string?)row["Suboperation"]);
		}

		[TestMethod]
		[DataRow(0, false, "In progress")]
		[DataRow(1, false, "Failure")]
		[DataRow(1, true, "Success")]
		[DataRow(2, false, "Queued")]
		public async Task ResultShouldDistinguishRunningFailedAndSuccessfulEvents(int status, bool eventResult, string expected)
		{
			var entity = Row();
			entity["msdyn_status"] = new OptionSetValue(status);
			entity["msdyn_result"] = eventResult;
			entity["msdyn_errorcode"] = "0x80048033";
			SetupRows(entity);
			var result = await Executor().ExecuteAsync(new ListCommand { Format = ListCommand.OutputFormat.Json }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, "Listing failed history events should not fail the list command.");
			var row = JArray.Parse(output.ToString())[0];
			Assert.AreEqual(expected, (string?)row["Result"]);
			Assert.AreEqual("0x80048033", (string?)row["ErrorCode"]);
		}

		[TestMethod]
		[DataRow(null, null)]
		[DataRow("", null)]
		[DataRow("0", null)]
		[DataRow("0x00000000", null)]
		[DataRow("-2147188685", "-2147188685")]
		[DataRow("Some error", "Some error")]
		public async Task ErrorCodesShouldPreserveNonzeroServerStrings(string? code, string? expected)
		{
			var entity = Row();
			entity["msdyn_errorcode"] = code;
			SetupRows(entity);
			await Executor().ExecuteAsync(new ListCommand { Format = ListCommand.OutputFormat.Json }, CancellationToken.None);
			var row = JArray.Parse(output.ToString())[0];
			Assert.AreEqual(expected, (string?)row["ErrorCode"]);
		}

		[TestMethod]
		public async Task MissingFieldsShouldNotInventDatesOrSuccessAndFormattedLabelsShouldBePreserved()
		{
			var entity = new Entity("msdyn_solutionhistory") { ["msdyn_starttime"] = DateTime.MinValue };
			entity.FormattedValues["msdyn_operation"] = "Localized operation";
			entity.FormattedValues["msdyn_suboperation"] = "Localized suboperation";
			SetupRows(entity);
			await Executor().ExecuteAsync(new ListCommand { Format = ListCommand.OutputFormat.Json }, CancellationToken.None);
			var row = JArray.Parse(output.ToString())[0];
			Assert.AreEqual(JTokenType.Null, row["StartTime"]!.Type);
			Assert.AreEqual(JTokenType.Null, row["EndTime"]!.Type);
			Assert.AreEqual("Unknown", (string?)row["Result"]);
			Assert.AreEqual("Localized operation", (string?)row["Operation"]);
			Assert.AreEqual("Localized suboperation", (string?)row["Suboperation"]);
		}

		[TestMethod]
		[DataRow(ListCommand.OutputFormat.Table)]
		[DataRow(ListCommand.OutputFormat.CSV)]
		[DataRow(ListCommand.OutputFormat.Json)]
		public async Task EmptyPagesShouldHaveValidOutput(ListCommand.OutputFormat format)
		{
			SetupRows();
			var result = await Executor().ExecuteAsync(new ListCommand { Format = format }, CancellationToken.None);
			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			if (format == ListCommand.OutputFormat.Table)
			{
				Assert.AreEqual(0, result["Count"]);
				StringAssert.Contains(output.ToString(), "No solution history records");
			}
			else if (format == ListCommand.OutputFormat.Json)
				Assert.AreEqual(0, JArray.Parse(output.ToString()).Count);
			else
			{
				using var csv = new CsvReader(new StringReader(output.ToString()), CultureInfo.InvariantCulture);
				Assert.IsTrue(csv.Read());
				Assert.AreEqual(9, csv.Parser.Count);
				Assert.IsFalse(csv.Read());
			}
		}

		[TestMethod]
		public async Task DataverseFaultShouldReturnFailureWithoutPartialJson()
		{
			history.Setup(repository => repository.GetAsync(crm.Object, null, 0, 50, It.IsAny<CancellationToken>()))
				.ThrowsAsync(new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "Access denied"));
			var result = await Executor().ExecuteAsync(new ListCommand { Format = ListCommand.OutputFormat.Json }, CancellationToken.None);
			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "Access denied");
			Assert.AreEqual(string.Empty, output.ToString());
		}

		[TestMethod]
		public async Task CancellationShouldPropagateBeforeConnection()
		{
			using var cancellation = new CancellationTokenSource();
			cancellation.Cancel();
			await Assert.ThrowsAsync<OperationCanceledException>(() => Executor().ExecuteAsync(new ListCommand(), cancellation.Token));
			connections.Verify(c => c.GetCurrentConnectionAsync(), Times.Never);
			history.VerifyNoOtherCalls();
		}

		[TestMethod]
		public void HistoryExecutorShouldResolveFromCoreModule()
		{
			var builder = new ContainerBuilder();
			builder.RegisterModule(new IoCModule());
			builder.RegisterInstance(connections.Object).As<IOrganizationServiceRepository>();
			builder.RegisterInstance(output).As<IOutput>();
			builder.RegisterType<ListCommandExecutor>().As<ICommandExecutor<ListCommand>>();
			using var container = builder.Build();
			Assert.IsNotNull(container.Resolve<ISolutionHistoryRepository>());
			Assert.IsNotNull(container.Resolve<ICommandExecutor<ListCommand>>());
		}
	}
}
