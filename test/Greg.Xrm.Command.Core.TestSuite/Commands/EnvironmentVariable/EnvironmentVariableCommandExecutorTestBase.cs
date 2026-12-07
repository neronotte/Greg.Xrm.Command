using Greg.Xrm.Command.Model;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public abstract class EnvironmentVariableCommandExecutorTestBase : CommandExecutorTestBase
	{
		protected Mock<IEnvironmentVariableRepository> EnvironmentVariableRepositoryMock { get; } = new();
		protected Mock<ISolutionRepository> SolutionRepositoryMock { get; } = new();

		protected Guid SetupSolution(string uniqueName = "TestSolution", bool isManaged = false)
		{
			var solutionId = Guid.NewGuid();
			var solution = new TestSolution(new Entity("solution")
			{
				Id = solutionId,
				["uniquename"] = uniqueName,
				["ismanaged"] = isManaged
			});
			SolutionRepositoryMock
				.Setup(repository => repository.GetByUniqueNameAsync(It.IsAny<IOrganizationServiceAsync2>(), uniqueName))
				.ReturnsAsync(solution);
			return solutionId;
		}

		protected static EnvironmentVariableDefinition CreateDefinition(
			string schemaName = "ava_TestVariable",
			string displayName = "Test variable",
			int type = 100000000,
			string? defaultValue = null,
			bool isRequired = false)
		{
			var entity = new Entity(EnvironmentVariableDefinition.LogicalName)
			{
				Id = Guid.NewGuid(),
				["schemaname"] = schemaName,
				["displayname"] = displayName,
				["type"] = new OptionSetValue(type),
				["isrequired"] = isRequired
			};
			if (defaultValue != null) entity["defaultvalue"] = defaultValue;
			return new EnvironmentVariableDefinition(entity);
		}

		protected static EnvironmentVariableValue CreateValue(Guid definitionId, string value)
		{
			return new EnvironmentVariableValue(new Entity(EnvironmentVariableValue.LogicalName)
			{
				Id = Guid.NewGuid(),
				["value"] = value,
				["environmentvariabledefinitionid"] = new EntityReference(EnvironmentVariableDefinition.LogicalName, definitionId)
			});
		}

		private sealed class TestSolution(Entity entity) : Greg.Xrm.Command.Model.Solution(entity)
		{
		}
	}
}