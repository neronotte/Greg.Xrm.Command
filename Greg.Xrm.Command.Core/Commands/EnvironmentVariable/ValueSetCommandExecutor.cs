using System.ServiceModel;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public class ValueSetCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		ISolutionRepository solutionRepository,
		IEnvironmentVariableRepository environmentVariableRepository)
		: EnvironmentVariableCommandExecutorBase(output, organizationServiceRepository, solutionRepository, environmentVariableRepository), ICommandExecutor<ValueSetCommand>
	{
		public async Task<CommandResult> ExecuteAsync(ValueSetCommand command, CancellationToken cancellationToken)
		{
			var crm = await OrganizationServiceRepository.GetCurrentConnectionAsync();
			try
			{
				var definition = await EnvironmentVariableRepository.GetDefinitionBySchemaNameAsync(crm, command.SchemaName!);
				if (definition == null) return CommandResult.Fail($"Environment variable '{command.SchemaName}' was not found.");

				var valueId = await EnvironmentVariableRepository.SetValueAsync(crm, definition.Id, definition.schemaname, command.Value!, cancellationToken);
				var result = CommandResult.Success();
				result["Id"] = valueId;
				result["SchemaName"] = definition.schemaname;
				return result;
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				return CommandResult.Fail($"Could not set value for '{command.SchemaName}': {ex.Message}", ex);
			}
		}
	}
}