using System.ServiceModel;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public class ValueClearCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		ISolutionRepository solutionRepository,
		IEnvironmentVariableRepository environmentVariableRepository)
		: EnvironmentVariableCommandExecutorBase(output, organizationServiceRepository, solutionRepository, environmentVariableRepository), ICommandExecutor<ValueClearCommand>
	{
		public async Task<CommandResult> ExecuteAsync(ValueClearCommand command, CancellationToken cancellationToken)
		{
			var crm = await OrganizationServiceRepository.GetCurrentConnectionAsync();
			try
			{
				var definition = await EnvironmentVariableRepository.GetDefinitionBySchemaNameAsync(crm, command.SchemaName!);
				if (definition == null) return CommandResult.Fail($"Environment variable '{command.SchemaName}' was not found.");

				var removed = await EnvironmentVariableRepository.ClearValueAsync(crm, definition.Id, cancellationToken);
				var result = CommandResult.Success();
				result["SchemaName"] = definition.schemaname;
				result["Removed"] = removed;
				return result;
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				return CommandResult.Fail($"Could not clear value for '{command.SchemaName}': {ex.Message}", ex);
			}
		}
	}
}