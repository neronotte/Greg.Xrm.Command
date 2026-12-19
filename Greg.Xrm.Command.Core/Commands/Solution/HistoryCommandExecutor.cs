using System.Globalization;
using System.ServiceModel;
using CsvHelper;
using CsvHelper.Configuration;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;
using Newtonsoft.Json;

namespace Greg.Xrm.Command.Commands.Solution
{
	public class HistoryCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository connections,
		ISolutionHistoryRepository history) : ICommandExecutor<HistoryCommand>
	{
		private static readonly string[] Headers = ["Name", "Start time", "End time", "Version", "Publisher name", "Operation", "Suboperation", "Result", "Error code"];

		public async Task<CommandResult> ExecuteAsync(HistoryCommand command, CancellationToken cancellationToken)
		{
			try
			{
				cancellationToken.ThrowIfCancellationRequested();
				var table = command.Format == HistoryCommand.OutputFormat.Table;
				if (table) output.Write("Connecting to the current dataverse environment...");
				var crm = await connections.GetCurrentConnectionAsync();
				if (table) output.WriteLine("Done", ConsoleColor.Green);
				if (table) output.Write("Retrieving solution history...");
				var records = await history.GetAsync(crm, command.SolutionName, command.Skip, command.Take, cancellationToken);
				cancellationToken.ThrowIfCancellationRequested();
				var rows = records.Select(ToRow).ToArray();
				if (table) output.WriteLine("Done", ConsoleColor.Green);

				switch (command.Format)
				{
					case HistoryCommand.OutputFormat.Table:
						output.WriteLine();
						if (rows.Length == 0)
							output.WriteLine("No solution history records found for the requested filter and page.");
						else
							output.WriteTable(rows, () => Headers, TableRow, (_, row) => row.Result switch
							{
								"Success" => ConsoleColor.Green,
								"Failure" => ConsoleColor.Red,
								"In progress" or "Queued" => ConsoleColor.Yellow,
								_ => null,
							});
						var result = CommandResult.Success();
						result["Count"] = rows.Length;
						result["Skip"] = command.Skip;
						result["Take"] = command.Take;
						return result;
					case HistoryCommand.OutputFormat.CSV:
						output.WriteRawLine(ToCsv(rows));
						break;
					case HistoryCommand.OutputFormat.Json:
						output.WriteRawLine(JsonConvert.SerializeObject(rows, Formatting.Indented));
						break;
					default:
						throw new ArgumentOutOfRangeException(nameof(command), "Unsupported solution history output format.");
				}
				return CommandResult.Success();
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
			catch (FaultException<OrganizationServiceFault> ex) { return CommandResult.Fail(ex.Message, ex); }
			catch (TimeoutException ex) { return CommandResult.Fail(ex.Message, ex); }
		}

		private sealed record HistoryRow(string? Name, DateTimeOffset? StartTime, DateTimeOffset? EndTime, string? Version,
			string? PublisherName, string Operation, string Suboperation, string Result, string? ErrorCode);

		private static HistoryRow ToRow(SolutionHistory item) => new(
			item.solutionname, LocalTime(item.starttime), LocalTime(item.endtime), item.solutionversion, item.publishername,
			item.OperationLabel ?? (item.operation?.Value switch
			{
				0 => "Import",
				1 => "Uninstall",
				2 => "Export",
				3 => "Publish",
				4 => "PublishAll",
				5 => "LanguageProvision",
				6 => "ImportTranslation",
				7 => "RibbonMetadataGeneration",
				8 => "WorkflowSetState",
				9 => "None",
				10 => "ExportLite",
				11 => "UpdatingMissingPackages",
				null => "Unknown",
				var value => $"Unknown ({value})",
			}),
			item.SuboperationLabel ?? (item.suboperation?.Value switch
			{
				0 => "None",
				1 => "New",
				2 => "Upgrade",
				3 => "Update",
				4 => "Delete",
				5 => "InlineUpgrade",
				6 => "WaitingForMissingPackages",
				7 => "InstalledMissingPackages",
				8 => "FailedInstallingMissingPackages",
				null => "Unknown",
				var value => $"Unknown ({value})",
			}),
			item.status?.Value switch
			{
				0 => "In progress",
				2 => "Queued",
				_ => item.result switch { false => "Failure", true => "Success", null => "Unknown" },
			},
			string.IsNullOrWhiteSpace(item.errorcode) || item.errorcode is "0" or "0x00000000" ? null : item.errorcode);

		private static DateTimeOffset? LocalTime(DateTime? date)
		{
			if (date == null || date == DateTime.MinValue) return null;
			var utc = date.Value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(date.Value, DateTimeKind.Utc) : date.Value.ToUniversalTime();
			return new DateTimeOffset(utc).ToLocalTime();
		}

		private static string[] TableRow(HistoryRow row) =>
		[
			row.Name ?? string.Empty,
			row.StartTime?.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture) ?? string.Empty,
			row.EndTime?.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture) ?? string.Empty,
			row.Version ?? string.Empty,
			row.PublisherName ?? string.Empty,
			row.Operation,
			row.Suboperation,
			row.Result,
			row.ErrorCode ?? "-",
		];

		private static string ToCsv(IReadOnlyList<HistoryRow> rows)
		{
			using var writer = new StringWriter(CultureInfo.InvariantCulture);
			using (var csv = new CsvWriter(writer, new CsvConfiguration(CultureInfo.InvariantCulture) { InjectionOptions = InjectionOptions.Escape }))
			{
				foreach (var header in Headers) csv.WriteField(header);
				csv.NextRecord();
				foreach (var row in rows)
				{
					var fields = TableRow(row);
					fields[^1] = row.ErrorCode ?? string.Empty;
					foreach (var field in fields) csv.WriteField(field);
					csv.NextRecord();
				}
			}
			return writer.ToString().TrimEnd('\r', '\n');
		}
	}
}
