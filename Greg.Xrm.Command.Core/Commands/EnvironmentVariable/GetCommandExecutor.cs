using System.ServiceModel;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public class GetCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		ISolutionRepository solutionRepository,
		IEnvironmentVariableRepository environmentVariableRepository)
		: EnvironmentVariableCommandExecutorBase(output, organizationServiceRepository, solutionRepository, environmentVariableRepository), ICommandExecutor<GetCommand>
	{
		public async Task<CommandResult> ExecuteAsync(GetCommand command, CancellationToken cancellationToken)
		{
			var crm = await OrganizationServiceRepository.GetCurrentConnectionAsync();
			try
			{
				var definition = await EnvironmentVariableRepository.GetDefinitionBySchemaNameAsync(crm, command.SchemaName!);
				if (definition == null) return CommandResult.Fail($"Environment variable '{command.SchemaName}' was not found.");

				var currentValues = await EnvironmentVariableRepository.GetValuesAsync(crm, definition.Id, cancellationToken);
				if (currentValues.Count > 1)
					return CommandResult.Fail($"Environment variable '{definition.schemaname}' has multiple current values. Run 'envvar value clear' before reading it.");

				var currentValue = currentValues.SingleOrDefault();
				Output.WriteTable(
					new[] { definition },
					rowHeaders: () => ["Schema Name", "Display Name", "Type", "Default Value", "Current Value", "Required"],
					rowData: item => [item.schemaname, item.displayname, item.FormattedType ?? item.type?.Value.ToString() ?? string.Empty, item.defaultvalue ?? string.Empty, currentValue?.value ?? string.Empty, item.isrequired.ToString()]);

				var result = CommandResult.Success();
				result["SchemaName"] = definition.schemaname;
				result["Id"] = definition.Id;
				return result;
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				return CommandResult.Fail($"Could not retrieve environment variable '{command.SchemaName}': {ex.Message}", ex);
			}
		}
	}
}