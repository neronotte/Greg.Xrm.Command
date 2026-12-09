using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Model
{
	public class EnvironmentVariableValue : EntityWrapper
	{
		public const string LogicalName = "environmentvariablevalue";
		public const int ComponentType = 381;

		public EnvironmentVariableValue(Entity entity) : base(entity)
		{
		}

		public EnvironmentVariableValue() : base(LogicalName)
		{
		}

		public string value => Get<string>();
		public EntityReference environmentvariabledefinitionid => Get<EntityReference>();
	}
}