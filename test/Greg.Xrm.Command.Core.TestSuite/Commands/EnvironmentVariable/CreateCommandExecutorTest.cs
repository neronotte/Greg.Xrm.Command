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
			SetupSolution();
			OrganizationServiceRepositoryMock.Setup(repository => repository.GetCurrentDefaultSolutionAsync()).ReturnsAsync("TestSolution");
			var definitionId = Guid.NewGuid();
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.GetDefinitionBySchemaNameAsync(OrganizationServiceMock.Object, "ava_Variable"))
				.ReturnsAsync((EnvironmentVariableDefinition?)null);
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.CreateDefinitionAsync(OrganizationServiceMock.Object, "ava_Variable", "Variable", null, 100000003, "{}", false, "TestSolution", It.IsAny<CancellationToken>()))
				.ReturnsAsync(definitionId);

			var executor = new CreateCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new CreateCommand
			{
				SchemaName = "ava_Variable",
				DisplayName = "Variable",
				Type = EnvironmentVariableType.Json,
				DefaultValue = "{}"
			}, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(definitionId, result["Id"]);
			Assert.AreEqual("TestSolution", result["Solution"]);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.CreateDefinitionAsync(
				OrganizationServiceMock.Object, "ava_Variable", "Variable", null, 100000003, "{}", false, "TestSolution", It.IsAny<CancellationToken>()), Times.Once);
			OrganizationServiceMock.Verify(service => service.ExecuteAsync(It.IsAny<AddSolutionComponentRequest>(), It.IsAny<CancellationToken>()), Times.Never);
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
			EnvironmentVariableRepositoryMock.Verify(repository => repository.CreateDefinitionAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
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
			EnvironmentVariableRepositoryMock
				.Setup(repository => repository.UpdateDefinitionAsync(OrganizationServiceMock.Object, existing.Id, existing.displayname, existing.description, existing.defaultvalue, existing.isrequired, "TestSolution", It.IsAny<CancellationToken>()))
				.Returns(Task.CompletedTask);

			var executor = new CreateCommandExecutor(Output, OrganizationServiceRepositoryMock.Object, SolutionRepositoryMock.Object, EnvironmentVariableRepositoryMock.Object);
			var result = await executor.ExecuteAsync(new CreateCommand
			{
				SchemaName = existing.schemaname,
				DisplayName = existing.displayname,
				Type = EnvironmentVariableType.String
			}, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			Assert.AreEqual(existing.Id, result["Id"]);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.CreateDefinitionAsync(It.IsAny<Microsoft.PowerPlatform.Dataverse.Client.IOrganizationServiceAsync2>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<bool>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
			EnvironmentVariableRepositoryMock.Verify(repository => repository.UpdateDefinitionAsync(OrganizationServiceMock.Object, existing.Id, existing.displayname, existing.description, existing.defaultvalue, existing.isrequired, "TestSolution", It.IsAny<CancellationToken>()), Times.Once);
		}
	}
}