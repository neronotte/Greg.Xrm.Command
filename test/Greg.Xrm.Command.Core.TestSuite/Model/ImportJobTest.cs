using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Greg.Xrm.Command.Model
{
	[TestClass]
	public class ImportJobTest
	{
		[TestMethod]
		[DataRow(null)]
		[DataRow("")]
		[DataRow("MySolution")]
		[DataRow("A'B")]
		public async Task RepositoryShouldSelectLatestImportWithOptionalExactFilter(string? solutionName)
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			QueryExpression? captured = null;
			using var cancellation = new CancellationTokenSource();
			var started = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
			crm.Setup(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), cancellation.Token))
				.Callback<QueryBase, CancellationToken>((query, _) => captured = (QueryExpression)query)
				.ReturnsAsync(new EntityCollection([new Entity("importjob")
				{
					["solutionname"] = "MySolution",
					["progress"] = 42.5d,
					["startedon"] = started,
				}]));

			var job = await new ImportJob.Repository().GetLatestAsync(crm.Object, solutionName, cancellation.Token);

			Assert.IsNotNull(captured);
			Assert.AreEqual("importjob", captured.EntityName);
			Assert.AreEqual(1, captured.TopCount);
			CollectionAssert.AreEquivalent(new[] { "solutionname", "progress", "startedon", "completedon" }, captured.ColumnSet.Columns.ToArray());
			Assert.HasCount(1, captured.Orders);
			Assert.AreEqual("startedon", captured.Orders[0].AttributeName);
			Assert.AreEqual(OrderType.Descending, captured.Orders[0].OrderType);
			if (string.IsNullOrWhiteSpace(solutionName))
				Assert.IsEmpty(captured.Criteria.Conditions);
			else
			{
				Assert.HasCount(1, captured.Criteria.Conditions);
				Assert.AreEqual("solutionname", captured.Criteria.Conditions[0].AttributeName);
				Assert.AreEqual(ConditionOperator.Equal, captured.Criteria.Conditions[0].Operator);
				CollectionAssert.AreEqual(new object[] { solutionName }, captured.Criteria.Conditions[0].Values.ToArray());
			}
			Assert.IsNotNull(job);
			Assert.AreEqual("MySolution", job.solutionname);
			Assert.AreEqual(42.5d, job.progress);
			Assert.AreEqual(started, job.startedon);
			Assert.IsNull(job.completedon);
			crm.VerifyAll();
		}

		[TestMethod]
		[DataRow(75d, true)]
		[DataRow(100d, true)]
		[DataRow(75d, false)]
		public async Task RepositoryShouldRetrieveDataOnlyForCompletedFailedImports(double progress, bool completed)
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			var id = Guid.NewGuid();
			using var cancellation = new CancellationTokenSource();
			var xml = "<log><result errortext=\"Missing dependency\" /></log>";
			crm.Setup(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), cancellation.Token)).ReturnsAsync(new EntityCollection([new Entity("importjob", id)
			{
				["progress"] = progress,
				["completedon"] = completed ? DateTime.UtcNow : null,
			}]));
			var shouldRetrieve = completed && progress < 100;
			if (shouldRetrieve)
				crm.Setup(c => c.RetrieveAsync("importjob", id, It.Is<ColumnSet>(columns => columns.Columns.Count == 1 && columns.Columns[0] == "data"), cancellation.Token))
					.ReturnsAsync(new Entity("importjob", id) { ["data"] = xml });

			var job = await new ImportJob.Repository().GetLatestAsync(crm.Object, null, cancellation.Token);
			Assert.IsNotNull(job);
			Assert.AreEqual(shouldRetrieve, job.HasFailed);
			Assert.AreEqual(shouldRetrieve ? xml : null, job.data);
			crm.Verify(c => c.RetrieveAsync("importjob", id, It.IsAny<ColumnSet>(), cancellation.Token), shouldRetrieve ? Times.Once() : Times.Never());
			crm.VerifyAll();
		}

		[TestMethod]
		[DataRow(null, 1)]
		[DataRow("MySolution", 1)]
		[DataRow("MySolution", 2)]
		public async Task RepositoryShouldSkipRecentImportsAfterFiltering(string? solutionName, int skip)
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			var entities = Enumerable.Range(0, skip + 1).Select(index => new Entity("importjob", Guid.NewGuid())
			{
				["solutionname"] = "Import" + index,
				["progress"] = 100d,
			}).ToList();
			QueryExpression? captured = null;
			crm.Setup(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), CancellationToken.None))
				.Callback<QueryBase, CancellationToken>((query, _) => captured = (QueryExpression)query)
				.ReturnsAsync(new EntityCollection(entities));

			var job = await new ImportJob.Repository().GetLatestAsync(crm.Object, solutionName, CancellationToken.None, skip);

			Assert.IsNotNull(job);
			Assert.AreEqual("Import" + skip, job.solutionname);
			Assert.IsNotNull(captured);
			Assert.IsNull(captured.TopCount);
			Assert.AreEqual(skip + 1, captured.PageInfo.Count);
			Assert.AreEqual(1, captured.PageInfo.PageNumber);
			Assert.AreEqual("startedon", captured.Orders[0].AttributeName);
			Assert.AreEqual(OrderType.Descending, captured.Orders[0].OrderType);
			Assert.AreEqual("importjobid", captured.Orders[1].AttributeName);
			Assert.AreEqual(OrderType.Descending, captured.Orders[1].OrderType);
			if (solutionName == null)
				Assert.IsEmpty(captured.Criteria.Conditions);
			else
			{
				Assert.HasCount(1, captured.Criteria.Conditions);
				Assert.AreEqual("solutionname", captured.Criteria.Conditions[0].AttributeName);
				Assert.AreEqual(ConditionOperator.Equal, captured.Criteria.Conditions[0].Operator);
				Assert.AreEqual(solutionName, captured.Criteria.Conditions[0].Values[0]);
			}
			crm.Verify(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), CancellationToken.None), Times.Once);
		}

		[TestMethod]
		[DataRow(4999)]
		[DataRow(5000)]
		[DataRow(5001)]
		public async Task RepositoryShouldPageUntilRequestedImport(int skip)
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			using var cancellation = new CancellationTokenSource();
			var pages = new List<(int Number, int Count, string? Cookie)>();
			crm.Setup(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), cancellation.Token))
				.Returns((QueryBase query, CancellationToken _) =>
				{
					var expression = (QueryExpression)query;
					Assert.IsNull(expression.TopCount);
					pages.Add((expression.PageInfo.PageNumber, expression.PageInfo.Count, expression.PageInfo.PagingCookie));
					var first = expression.PageInfo.PageNumber == 1;
					var entities = Enumerable.Range(first ? 0 : 5000, first ? 5000 : 2)
						.Select(index => new Entity("importjob") { ["solutionname"] = "Import" + index, ["progress"] = 100d }).ToList();
					return Task.FromResult(new EntityCollection(entities) { MoreRecords = first, PagingCookie = first ? "next-page" : null });
				});

			var job = await new ImportJob.Repository().GetLatestAsync(crm.Object, null, cancellation.Token, skip);

			Assert.IsNotNull(job);
			Assert.AreEqual("Import" + skip, job.solutionname);
			Assert.AreEqual(skip < 5000 ? 1 : 2, pages.Count);
			Assert.AreEqual((1, 5000, (string?)null), pages[0]);
			if (skip >= 5000) Assert.AreEqual((2, 5000, "next-page"), pages[1]);
			crm.VerifyAll();
		}

		[TestMethod]
		[DataRow(1)]
		[DataRow(int.MaxValue)]
		public async Task RepositoryShouldReturnNullWhenSkipExceedsHistoryWithoutOverflow(int skip)
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			crm.Setup(c => c.RetrieveMultipleAsync(It.Is<QueryBase>(query => ((QueryExpression)query).PageInfo.Count == Math.Min((long)skip + 1, 5000)), CancellationToken.None))
				.ReturnsAsync(new EntityCollection([new Entity("importjob") { ["progress"] = 100d }]));
			Assert.IsNull(await new ImportJob.Repository().GetLatestAsync(crm.Object, null, CancellationToken.None, skip));
			crm.VerifyAll();
		}

		[TestMethod]
		public async Task RepositoryShouldReadErrorDataForSelectedHistoricalJobOnly()
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			var selected = Guid.NewGuid();
			using var cancellation = new CancellationTokenSource();
			crm.Setup(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), cancellation.Token)).ReturnsAsync(new EntityCollection([
				new Entity("importjob", Guid.NewGuid()) { ["progress"] = 25d, ["completedon"] = DateTime.UtcNow },
				new Entity("importjob", selected) { ["progress"] = 75d, ["completedon"] = DateTime.UtcNow },
			]));
			crm.Setup(c => c.RetrieveAsync("importjob", selected, It.Is<ColumnSet>(columns => columns.Columns.Count == 1 && columns.Columns[0] == "data"), cancellation.Token))
				.ReturnsAsync(new Entity("importjob", selected) { ["data"] = "<log>Historical failure</log>" });

			var job = await new ImportJob.Repository().GetLatestAsync(crm.Object, null, cancellation.Token, 1);

			Assert.IsNotNull(job);
			Assert.IsTrue(job.HasFailed);
			Assert.AreEqual("<log>Historical failure</log>", job.data);
			crm.Verify(c => c.RetrieveAsync("importjob", selected, It.IsAny<ColumnSet>(), cancellation.Token), Times.Once);
			crm.VerifyAll();
		}

		[TestMethod]
		[DataRow(50d, false)]
		[DataRow(100d, true)]
		[DataRow(75d, true)]
		public async Task RepositoryShouldRetrieveSelectedIdAndLoadXmlOnlyOnFailure(double progress, bool completed)
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			var id = Guid.NewGuid();
			using var cancellation = new CancellationTokenSource();
			ColumnSet? columns = null;
			var started = new DateTime(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);
			crm.Setup(c => c.RetrieveAsync("importjob", id, It.Is<ColumnSet>(set => !set.Columns.Contains("data")), cancellation.Token))
				.Callback<string, Guid, ColumnSet, CancellationToken>((_, _, set, _) => columns = set)
				.ReturnsAsync(new Entity("importjob", id)
				{
					["solutionname"] = "SelectedSolution",
					["startedon"] = started,
					["completedon"] = completed ? started.AddMinutes(2) : null,
					["progress"] = progress,
				});
			var failed = completed && progress < 100;
			if (failed)
				crm.Setup(c => c.RetrieveAsync("importjob", id, It.Is<ColumnSet>(set => set.Columns.Count == 1 && set.Columns[0] == "data"), cancellation.Token))
					.ReturnsAsync(new Entity("importjob", id) { ["data"] = "<log>Selected failure</log>" });

			var job = await new ImportJob.Repository().GetByIdAsync(crm.Object, id, cancellation.Token);

			Assert.IsNotNull(columns);
			CollectionAssert.AreEquivalent(new[] { "solutionname", "progress", "startedon", "completedon" }, columns.Columns.ToArray());
			Assert.AreEqual(id, job.Id);
			Assert.AreEqual("SelectedSolution", job.solutionname);
			Assert.AreEqual(progress, job.progress);
			Assert.AreEqual(started, job.startedon);
			Assert.AreEqual(completed ? started.AddMinutes(2) : (DateTime?)null, job.completedon);
			Assert.AreEqual(failed, job.HasFailed);
			Assert.AreEqual(failed ? "<log>Selected failure</log>" : null, job.data);
			crm.Verify(c => c.RetrieveAsync("importjob", id, It.IsAny<ColumnSet>(), cancellation.Token), Times.Exactly(failed ? 2 : 1));
			crm.Verify(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), It.IsAny<CancellationToken>()), Times.Never);
			crm.VerifyAll();
		}

		[TestMethod]
		public async Task RepositoryShouldReturnNullForEmptyHistory()
		{
			var crm = new Mock<IOrganizationServiceAsync2>(MockBehavior.Strict);
			crm.Setup(c => c.RetrieveMultipleAsync(It.IsAny<QueryBase>(), CancellationToken.None)).ReturnsAsync(new EntityCollection());
			Assert.IsNull(await new ImportJob.Repository().GetLatestAsync(crm.Object, null, CancellationToken.None));
		}
	}
}
