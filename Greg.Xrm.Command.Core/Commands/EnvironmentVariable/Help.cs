using Greg.Xrm.Command.Parsing;

namespace Greg.Xrm.Command.Commands.EnvironmentVariable
{
	public class Help : NamespaceHelperBase
	{
		public Help() : base("Manage Dataverse environment variable definitions, current values, and settings JSON.", "envvar")
		{
		}
	}
}