using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Greg.Xrm.Command.Model;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;

namespace Greg.Xrm.Command.Commands.Solution
{
	[TestClass]
	public class ComponentShellTest : CommandExecutorTestBase
	{
		private readonly Mock<ISolutionRepository> solutionRepositoryMock = new();
		private readonly Guid tableId = Guid.NewGuid();

		public ComponentShellTest()
		{
			var entity = new Entity("solution") { ["ismanaged"] = false };
			var solution = (Greg.Xrm.Command.Model.Solution)Activator.CreateInstance(typeof(Greg.Xrm.Command.Model.Solution), BindingFlags.NonPublic | BindingFlags.Instance, null, [entity], null)!;
			this.solutionRepositoryMock.Setup(repository => repository.GetByUniqueNameAsync(It.IsAny<IOrganizationServiceAsync2>(), "test_solution"))
				.ReturnsAsync(solution);
			var metadata = new EntityMetadataCollection { new EntityMetadata { MetadataId = this.tableId } };
			var response = new RetrieveMetadataChangesResponse();
			response.Results["EntityMetadata"] = metadata;
			this.OrganizationServiceMock.Setup(service => service.ExecuteAsync(It.IsAny<RetrieveMetadataChangesRequest>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(response);
			this.OrganizationServiceMock.Setup(service => service.ExecuteAsync(It.IsAny<AddSolutionComponentRequest>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new AddSolutionComponentResponse());
		}

		[TestMethod]
		public void AddCommand_ShouldParseShellOption()
		{
			var command = Utility.TestParseCommand<ComponentAddCommand>(
				"solution", "component", "add", "--componentType", "Entity", "--componentId", Guid.NewGuid().ToString(), "--shell");

			Assert.IsTrue(command.Shell);
		}

		[TestMethod]
		public void AddTableCommand_ShouldParseShellOption()
		{
			var command = Utility.TestParseCommand<ComponentAddTableCommand>(
				"solution", "component", "addTable", "--table", "account", "--shell");

			Assert.IsTrue(command.Shell);
		}

		[TestMethod]
		[DataRow(false, false)]
		[DataRow(false, true)]
		[DataRow(true, false)]
		public async Task AddCommand_ShouldSendExpectedTableMode(bool shell, bool includeSubcomponents)
		{
			var command = new ComponentAddCommand { ComponentType = ComponentType.Entity, ComponentId = this.tableId, SolutionUniqueName = "test_solution", Shell = shell, IncludeSubcomponents = includeSubcomponents };
			var executor = new ComponentAddCommandExecutor(this.Output, this.OrganizationServiceRepositoryMock.Object, this.solutionRepositoryMock.Object);
			var result = await executor.ExecuteAsync(command, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			this.OrganizationServiceMock.Verify(service => service.ExecuteAsync(It.Is<AddSolutionComponentRequest>(request =>
				request.ComponentId == this.tableId && request.ComponentType == (int)ComponentType.Entity &&
				request.DoNotIncludeSubcomponents == !includeSubcomponents && !request.AddRequiredComponents &&
				(shell ? request.IncludedComponentSettingsValues.Length == 0 : !request.Parameters.Contains("IncludedComponentSettingsValues"))), It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		[DataRow(false, false)]
		[DataRow(false, true)]
		[DataRow(true, false)]
		public async Task AddTableCommand_ShouldSendExpectedTableMode(bool shell, bool includeSubcomponents)
		{
			var command = new ComponentAddTableCommand { TableName = "account", SolutionUniqueName = "test_solution", Shell = shell, IncludeSubcomponents = includeSubcomponents };
			var executor = new ComponentAddTableCommandExecutor(this.Output, this.OrganizationServiceRepositoryMock.Object, this.solutionRepositoryMock.Object);
			var result = await executor.ExecuteAsync(command, CancellationToken.None);

			Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
			this.OrganizationServiceMock.Verify(service => service.ExecuteAsync(It.Is<AddSolutionComponentRequest>(request =>
				request.ComponentId == this.tableId && request.ComponentType == (int)ComponentType.Entity &&
				request.DoNotIncludeSubcomponents == !includeSubcomponents && !request.AddRequiredComponents &&
				(shell ? request.IncludedComponentSettingsValues.Length == 0 : !request.Parameters.Contains("IncludedComponentSettingsValues"))), It.IsAny<CancellationToken>()), Times.Once);
		}

		[TestMethod]
		[DataRow(false, false, true)]
		[DataRow(true, false, false)]
		[DataRow(false, true, false)]
		[DataRow(true, true, false)]
		public void Shell_ShouldRejectSubcomponentsAndDependencies(bool includeSubcomponents, bool addRequiredComponents, bool expected)
		{
			var add = new ComponentAddCommand { ComponentType = ComponentType.Entity, ComponentId = this.tableId, Shell = true, IncludeSubcomponents = includeSubcomponents, AddRequiredComponents = addRequiredComponents };
			var addTable = new ComponentAddTableCommand { TableName = "account", Shell = true, IncludeSubcomponents = includeSubcomponents, AddRequiredComponents = addRequiredComponents };

			Assert.AreEqual(expected, Validator.TryValidateObject(add, new ValidationContext(add), [], true));
			Assert.AreEqual(expected, Validator.TryValidateObject(addTable, new ValidationContext(addTable), [], true));
		}

		[TestMethod]
		public void Shell_ShouldRejectNonEntityComponent()
		{
			var command = new ComponentAddCommand { ComponentType = ComponentType.Attribute, ComponentId = this.tableId, Shell = true };
			Assert.IsFalse(Validator.TryValidateObject(command, new ValidationContext(command), [], true));
		}
	}
}