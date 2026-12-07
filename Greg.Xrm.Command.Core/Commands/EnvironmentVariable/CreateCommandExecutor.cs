using System.ServiceModel;
using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public class CreateCommandExecutor(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		ISolutionRepository solutionRepository,
		IEnvironmentVariableRepository environmentVariableRepository)
		: EnvironmentVariableCommandExecutorBase(output, organizationServiceRepository, solutionRepository, environmentVariableRepository), ICommandExecutor<CreateCommand>
	{
		public async Task<CommandResult> ExecuteAsync(CreateCommand command, CancellationToken cancellationToken)
		{
			var context = await ResolveWritableSolutionAsync(command.SolutionName, cancellationToken);
			if (context.Failure != null) return context.Failure;

			try
			{
				var existing = await EnvironmentVariableRepository.GetDefinitionBySchemaNameAsync(context.Crm!, command.SchemaName!);
				if (existing != null) return CommandResult.Fail($"Environment variable '{command.SchemaName}' already exists.");

				var id = await EnvironmentVariableRepository.CreateDefinitionAsync(
					context.Crm!, command.SchemaName!, command.DisplayName!, command.Description,
					(int)command.Type, command.DefaultValue, command.IsRequired, cancellationToken);
				await AddDefinitionToSolutionAsync(context.Crm!, id, context.SolutionName!, context.SolutionId!.Value, cancellationToken);

				var result = CommandResult.Success();
				result["Id"] = id;
				result["SchemaName"] = command.SchemaName!;
				result["Solution"] = context.SolutionName!;
				return result;
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				return CommandResult.Fail($"Could not create environment variable '{command.SchemaName}': {ex.Message}", ex);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				return CommandResult.Fail($"Could not create environment variable '{command.SchemaName}': {ex.Message}", ex);
			}
		}
	}
}