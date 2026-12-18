using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Greg.Xrm.Command.Model
{
	[TestClass]
	public class SolutionHistoryTest
	{
		private static Entity Row(int index) => new("msdyn_solutionhistory", Guid.NewGuid()) { ["msdyn_name"] = "Solution" + index };

		[TestMethod]
		[DataRow(null)]
		[DataRow("")]
		[DataRow("MySolution")]
		[DataRow("A'B")]
		public async Task QueryShouldFilterAndOrderHistoryWithoutRestrictingOperation(string? solution)
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			using var cancellation = new CancellationTokenSource();
			QueryExpression? captured = null;
			crm.Setup(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), cancellation.Token))
				.Callback<QueryBase, CancellationToken>((query, _) => captured = (QueryExpression)query)
				.ReturnsAsync(new EntityCollection(Enumerable.Range(0, 6).Select(Row).ToList()) { MoreRecords = true });

			var rows = await new SolutionHistory.Repository().GetAsync(crm.Object, solution, 2, 3, cancellation.Token);

			CollectionAssert.AreEqual(new[] { "Solution2", "Solution3", "Solution4" }, rows.Select(row => row.solutionname).ToArray());
			Assert.IsNotNull(captured);
			Assert.AreEqual("msdyn_solutionhistory", captured.EntityName);
			Assert.IsNull(captured.TopCount);
			Assert.AreEqual(5, captured.PageInfo.Count);
			Assert.AreEqual(1, captured.PageInfo.PageNumber);
			CollectionAssert.AreEqual(new[] { "msdyn_starttime", "msdyn_solutionhistoryid" }, captured.Orders.Select(order => order.AttributeName).ToArray());
			Assert.IsTrue(captured.Orders.All(order => order.OrderType == OrderType.Descending));
			CollectionAssert.AreEquivalent(new[] { "msdyn_name", "msdyn_starttime", "msdyn_endtime", "msdyn_solutionversion", "msdyn_publishername", "msdyn_operation", "msdyn_suboperation", "msdyn_status", "msdyn_result", "msdyn_errorcode" }, captured.ColumnSet.Columns.ToArray());
			Assert.AreEqual(string.IsNullOrWhiteSpace(solution) ? 0 : 1, captured.Criteria.Conditions.Count);
			if (!string.IsNullOrWhiteSpace(solution))
			{
				Assert.AreEqual("msdyn_name", captured.Criteria.Conditions[0].AttributeName);
				Assert.AreEqual(ConditionOperator.Equal, captured.Criteria.Conditions[0].Operator);
				CollectionAssert.AreEqual(new object[] { solution }, captured.Criteria.Conditions[0].Values.ToArray());
			}
			crm.Verify(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), cancellation.Token), Times.Once);
		}

		[TestMethod]
		[DataRow(4999, 3)]
		[DataRow(5000, 2)]
		[DataRow(5001, 5)]
		[DataRow(0, 5002)]
		public async Task PagingShouldCrossServerPageBoundariesAndReturnExactSlice(int skip, int take)
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			var pages = new List<(int Number, int Count, string? Cookie)>();
			crm.Setup(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), CancellationToken.None))
				.Returns((QueryBase query, CancellationToken _) =>
				{
					var expression = (QueryExpression)query;
					pages.Add((expression.PageInfo.PageNumber, expression.PageInfo.Count, expression.PageInfo.PagingCookie));
					var first = expression.PageInfo.PageNumber == 1;
					return Task.FromResult(new EntityCollection(Enumerable.Range(first ? 0 : 5000, first ? 5000 : 4).Select(Row).ToList())
					{
						MoreRecords = first,
						PagingCookie = first ? "next-page" : null,
					});
				});

			var rows = await new SolutionHistory.Repository().GetAsync(crm.Object, null, skip, take, CancellationToken.None);

			CollectionAssert.AreEqual(Enumerable.Range(skip, Math.Min(take, 5004 - skip)).Select(index => "Solution" + index).ToArray(), rows.Select(row => row.solutionname).ToArray());
			CollectionAssert.AreEqual(new[] { (1, 5000, (string?)null), (2, 5000, (string?)"next-page") }, pages);
			crm.Verify(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), CancellationToken.None), Times.Exactly(2));
		}

		[TestMethod]
		[DataRow(0, 50)]
		[DataRow(10, 5)]
		[DataRow(int.MaxValue, int.MaxValue)]
		public async Task EmptyOrExhaustedHistoryShouldReturnEmptyPageWithoutOverflow(int skip, int take)
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			crm.Setup(c => c.RetrieveMultipleAsync(It.Is<QueryBase>(query => ((QueryExpression)query).PageInfo.Count == Math.Min((long)skip + take, 5000)), CancellationToken.None))
				.ReturnsAsync(new EntityCollection());
			Assert.IsEmpty(await new SolutionHistory.Repository().GetAsync(crm.Object, null, skip, take, CancellationToken.None));
			crm.VerifyAll();
		}

		[TestMethod]
		public async Task CancellationShouldStopBeforeAnotherPage()
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			using var cancellation = new CancellationTokenSource();
			crm.Setup(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), cancellation.Token)).Returns(() =>
			{
				cancellation.Cancel();
				return Task.FromResult(new EntityCollection([Row(0)]) { MoreRecords = true });
			});
			await Assert.ThrowsAsync<OperationCanceledException>(() => new SolutionHistory.Repository().GetAsync(crm.Object, null, 2, 2, cancellation.Token));
			crm.Verify(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), cancellation.Token), Times.Once);
		}
	}
}
