using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Model
{
	public class EnvironmentVariableDefinition : EntityWrapper
	{
		public const string LogicalName = "environmentvariabledefinition";
		public const int ComponentType = 380;

		public EnvironmentVariableDefinition(Entity entity) : base(entity)
		{
		}

		public EnvironmentVariableDefinition() : base(LogicalName)
		{
		}

		public string schemaname => Get<string>();
		public string displayname => Get<string>();
		public string? description => Get<string?>();
		public string? defaultvalue => Get<string?>();
		public OptionSetValue type => Get<OptionSetValue>();
		public bool isrequired => Get<bool>();

		public string? FormattedType => GetFormatted(nameof(type));
	}
}