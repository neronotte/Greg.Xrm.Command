using System.ServiceModel;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public class UpdateCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		ISolutionRepository solutionRepository,
		IEnvironmentVariableRepository environmentVariableRepository)
		: EnvironmentVariableCommandExecutorBase(output, organizationServiceRepository, solutionRepository, environmentVariableRepository), ICommandExecutor<UpdateCommand>
	{
		public async Task<CommandResult> ExecuteAsync(UpdateCommand command, CancellationToken cancellationToken)
		{
			var context = await ResolveWritableSolutionAsync(command.SolutionName, cancellationToken);
			if (context.Failure != null) return context.Failure;

			try
			{
				var definition = await EnvironmentVariableRepository.GetDefinitionBySchemaNameAsync(context.Crm!, command.SchemaName!);
				if (definition == null) return CommandResult.Fail($"Environment variable '{command.SchemaName}' was not found.");

				await EnvironmentVariableRepository.UpdateDefinitionAsync(
					context.Crm!, definition.Id, command.DisplayName, command.Description, command.DefaultValue, null, cancellationToken);
				await AddDefinitionToSolutionAsync(context.Crm!, definition.Id, context.SolutionName!, context.SolutionId!.Value, cancellationToken);

				var result = CommandResult.Success();
				result["SchemaName"] = definition.schemaname;
				result["Solution"] = context.SolutionName!;
				return result;
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				return CommandResult.Fail($"Could not update environment variable '{command.SchemaName}': {ex.Message}", ex);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				return CommandResult.Fail($"Could not update environment variable '{command.SchemaName}': {ex.Message}", ex);
			}
		}
	}
}