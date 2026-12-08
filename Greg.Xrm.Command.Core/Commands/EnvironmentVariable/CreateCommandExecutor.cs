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

			Guid? createdDefinitionId = null;
			try
			{
				var existing = await EnvironmentVariableRepository.GetDefinitionBySchemaNameAsync(context.Crm!, command.SchemaName!);
				if (existing != null)
				{
					if (!MatchesRequestedDefinition(existing, command))
						return CommandResult.Fail($"Environment variable '{command.SchemaName}' already exists with different metadata.");

					await AddDefinitionToSolutionAsync(context.Crm!, existing.Id, context.SolutionName!, context.SolutionId!.Value, cancellationToken);
					return CreateSuccessResult(existing.Id, command.SchemaName!, context.SolutionName!, recoveredExistingDefinition: true);
				}

				createdDefinitionId = await EnvironmentVariableRepository.CreateDefinitionAsync(
					context.Crm!, command.SchemaName!, command.DisplayName!, command.Description,
					(int)command.Type, command.DefaultValue, command.IsRequired, cancellationToken);
				await AddDefinitionToSolutionAsync(context.Crm!, createdDefinitionId.Value, context.SolutionName!, context.SolutionId!.Value, cancellationToken);

				return CreateSuccessResult(createdDefinitionId.Value, command.SchemaName!, context.SolutionName!, recoveredExistingDefinition: false);
			}
			catch (FaultException<OrganizationServiceFault> ex)
			{
				return await FailAndRollbackAsync(context.Crm!, command.SchemaName!, createdDefinitionId, ex);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				return await FailAndRollbackAsync(context.Crm!, command.SchemaName!, createdDefinitionId, ex);
			}
		}

		private static bool MatchesRequestedDefinition(EnvironmentVariableDefinition existing, CreateCommand command)
		{
			return string.Equals(existing.schemaname, command.SchemaName, StringComparison.OrdinalIgnoreCase)
				&& string.Equals(existing.displayname, command.DisplayName, StringComparison.Ordinal)
				&& string.Equals(existing.description, command.Description, StringComparison.Ordinal)
				&& string.Equals(existing.defaultvalue, command.DefaultValue, StringComparison.Ordinal)
				&& existing.type?.Value == (int)command.Type
				&& existing.isrequired == command.IsRequired;
		}

		private async Task<CommandResult> FailAndRollbackAsync(
			Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2 crm,
			string schemaName,
			Guid? createdDefinitionId,
			Exception operationException)
		{
			var message = $"Could not create environment variable '{schemaName}': {operationException.Message}";
			if (!createdDefinitionId.HasValue)
				return CommandResult.Fail(message, operationException);

			try
			{
				await EnvironmentVariableRepository.DeleteDefinitionAsync(crm, createdDefinitionId.Value, CancellationToken.None);
				return CommandResult.Fail($"{message} The newly created definition was rolled back.", operationException);
			}
			catch (Exception rollbackException)
			{
				var combinedException = new AggregateException(operationException, rollbackException);
				return CommandResult.Fail(
					$"{message} Rollback also failed: {rollbackException.Message}. Definition ID {createdDefinitionId.Value} remains in Dataverse and can be recovered by retrying the same create command.",
					combinedException);
			}
		}

		private static CommandResult CreateSuccessResult(Guid definitionId, string schemaName, string solutionName, bool recoveredExistingDefinition)
		{
			var result = CommandResult.Success();
			result["Id"] = definitionId;
			result["SchemaName"] = schemaName;
			result["Solution"] = solutionName;
			if (recoveredExistingDefinition)
				result["Recovered"] = true;
			return result;
		}
	}
}