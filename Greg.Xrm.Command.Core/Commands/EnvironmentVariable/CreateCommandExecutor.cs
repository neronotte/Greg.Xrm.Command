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
				if (existing != null)
				{
					if (!MatchesRequestedDefinition(existing, command))
						return CommandResult.Fail($"Environment variable '{command.SchemaName}' already exists with different metadata.");

					await EnvironmentVariableRepository.UpdateDefinitionAsync(
						context.Crm!, existing.Id, existing.displayname, existing.description, existing.defaultvalue,
						existing.isrequired, context.SolutionName!, cancellationToken);
					return CreateSuccessResult(existing.Id, command.SchemaName!, context.SolutionName!, recoveredExistingDefinition: true);
				}

				var definitionId = await EnvironmentVariableRepository.CreateDefinitionAsync(
					context.Crm!, command.SchemaName!, command.DisplayName!, command.Description,
					(int)command.Type, command.DefaultValue, command.IsRequired, context.SolutionName!, cancellationToken);

				return CreateSuccessResult(definitionId, command.SchemaName!, context.SolutionName!, recoveredExistingDefinition: false);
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

		private static bool MatchesRequestedDefinition(EnvironmentVariableDefinition existing, CreateCommand command)
		{
			return string.Equals(existing.schemaname, command.SchemaName, StringComparison.OrdinalIgnoreCase)
				&& string.Equals(existing.displayname, command.DisplayName, StringComparison.Ordinal)
				&& string.Equals(existing.description, command.Description, StringComparison.Ordinal)
				&& string.Equals(existing.defaultvalue, command.DefaultValue, StringComparison.Ordinal)
				&& existing.type?.Value == (int)command.Type
				&& existing.isrequired == command.IsRequired;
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