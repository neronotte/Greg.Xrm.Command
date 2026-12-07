using Greg.Xrm.Command.Model;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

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
	}
}