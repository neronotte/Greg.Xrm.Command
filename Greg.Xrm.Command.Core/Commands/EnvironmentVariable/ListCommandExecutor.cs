using System.ServiceModel;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public class ListCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		ISolutionRepository solutionRepository,
		IEnvironmentVariableRepository environmentVariableRepository)
		: EnvironmentVariableCommandExecutorBase(output, organizationServiceRepository, solutionRepository, environmentVariableRepository), ICommandExecutor<ListCommand>
	{
		public async Task<CommandResult> ExecuteAsync(ListCommand command, CancellationToken cancellationToken)
		{
			var crm = await OrganizationServiceRepository.GetCurrentConnectionAsync();
			Guid? solutionId = null;
			if (!string.IsNullOrWhiteSpace(command.SolutionName))
			{
				var solution = await SolutionRepository.GetByUniqueNameAsync(crm, command.SolutionName);
				if (solution == null) return CommandResult.Fail($"Solution '{command.SolutionName}' was not found.");
				solutionId = solution.Id;
			}

			try
			{
				var definitions = await EnvironmentVariableRepository.GetDefinitionsAsync(crm, solutionId);
				if (definitions.Count == 0)
				{
					Output.WriteLine("No environment variables found.", ConsoleColor.Yellow);
					var emptyResult = CommandResult.Success();
					emptyResult["Count"] = 0;
					return emptyResult;
				}

				Output.WriteTable(
					definitions,
					rowHeaders: () => ["Schema Name", "Display Name", "Type", "Default Value", "Required"],
					rowData: item => [item.schemaname, item.displayname, item.FormattedType ?? item.type?.Value.ToString() ?? string.Empty, item.defaultvalue ?? string.Empty, item.isrequired.ToString()]);

				var result = CommandResult.Success();
				result["Count"] = definitions.Count;
				return result;
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				return CommandResult.Fail($"Could not list environment variables: {ex.Message}", ex);
			}
		}
	}
}