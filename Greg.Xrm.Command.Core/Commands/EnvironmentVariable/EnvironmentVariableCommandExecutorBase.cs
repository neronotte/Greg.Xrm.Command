using Greg.Xrm.Command.Model;
using Greg.Xrm.Command.Services.Connection;
using Greg.Xrm.Command.Services.Output;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public abstract class EnvironmentVariableCommandExecutorBase(
		IOutput output,
		IOrganizationServiceRepository organizationServiceRepository,
		ISolutionRepository solutionRepository,
		IEnvironmentVariableRepository environmentVariableRepository)
	{
		protected IOutput Output { get; } = output;
		protected IOrganizationServiceRepository OrganizationServiceRepository { get; } = organizationServiceRepository;
		protected ISolutionRepository SolutionRepository { get; } = solutionRepository;
		protected IEnvironmentVariableRepository EnvironmentVariableRepository { get; } = environmentVariableRepository;

		protected async Task<(IOrganizationServiceAsync2? Crm, string? SolutionName, Guid? SolutionId, CommandResult? Failure)> ResolveWritableSolutionAsync(
			string? requestedSolutionName,
			CancellationToken cancellationToken)
		{
			Output.Write("Connecting to the current Dataverse environment...");
			var crm = await OrganizationServiceRepository.GetCurrentConnectionAsync();
			Output.WriteLine("Done", ConsoleColor.Green);

			var solutionName = requestedSolutionName;
			if (string.IsNullOrWhiteSpace(solutionName))
			{
				solutionName = await OrganizationServiceRepository.GetCurrentDefaultSolutionAsync();
			}

			if (string.IsNullOrWhiteSpace(solutionName))
			{
				return (null, null, null, CommandResult.Fail("No solution specified and no default solution found."));
			}

			Greg.Xrm.Command.Model.Solution? solution;
			try
			{
				solution = await SolutionRepository.GetByUniqueNameAsync(crm, solutionName);
				if (solution == null)
				{
					return (null, null, null, CommandResult.Fail($"Solution '{solutionName}' was not found."));
				}

				if (solution.ismanaged)
				{
					return (null, null, null, CommandResult.Fail($"Solution '{solutionName}' is managed. Cannot add components to a managed solution."));
				}
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				return (null, null, null, CommandResult.Fail($"Could not retrieve solution '{solutionName}': {ex.Message}", ex));
			}

			return (crm, solutionName, solution.Id, null);
		}

		protected async Task AddDefinitionToSolutionAsync(
			IOrganizationServiceAsync2 crm,
			Guid definitionId,
			string solutionName,
			Guid solutionId,
			CancellationToken cancellationToken)
		{
			var query = new QueryExpression("solutioncomponent")
			{
				ColumnSet = new ColumnSet("solutioncomponentid"),
				NoLock = true,
				TopCount = 1
			};
			query.Criteria.AddCondition("solutionid", ConditionOperator.Equal, solutionId);
			query.Criteria.AddCondition("objectid", ConditionOperator.Equal, definitionId);
			query.Criteria.AddCondition("componenttype", ConditionOperator.Equal, EnvironmentVariableDefinition.ComponentType);

			var components = await crm.RetrieveMultipleAsync(query, cancellationToken);
			if (components.Entities.Count > 0) return;

			await crm.ExecuteAsync(new AddSolutionComponentRequest
			{
				ComponentId = definitionId,
				ComponentType = EnvironmentVariableDefinition.ComponentType,
				SolutionUniqueName = solutionName
			}, cancellationToken);
		}
	}
}