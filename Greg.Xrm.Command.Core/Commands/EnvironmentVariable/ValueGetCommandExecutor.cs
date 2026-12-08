using System.ServiceModel;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public class ValueGetCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		ISolutionRepository solutionRepository,
		IEnvironmentVariableRepository environmentVariableRepository)
		: EnvironmentVariableCommandExecutorBase(output, organizationServiceRepository, solutionRepository, environmentVariableRepository), ICommandExecutor<ValueGetCommand>
	{
		public async Task<CommandResult> ExecuteAsync(ValueGetCommand command, CancellationToken cancellationToken)
		{
			var crm = await OrganizationServiceRepository.GetCurrentConnectionAsync();
			try
			{
				var definition = await EnvironmentVariableRepository.GetDefinitionBySchemaNameAsync(crm, command.SchemaName!);
				if (definition == null) return CommandResult.Fail($"Environment variable '{command.SchemaName}' was not found.");

				var values = await EnvironmentVariableRepository.GetValuesAsync(crm, definition.Id, cancellationToken);
				if (values.Count > 1)
					return CommandResult.Fail($"Environment variable '{definition.schemaname}' has multiple current values. Run 'envvar value clear' before reading it.");

				var value = values.SingleOrDefault();
				Output.WriteLine($"Current value: {value?.value ?? "(not set)"}");
				Output.WriteLine($"Default value: {definition.defaultvalue ?? "(not set)"}");

				var result = CommandResult.Success();
				result["CurrentValue"] = value?.value ?? string.Empty;
				result["DefaultValue"] = definition.defaultvalue ?? string.Empty;
				result["HasCurrentValue"] = value != null;
				return result;
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				return CommandResult.Fail($"Could not retrieve value for '{command.SchemaName}': {ex.Message}", ex);
			}
		}
	}
}