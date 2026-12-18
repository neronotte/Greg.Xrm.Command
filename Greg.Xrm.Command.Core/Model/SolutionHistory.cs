using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace Greg.Xrm.Command.Model
{
	public class SolutionHistory(Entity entity) : EntityWrapper(entity)
	{
		public string? solutionname => Get<string?>("msdyn_name");
		public DateTime? starttime => Get<DateTime?>("msdyn_starttime");
		public DateTime? endtime => Get<DateTime?>("msdyn_endtime");
		public string? solutionversion => Get<string?>("msdyn_solutionversion");
		public string? publishername => Get<string?>("msdyn_publishername");
		public OptionSetValue? operation => Get<OptionSetValue?>("msdyn_operation");
		public OptionSetValue? suboperation => Get<OptionSetValue?>("msdyn_suboperation");
		public OptionSetValue? status => Get<OptionSetValue?>("msdyn_status");
		public bool? result => Get<bool?>("msdyn_result");
		public string? errorcode => Get<string?>("msdyn_errorcode");
		public string? OperationLabel => GetFormatted("msdyn_operation");
		public string? SuboperationLabel => GetFormatted("msdyn_suboperation");

		public class Repository : ISolutionHistoryRepository
		{
			public async Task<IReadOnlyList<SolutionHistory>> GetAsync(IOrganizationServiceAsync2 crm, string? solutionName, int skip, int take, CancellationToken cancellationToken)
			{
				ArgumentOutOfRangeException.ThrowIfNegative(skip);
				ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);
				var query = new QueryExpression("msdyn_solutionhistory")
				{
					ColumnSet = new ColumnSet("msdyn_name", "msdyn_starttime", "msdyn_endtime", "msdyn_solutionversion", "msdyn_publishername", "msdyn_operation", "msdyn_suboperation", "msdyn_status", "msdyn_result", "msdyn_errorcode"),
					PageInfo = new PagingInfo { Count = (int)Math.Min((long)skip + take, 5000), PageNumber = 1 },
				};
				query.AddOrder("msdyn_starttime", OrderType.Descending);
				query.AddOrder("msdyn_solutionhistoryid", OrderType.Descending);
				if (!string.IsNullOrWhiteSpace(solutionName))
					query.Criteria.AddCondition("msdyn_name", ConditionOperator.Equal, solutionName);

				var history = new List<SolutionHistory>();
				while (true)
				{
					cancellationToken.ThrowIfCancellationRequested();
					var page = await crm.RetrieveMultipleAsync(query, cancellationToken);
					history.AddRange(page.Entities.Skip(skip).Take(take - history.Count).Select(entity => new SolutionHistory(entity)));
					if (history.Count == take || !page.MoreRecords || page.Entities.Count == 0) return history;

					skip = Math.Max(0, skip - page.Entities.Count);
					query.PageInfo.PageNumber++;
					query.PageInfo.PagingCookie = page.PagingCookie;
				}
			}
		}
	}
}
