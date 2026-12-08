using Greg.Xrm.Command.Model;
using System.ServiceModel;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class GetCommandExecutorTest : EnvironmentVariableCommandExecutorTestBase
	{
		[TestMethod]
		public async Task ExecuteAsync_ReturnsDefinitionAndCurrentValue()
		{
			var definition = CreateDefinition(defaultValue: "default");
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetValuesAsync(OrganizationServiceMock.Object, definition.Id, It.IsAny<CancellationToken>()))
				.ReturnsAsync(new[] { CreateValue(definition.Id, "current") });

			var executor = new GetCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new GetCommand { SchemaName = definition.schemaname }, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(definition.Id, result["Id"]);
			StringAssert.Contains(Output.ToString(), "current");
		}

		[TestMethod]
		public async Task ExecuteAsync_FailsWhenMultipleCurrentValuesExist()
		{
			var definition = CreateDefinition();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, definition.schemaname))
				.ReturnsAsync(definition);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetValuesAsync(OrganizationServiceMock.Object, definition.Id, It.IsAny<CancellationToken>()))
				.ReturnsAsync(new[] { CreateValue(definition.Id, "first"), CreateValue(definition.Id, "second") });

			var executor = new GetCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new GetCommand { SchemaName = definition.schemaname }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "multiple current values");
		}

		[TestMethod]
		public async Task ExecuteAsync_ReturnsFailureWhenDefinitionIsMissing()
		{
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "missing"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);

			var executor = new GetCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new GetCommand { SchemaName = "missing" }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
		}

		[TestMethod]
		public async Task ExecuteAsync_MapsDataverseFaultToCommandFailure()
		{
			var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault { Message = "Read failed" }, new FaultReason("Read failed"));
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "ava_Variable"))
				.ThrowsAsync(fault);

			var executor = new GetCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new GetCommand { SchemaName = "ava_Variable" }, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "Read failed");
		}
	}
}