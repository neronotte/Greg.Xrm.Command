using Greg.Xrm.Command.Model;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using System.Collections.Concurrent;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	[TestClass]
	public class EnvironmentVariableRepositoryTest
	{
		[TestMethod]
		public async Task GetDefinitionsAsync_FiltersBySolutionAndMapsDefinitions()
		{
			var solutionId = Guid.NewGuid();
			QueryExpression? capturedQuery = null;
			var entity = new Entity(EnvironmentVariableDefinition.LogicalName)
			{
				Id = Guid.NewGuid(),
				["schemaname"] = "ava_Variable",
				["displayname"] = "Variable",
				["type"] = new OptionSetValue(100000003),
				["isrequired"] = true
			};
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.Callback<QueryBase, CancellationToken>((query, _) => capturedQuery = (QueryExpression)query)
				.ReturnsAsync(new EntityCollection([entity]));

			var repository = new EnvironmentVariableRepository();
			var result = await repository.GetDefinitionsAsync(crm.Object, solutionId);

			Assert.AreEqual(1, result.Count);
			Assert.AreEqual("ava_Variable", result[0].schemaname);
			Assert.AreEqual("Variable", result[0].displayname);
			Assert.AreEqual(100000003, result[0].type.Value);
			Assert.IsTrue(result[0].isrequired);
			Assert.IsNotNull(capturedQuery);
			Assert.AreEqual("solutioncomponent", capturedQuery.LinkEntities.Single().LinkToEntityName);
			Assert.IsTrue(capturedQuery.LinkEntities.Single().LinkCriteria.Conditions.Any(condition => condition.AttributeName == "solutionid" && Equals(condition.Values[0], solutionId)));
		}

		[TestMethod]
		public async Task GetDefinitionsAsync_RetrievesAllPages()
		{
			var firstPage = new EntityCollection([new Entity(EnvironmentVariableDefinition.LogicalName) { ["schemaname"] = "ava_First" }])
			{
				MoreRecords = true,
				PagingCookie = "page-cookie"
			};
			var secondPage = new EntityCollection([new Entity(EnvironmentVariableDefinition.LogicalName) { ["schemaname"] = "ava_Second" }]);
			var requests = new List<(int PageNumber, string? Cookie)>();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync((QueryBase query, CancellationToken _) =>
				{
					var pageInfo = ((QueryExpression)query).PageInfo;
					requests.Add((pageInfo.PageNumber, pageInfo.PagingCookie));
					return pageInfo.PageNumber == 1 ? firstPage : secondPage;
				});

			var repository = new EnvironmentVariableRepository();
			var result = await repository.GetDefinitionsAsync(crm.Object);

			CollectionAssert.AreEqual(new[] { "ava_First", "ava_Second" }, result.Select(definition => definition.schemaname).ToArray());
			CollectionAssert.AreEqual(new[] { (1, (string?)null), (2, (string?)"page-cookie") }, requests);
		}

		[TestMethod]
		public async Task CreateDefinitionAsyncWritesDefinitionFields()
		{
			Entity? capturedEntity = null;
			CreateRequest? capturedRequest = null;
			var expectedId = Guid.NewGuid();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.Callback<OrganizationRequest, CancellationToken>((request, _) =>
				{
					capturedRequest = (CreateRequest)request;
					capturedEntity = capturedRequest.Target;
				})
				.ReturnsAsync(() =>
				{
					var response = new CreateResponse();
					response.Results["id"] = expectedId;
					return response;
				});

			var repository = new EnvironmentVariableRepository();
			var result = await repository.CreateDefinitionAsync(crm.Object, "ava_Variable", "Variable", "Description", 100000003, "{}", true, "TestSolution", CancellationToken.None);

			Assert.AreEqual(expectedId, result);
			Assert.IsNotNull(capturedRequest);
			Assert.AreEqual("TestSolution", capturedRequest.Parameters["SolutionUniqueName"]);
			Assert.IsNotNull(capturedEntity);
			Assert.AreEqual("ava_Variable", capturedEntity["schemaname"]);
			Assert.AreEqual("Variable", capturedEntity["displayname"]);
			Assert.AreEqual("Description", capturedEntity["description"]);
			Assert.AreEqual(100000003, ((OptionSetValue)capturedEntity["type"]).Value);
			Assert.AreEqual("{}", capturedEntity["defaultvalue"]);
			Assert.AreEqual(true, capturedEntity["isrequired"]);
		}

		[TestMethod]
		public async Task UpdateDefinitionAsyncAssociatesUpdateWithSolutionInSameRequest()
		{
			UpdateRequest? capturedRequest = null;
			var definitionId = Guid.NewGuid();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.Callback<OrganizationRequest, CancellationToken>((request, _) => capturedRequest = (UpdateRequest)request)
				.ReturnsAsync(new UpdateResponse());

			await new EnvironmentVariableRepository().UpdateDefinitionAsync(
				crm.Object, definitionId, "Updated", null, null, null, "TestSolution", CancellationToken.None);

			Assert.IsNotNull(capturedRequest);
			Assert.AreEqual(definitionId, capturedRequest.Target.Id);
			Assert.AreEqual("TestSolution", capturedRequest.Parameters["SolutionUniqueName"]);
			Assert.AreEqual("Updated", capturedRequest.Target["displayname"]);
		}

		[TestMethod]
		public async Task GetValuesAsyncReturnsAllAssociatedRows()
		{
			var definitionId = Guid.NewGuid();
			var entities = new EntityCollection(
			[
				new Entity(EnvironmentVariableValue.LogicalName) { Id = Guid.NewGuid(), ["value"] = "first" },
				new Entity(EnvironmentVariableValue.LogicalName) { Id = Guid.NewGuid(), ["value"] = "second" }
			]);
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(entities);

			var values = await new EnvironmentVariableRepository().GetValuesAsync(crm.Object, definitionId, CancellationToken.None);

			CollectionAssert.AreEquivalent(new[] { "first", "second" }, values.Select(value => value.value).ToArray());
		}

		[TestMethod]
		public async Task SetValueAsyncCreatesValueWhenNoneExists()
		{
			var definitionId = Guid.NewGuid();
			Entity? capturedEntity = null;
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.Callback<OrganizationRequest, CancellationToken>((request, _) => capturedEntity = ((UpsertRequest)request).Target)
				.ReturnsAsync((OrganizationRequest request, CancellationToken _) =>
				{
					var target = ((UpsertRequest)request).Target;
					var response = new UpsertResponse();
					response.Results["Target"] = new EntityReference(EnvironmentVariableValue.LogicalName, target.Id);
					return response;
				});

			var repository = new EnvironmentVariableRepository();
			var result = await repository.SetValueAsync(crm.Object, definitionId, "ava_Variable", "new value", CancellationToken.None);

			Assert.IsNotNull(capturedEntity);
			Assert.AreEqual(EnvironmentVariableValue.LogicalName, capturedEntity.LogicalName);
			Assert.AreEqual(result, capturedEntity.Id);
			Assert.AreNotEqual(definitionId, capturedEntity.Id);
			Assert.AreEqual("ava_Variable", capturedEntity["schemaname"]);
			Assert.AreEqual("new value", capturedEntity["value"]);
			Assert.AreEqual(definitionId, ((EntityReference)capturedEntity["environmentvariabledefinitionid"]).Id);
		}

		[TestMethod]
		public async Task SetValueAsyncConcurrentFirstWritesUseSameUpsertId()
		{
			var definitionId = Guid.NewGuid();
			var targets = new ConcurrentBag<Entity>();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync((OrganizationRequest request, CancellationToken _) =>
				{
					var target = ((UpsertRequest)request).Target;
					targets.Add(target);
					var response = new UpsertResponse();
					response.Results["Target"] = new EntityReference(EnvironmentVariableValue.LogicalName, target.Id);
					return response;
				});

			var repository = new EnvironmentVariableRepository();
			var results = await Task.WhenAll(
				repository.SetValueAsync(crm.Object, definitionId, "ava_Variable", "first", CancellationToken.None),
				repository.SetValueAsync(crm.Object, definitionId, "ava_Variable", "second", CancellationToken.None));

			Assert.AreEqual(1, results.Distinct().Count());
			Assert.AreNotEqual(definitionId, results[0]);
			Assert.AreEqual(2, targets.Count);
			Assert.IsTrue(targets.All(target => target.Id == results[0]));
			Assert.IsTrue(targets.All(target => target.GetAttributeValue<string>("schemaname") == "ava_Variable"));
			crm.Verify(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
			crm.Verify(service => service.CreateAsync(It.IsAny<Entity>(), It.IsAny<CancellationToken>()), Times.Never);
		}

		[TestMethod]
		public async Task SetValueAsyncUpdatesExistingValue()
		{
			var valueId = Guid.NewGuid();
			var definitionId = Guid.NewGuid();
			Entity? capturedEntity = null;
			var existingValue = new Entity(EnvironmentVariableValue.LogicalName)
			{
				Id = valueId,
				["value"] = "old value",
				["environmentvariabledefinitionid"] = new EntityReference(EnvironmentVariableDefinition.LogicalName, definitionId)
			};
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection([existingValue]));
			crm.Setup(service => service.UpdateAsync(It.IsAny<Entity>(), It.IsAny<CancellationToken>()))
				.Callback<Entity, CancellationToken>((entity, _) => capturedEntity = entity)
				.Returns(Task.CompletedTask);

			var repository = new EnvironmentVariableRepository();
			var result = await repository.SetValueAsync(crm.Object, definitionId, "ava_Variable", "updated", CancellationToken.None);

			Assert.AreEqual(valueId, result);
			Assert.IsNotNull(capturedEntity);
			Assert.AreEqual(valueId, capturedEntity.Id);
			Assert.AreEqual("updated", capturedEntity["value"]);
		}

		[TestMethod]
		public async Task SetValueAsyncConsolidatesDuplicateRecordsInOneTransaction()
		{
			var definitionId = Guid.NewGuid();
			var firstId = Guid.NewGuid();
			var secondId = Guid.NewGuid();
			var values = new EntityCollection(
			[
				new Entity(EnvironmentVariableValue.LogicalName) { Id = firstId, ["value"] = "first" },
				new Entity(EnvironmentVariableValue.LogicalName) { Id = secondId, ["value"] = "second" }
			]);
			ExecuteTransactionRequest? capturedTransaction = null;
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(values);
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.Callback<OrganizationRequest, CancellationToken>((request, _) => capturedTransaction = (ExecuteTransactionRequest)request)
				.ReturnsAsync(new ExecuteTransactionResponse());

			var result = await new EnvironmentVariableRepository().SetValueAsync(crm.Object, definitionId, "ava_Variable", "canonical", CancellationToken.None);

			var canonicalId = new[] { firstId, secondId }.Min();
			var duplicateId = firstId == canonicalId ? secondId : firstId;
			Assert.AreEqual(canonicalId, result);
			Assert.IsNotNull(capturedTransaction);
			Assert.AreEqual(2, capturedTransaction.Requests.Count);
			var update = (UpdateRequest)capturedTransaction.Requests[0];
			Assert.AreEqual(canonicalId, update.Target.Id);
			Assert.AreEqual("canonical", update.Target["value"]);
			var delete = (DeleteRequest)capturedTransaction.Requests[1];
			Assert.AreEqual(duplicateId, delete.Target.Id);
		}

		[TestMethod]
		public async Task ClearValueAsyncDeletesExistingCurrentValue()
		{
			var valueId = Guid.NewGuid();
			var definitionId = Guid.NewGuid();
			var existingValue = new Entity(EnvironmentVariableValue.LogicalName)
			{
				Id = valueId,
				["value"] = "current",
				["environmentvariabledefinitionid"] = new EntityReference(EnvironmentVariableDefinition.LogicalName, definitionId)
			};
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection([existingValue]));
			ExecuteTransactionRequest? capturedTransaction = null;
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.Callback<OrganizationRequest, CancellationToken>((request, _) => capturedTransaction = (ExecuteTransactionRequest)request)
				.ReturnsAsync(new ExecuteTransactionResponse());

			var repository = new EnvironmentVariableRepository();
			var result = await repository.ClearValueAsync(crm.Object, definitionId, CancellationToken.None);

			Assert.IsTrue(result);
			Assert.IsNotNull(capturedTransaction);
			Assert.AreEqual(1, capturedTransaction.Requests.Count);
			Assert.AreEqual(valueId, ((DeleteRequest)capturedTransaction.Requests[0]).Target.Id);
		}

		[TestMethod]
		public async Task ClearValueAsyncDeletesValuesFromAllPages()
		{
			var definitionId = Guid.NewGuid();
			var firstId = Guid.NewGuid();
			var secondId = Guid.NewGuid();
			var firstPage = new EntityCollection([new Entity(EnvironmentVariableValue.LogicalName, firstId)])
			{
				MoreRecords = true,
				PagingCookie = "page-cookie"
			};
			var secondPage = new EntityCollection([new Entity(EnvironmentVariableValue.LogicalName, secondId)]);
			var requests = new List<(int PageNumber, string? Cookie)>();
			using var cancellation = new CancellationTokenSource();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), cancellation.Token))
				.ReturnsAsync((QueryBase query, CancellationToken _) =>
				{
					var expression = (QueryExpression)query;
					Assert.AreEqual(EnvironmentVariableValue.LogicalName, expression.EntityName);
					Assert.IsNull(expression.TopCount);
					Assert.IsTrue(expression.Criteria.Conditions.Any(condition => condition.AttributeName == "environmentvariabledefinitionid" && Equals(condition.Values[0], definitionId)));
					requests.Add((expression.PageInfo.PageNumber, expression.PageInfo.PagingCookie));
					return expression.PageInfo.PageNumber == 1 ? firstPage : secondPage;
				});
			ExecuteTransactionRequest? capturedTransaction = null;
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), cancellation.Token))
				.Callback<OrganizationRequest, CancellationToken>((request, _) => capturedTransaction = (ExecuteTransactionRequest)request)
				.ReturnsAsync(new ExecuteTransactionResponse());

			var result = await new EnvironmentVariableRepository().ClearValueAsync(crm.Object, definitionId, cancellation.Token);

			Assert.IsTrue(result);
			CollectionAssert.AreEqual(new[] { (1, (string?)null), (2, (string?)"page-cookie") }, requests);
			Assert.IsNotNull(capturedTransaction);
			Assert.AreEqual(2, capturedTransaction.Requests.Count);
			CollectionAssert.AreEquivalent(
				new[] { firstId, secondId },
				capturedTransaction.Requests.Cast<DeleteRequest>().Select(request => request.Target.Id).ToArray());
		}

		[TestMethod]
		public async Task ClearValueAsyncReturnsFalseWhenNoValuesExist()
		{
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection());

			var result = await new EnvironmentVariableRepository().ClearValueAsync(crm.Object, Guid.NewGuid(), CancellationToken.None);

			Assert.IsFalse(result);
			crm.Verify(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()), Times.Never);
		}

		[TestMethod]
		public async Task ClearValueAsyncPropagatesDeleteFailure()
		{
			var valueId = Guid.NewGuid();
			var crm = new Mock<IOrganizationServiceAsync2>();
			crm.Setup(service => service.RetrieveMultipleAsync(It.IsAny<QueryExpression>(), It.IsAny<CancellationToken>()))
				.ReturnsAsync(new EntityCollection([new Entity(EnvironmentVariableValue.LogicalName, valueId)]));
			crm.Setup(service => service.ExecuteAsync(It.IsAny<OrganizationRequest>(), It.IsAny<CancellationToken>()))
				.ThrowsAsync(new InvalidOperationException("Cannot delete managed value"));

			await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
				new EnvironmentVariableRepository().ClearValueAsync(crm.Object, Guid.NewGuid(), CancellationToken.None));
		}
	}
}