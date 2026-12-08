using Greg.Xrm.Command.Model;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System.ServiceModel;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class CreateCommandExecutorTest : EnvironmentVariableCommandExecutorTestBase
	{
		[TestMethod]
		public async Task ExecuteAsync_CreatesDefinitionAndAddsItToUnmanagedSolution()
		{
			var solutionId = SetupSolution();
			OrganizationServiceRepositoryMock.Setup(repository => repository.GetCurrentDefaultSolutionAsync()).ReturnsAsync("TestSolution");
			var definitionId = Guid.NewGuid();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "ava_Variable"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.CreateDefinitionAsync(OrganizationServiceMock.Object, "ava_Variable", "Variable", null, 100000003, "{}", false, It.IsAny<CancellationToken>()))
				.ReturnsAsync(definitionId);
			OrganizationServiceMock
				.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());
			OrganizationServiceMock
				.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new OrganizationResponse());

			var executor = new CreateCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new CreateCommand
			{
				SchemaName = "ava_Variable",
				DisplayName = "Variable",
				Type = EnvironmentVariableType.Json,
				DefaultValue = "{}"
			}, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(solutionId, SolutionRepositoryMock.Object.GetByUniqueNameAsync(OrganizationServiceMock.Object, "TestSolution").Result!.Id);
			OrganizationServiceMock.Verify(service => service.ExecuteAsync(It.Is<AddSolutionComponentRequest>(request =>
				request.ComponentId == definitionId && request.ComponentType == 380 && request.SolutionUniqueName == "TestSolution"), It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		public async Task ExecuteAsync_DoesNotCreateDefinitionInManagedSolution()
		{
			SetupSolution(isManaged: true);
			OrganizationServiceRepositoryMock.Setup(repository => repository.GetCurrentDefaultSolutionAsync()).ReturnsAsync("TestSolution");
			var executor = new CreateCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);

			var result = await executor.ExecuteAsync(new CreateCommand
			{
				SchemaName = "ava_Variable",
				DisplayName = "Variable",
				Type = EnvironmentVariableType.String
			}, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.CreateDefinitionAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
		}

		[TestMethod]
		public async Task ExecuteAsync_RecoversMatchingExistingDefinitionByAddingItToSolution()
		{
			SetupSolution();
			OrganizationServiceRepositoryMock.Setup(repository => repository.GetCurrentDefaultSolutionAsync()).ReturnsAsync("TestSolution");
			var existing = CreateDefinition("ava_Variable", "Variable", (int)EnvironmentVariableType.String);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, existing.schemaname))
				.ReturnsAsync(existing);
			OrganizationServiceMock
				.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());
			OrganizationServiceMock
				.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new OrganizationResponse());

			var executor = new CreateCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new CreateCommand
			{
				SchemaName = existing.schemaname,
				DisplayName = existing.displayname,
				Type = EnvironmentVariableType.String
			}, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(existing.Id, result["Id"]);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.CreateDefinitionAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
			OrganizationServiceMock.Verify(service => service.ExecuteAsync(It.Is<AddSolutionComponentRequest>(request => request.ComponentId == existing.Id && request.ComponentType == 380), It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		public async Task ExecuteAsync_RollsBackCreatedDefinitionWhenAddingItToSolutionFails()
		{
			SetupSolution();
			OrganizationServiceRepositoryMock.Setup(repository => repository.GetCurrentDefaultSolutionAsync()).ReturnsAsync("TestSolution");
			var definitionId = Guid.NewGuid();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "ava_Variable"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.CreateDefinitionAsync(OrganizationServiceMock.Object, "ava_Variable", "Variable", null, (int)EnvironmentVariableType.String, null, false, It.IsAny<CancellationToken>()))
				.ReturnsAsync(definitionId);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.DeleteDefinitionAsync(OrganizationServiceMock.Object, definitionId, It.IsAny<CancellationToken>()))
				.Returns(Task.CompletedTask);
			OrganizationServiceMock
				.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());
			var addException = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault { Message = "Add component failed" }, new FaultReason("Add component failed"));
			OrganizationServiceMock
				.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.ThrowsAsync(addException);

			var executor = new CreateCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new CreateCommand
			{
				SchemaName = "ava_Variable",
				DisplayName = "Variable",
				Type = EnvironmentVariableType.String
			}, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "Add component failed");
			EnvironmentVariableRepositoryMock.Verify(repository => repository.DeleteDefinitionAsync(OrganizationServiceMock.Object, definitionId, It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		public async Task ExecuteAsync_ReportsDefinitionIdWhenRollbackAlsoFails()
		{
			SetupSolution();
			OrganizationServiceRepositoryMock.Setup(repository => repository.GetCurrentDefaultSolutionAsync()).ReturnsAsync("TestSolution");
			var definitionId = Guid.NewGuid();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "ava_Variable"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.CreateDefinitionAsync(OrganizationServiceMock.Object, "ava_Variable", "Variable", null, (int)EnvironmentVariableType.String, null, false, It.IsAny<CancellationToken>()))
				.ReturnsAsync(definitionId);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.DeleteDefinitionAsync(OrganizationServiceMock.Object, definitionId, It.IsAny<CancellationToken>()))
				.ThrowsAsync(new InvalidOperationException("Rollback failed"));
			OrganizationServiceMock
				.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());
			var addException = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault { Message = "Add component failed" }, new FaultReason("Add component failed"));
			OrganizationServiceMock
				.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.ThrowsAsync(addException);

			var executor = new CreateCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new CreateCommand
			{
				SchemaName = "ava_Variable",
				DisplayName = "Variable",
				Type = EnvironmentVariableType.String
			}, CancellationToken.None);

			Assert.IsFalse(result.IsSuccess);
			StringAssert.Contains(result.ErrorMessage, "Rollback also failed");
			StringAssert.Contains(result.ErrorMessage, definitionId.ToString());
		}
	}
}