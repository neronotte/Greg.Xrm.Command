using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Greg.Xrm.Command.Model
{
	public class ImportJob(Entity entity) : EntityWrapper(entity)
	{
		public string? solutionname => Get<string?>();
		public double? progress => Get<double?>();
		public DateTime? startedon => Get<DateTime?>();
		public DateTime? completedon => Get<DateTime?>();
		public string? data => Get<string?>();
		public bool HasFailed => completedon is DateTime completed && completed != DateTime.MinValue && progress is < 100;

		public class Repository : IImportJobRepository
		{
			public async Task<ImportJob?> GetLatestAsync(IOrganizationServiceAsync2 crm, string? solutionName, CancellationToken cancellationToken, int skip = 0)
			{
				ArgumentOutOfRangeException.ThrowIfNegative(skip);
				var query = new QueryExpression("importjob")
				{
					ColumnSet = new ColumnSet("solutionname", "progress", "startedon", "completedon"),
				};
				query.AddOrder("startedon", OrderType.Descending);
				if (!string.IsNullOrWhiteSpace(solutionName))
					query.Criteria.AddCondition("solutionname", ConditionOperator.Equal, solutionName);

				if (skip == 0)
					query.TopCount = 1;
				else
				{
					query.AddOrder("importjobid", OrderType.Descending);
					query.PageInfo = new PagingInfo { Count = (int)Math.Min((long)skip + 1, 5000), PageNumber = 1 };
				}

				Entity entity;
				while (true)
				{
					var result = await crm.RetrieveMultipleAsync(query, cancellationToken);
					if (skip < result.Entities.Count)
					{
						entity = result.Entities[skip];
						break;
					}
					if (!result.MoreRecords || result.Entities.Count == 0) return null;

					skip -= result.Entities.Count;
					query.PageInfo.PageNumber++;
					query.PageInfo.PagingCookie = result.PagingCookie;
				}

				return await ReadJobAsync(crm, entity, cancellationToken);
			}

			public async Task<ImportJob> GetByIdAsync(IOrganizationServiceAsync2 crm, Guid id, CancellationToken cancellationToken)
			{
				var entity = await crm.RetrieveAsync("importjob", id, new ColumnSet("solutionname", "progress", "startedon", "completedon"), cancellationToken);
				return await ReadJobAsync(crm, entity, cancellationToken);
			}

			private static async Task<ImportJob> ReadJobAsync(IOrganizationServiceAsync2 crm, Entity entity, CancellationToken cancellationToken)
			{
				var job = new ImportJob(entity);
				if (job.HasFailed)
				{
					var details = await crm.RetrieveAsync("importjob", entity.Id, new ColumnSet("data"), cancellationToken);
					entity["data"] = details.GetAttributeValue<string>("data");
				}
				return job;
			}
		}
	}
}
