using System.ComponentModel.DataAnnotations;
using Greg.Xrm.Command.Parsing;
using Greg.Xrm.Command.Services;
using static Greg.Xrm.Command.Services.Plugin.PluginRegistrationToolkit;

namespace Greg.Xrm.Command.Commands.Plugin.Step
{
	[Command("plugin", "step", "register", HelpText = "Registers a plugin step.")]
	public class RegisterCommand : ICanProvideUsageExample, IValidatableObject
	{
		[Option("class", "c", Order = 1, HelpText = "Name of the plugin type that executes when the step is triggered.")]
		[Required]
		public string PluginTypeName { get; set; } = string.Empty;

		[Option("table", "t", Order = 2, HelpText = "Primary table for the step, e.g., account, contact. Leave empty for global messages (e.g. Recalculate); for messages bound to tables, leaving it empty registers the step for any table.")]
		public string PrimaryEntityName { get; set; } = string.Empty;

		[Option("message", "m", Order = 3, HelpText = "Message that triggers the step, e.g., Create, Update, Delete.")]
		[Required]
		public string MessageName { get; set; } = string.Empty;

		[Option("stage", "st", Order = 4, HelpText = "Pipeline stage when the step executes. Possible values: PreValidation (10), PreOperation (20), PostOperation (40)", DefaultValue = Stage.PreOperation)]
		public Stage Stage { get; set; } = Stage.PreOperation;

		[Option("filteringAttributes", "fa", Order = 5, HelpText = "Comma (,) separated list of columns acting as filtering attributes for the message")]
		public string FilteringAttributes { get; set; } = string.Empty;

		[Option("order", "o", Order = 6, HelpText = "Execution order of the step. Lower numbers execute first.", DefaultValue = 1)]
		public int ExecutionOrder { get; set; } = 1;



		[Option("preImage", "preim", Order = 10, HelpText = "Indicates whether a PreImage must be registered on the step.", DefaultValue = false)]
		public bool PreImage { get; set; } = false;

		[Option("preImageName", "preimn", Order = 11, HelpText = "Name of the PreImage. If not specified, will be set automatically as <table name>_pre")]
		public string? PreImageName { get; set; }

		[Option("preImageAttributes", "preimat", Order = 12, HelpText = "Comma-separated list of attribute logical names to include in the PreImage. When specified, --preImage is assumed true.")]
		public string? PreImageAttributes { get; set; }

		[Option("postImage", "postim", Order = 13, HelpText = "Indicates whether a PostImage must be registered on the step.", DefaultValue = false)]
		public bool PostImage { get; set; } = false;

		[Option("postImageName", "postimn", Order = 14, HelpText = "Name of the PostImage. If not specified, will be set automatically as <table name>_post")]
		public string? PostImageName { get; set; }

		[Option("postImageAttributes", "postimat", Order = 15, HelpText = "Comma-separated list of attribute logical names to include in the PostImage. When specified, --postImage is assumed true.")]
		public string? PostImageAttributes { get; set; }


		/// <summary>Gets a value indicating whether a PreImage should be registered (either explicit flag or attributes provided).</summary>
		public bool EffectivePreImage => PreImage || !string.IsNullOrWhiteSpace(PreImageAttributes);

		/// <summary>Gets a value indicating whether a PostImage should be registered (either explicit flag or attributes provided).</summary>
		public bool EffectivePostImage => PostImage || !string.IsNullOrWhiteSpace(PostImageAttributes);



		[Option("description", "d", Order = 20, HelpText = "Description of the plugin step.")]
		public string? Description { get; set; }

		[Option("unsecureConfig", "uc", Order = 21, HelpText = "Unsecure configuration string for the plugin step.")]
		public string? UnsecureConfiguration { get; set; }

		[Option("secureConfig", "sc", Order = 22, HelpText = "Secure configuration string for the plugin step.")]
		public string? SecureConfiguration { get; set; }




		[Option("mode", "md", Order = 30, HelpText = "Execution mode of the step. Possible values: Sync, Async", DefaultValue = Mode.Sync)]
		public Mode Mode { get; set; } = Mode.Sync;

		[Option("deployment", "dep", Order = 31, HelpText = "Deployment type", DefaultValue = Deployment.ServerOnly)]
		public Deployment Deployment { get; set; } = Deployment.ServerOnly;

		[Option("name", "n", Order = 50, HelpText = "Name of the plugin step. If not specified, will be defined automatically by the platform")]
		public string? Name { get; set; }

		[Option("user", "u", Order = 51, HelpText = "Specify this argument if you want to run the step in a specific user context. Provide the User's GUID. Leave empty to run the plugin in the calling user context.")]
		public Guid? UserId { get; set; }

		[Option("solution", "s", Order = 1000, HelpText = "The name of the solution where step must be added (in case of creation). If not provided, the default solution will be used.")]
		public string? SolutionName { get; set; }


		public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
		{
			if (EffectivePreImage && string.IsNullOrWhiteSpace(PrimaryEntityName))
				yield return new ValidationResult("PreImage cannot be registered for global messages. Please specify a PrimaryEntityName.", [nameof(PreImage), nameof(PrimaryEntityName)]);
			if (EffectivePostImage && string.IsNullOrWhiteSpace(PrimaryEntityName))
				yield return new ValidationResult("PostImage cannot be registered for global messages. Please specify a PrimaryEntityName.", [nameof(PostImage), nameof(PrimaryEntityName)]);

			if (!string.IsNullOrWhiteSpace(PreImageName) && !EffectivePreImage)
				yield return new ValidationResult("PreImageName is specified but PreImage is not set to true.", [nameof(PreImageName), nameof(PreImage)]);
			if (!string.IsNullOrWhiteSpace(PostImageName) && !EffectivePostImage)
				yield return new ValidationResult("PostImageName is specified but PostImage is not set to true.", [nameof(PostImageName), nameof(PostImage)]);

			foreach (var error in ValidateAttributeList(PreImageAttributes, nameof(PreImageAttributes)))
				yield return error;
			foreach (var error in ValidateAttributeList(PostImageAttributes, nameof(PostImageAttributes)))
				yield return error;
		}


		private static IEnumerable<ValidationResult> ValidateAttributeList(string? attributes, string propertyName)
		{
			if (attributes is null)
				yield break;

			if (string.IsNullOrWhiteSpace(attributes))
			{
				yield return new ValidationResult(
					"Attribute lists must contain at least one attribute name.",
					[propertyName]);
				yield break;
			}

			var names = attributes.Split(',').Select(a => a.Trim()).ToArray();
			if (names.Any(string.IsNullOrEmpty))
			{
				yield return new ValidationResult(
					"Attribute lists cannot contain empty attribute names.",
					[propertyName]);
				yield break;
			}

			foreach (var name in names)
			{
				if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[a-z][a-z0-9_]*$"))
					yield return new ValidationResult(
						$"'{name}' is not a valid attribute logical name. Attribute names must be lowercase, start with a letter, and contain only letters, digits, and underscores.",
						[propertyName]);
			}
		}



		public void WriteUsageExamples(MarkdownWriter writer)
		{
			writer.WriteParagraph("To register a plugin step, you need to provide at minimum the plugin class name and message name. Other parameters have sensible defaults or are optional.");

			writer.WriteTitle3("Minimum Required Parameters");
			writer.WriteList(
				"`--class` (or `-c`): Name of the plugin type that executes when the step is triggered",
				"`--message` (or `-m`): Message that triggers the step (e.g., Create, Update, Delete)");
			writer.WriteLine();

			writer.WriteTitle3("Default Values and Conventions");
			writer.WriteParagraph("When not specified, the following defaults are applied:");
			writer.WriteList(
				"`--stage`: PreOperation (20) - the step executes in the Pre-Operation stage",
				"`--mode`: Sync (0) - the step executes synchronously",
				"`--deployment`: ServerOnly (0) - the step only runs on the server",
				"`--order`: 1 - execution order within the stage",
				"`--solution`: Uses the current default solution from settings",
				"Step name: Automatically generated by the platform if not specified",
				"`--preImageName`: Automatically set as `<tablename>_pre` when `--preImage` is true",
				"`--postImageName`: Automatically set as `<tablename>_post` when `--postImage` is true");
			writer.WriteLine();

			writer.WriteTitle3("Plugin Type Name Resolution");
			writer.WriteParagraph(@"For the `--class` argument, you can use the full name of the class, 
or just (the end of) the class name if it's unique within the system. 
The system will perform a fuzzy search and display matches if multiple types are found.");

			writer.WriteParagraph("Valid options for a plugin type named **Neronotte.MyProject.Plugins.Account_OnPreCreate_ValidateFields**:");
			writer.WriteList(
				"`--class Neronotte.MyProject.Plugins.Account_OnPreCreate_ValidateFields` # fully qualified name",
				"`--class Account_OnPreCreate_ValidateFields` # just the plugin name",
				"`--class MyProject.Plugins.Account_OnPreCreate_ValidateFields` # unambiguous namespace + plugin name");
			writer.WriteLine();

			writer.WriteTitle3("Message and Table Validation");
			writer.WriteParagraph(@"The system validates that the specified message can be registered for the given table. 
If the table is not valid for the message, the command will fail with a list of valid tables for that message. 
If no table is provided, the step is registered without a table filter (global messages, or any table).");
			writer.WriteLine();

			writer.WriteTitle3("Usage Examples");

			writer.WriteParagraph("**Basic registration** (minimum parameters):");
			writer.WriteCodeBlock(@"# Register a plugin step with minimum parameters
pacx plugin step register --class Account_OnPreCreate_ValidateFields --message Create", "powershell");
			writer.WriteLine();

			writer.WriteParagraph("**Complete registration** with all common options:");
			writer.WriteCodeBlock(@"# Register a plugin step with full configuration
pacx plugin step register \
  --class Neronotte.MyProject.Plugins.Account_OnPreCreate_ValidateFields \
  --message Update \
  --table account \
  --stage PreOperation \
  --mode Sync \
  --order 10 \
  --filteringAttributes ""name,accountnumber"" \
  --description ""Validates account fields before update"" \
  --unsecureConfig ""validateEmptyFields=true"" \
  --solution MyCustomSolution", "powershell");
			writer.WriteLine();

			writer.WriteParagraph("**Registration with images** (using automatic naming):");
			writer.WriteCodeBlock(@"# Register with Pre and Post images - names will be auto-generated as account_pre and account_post
pacx plugin step register \
  --class Account_OnUpdate_TrackChanges \
  --message Update \
  --table account \
  --preImage \
  --postImage", "powershell");
			writer.WriteLine();

			writer.WriteParagraph("**Registration with custom image names:**");
			writer.WriteCodeBlock(@"# Register with Pre and Post images using custom names
pacx plugin step register \
  --class Account_OnUpdate_TrackChanges \
  --message Update \
  --table account \
  --preImage \
  --preImageName ""account_before"" \
  --postImage \
  --postImageName ""account_after""", "powershell");
			writer.WriteLine();

			writer.WriteParagraph("**Registration with image attribute filtering** (reduce image payload):");
			writer.WriteCodeBlock(@"# Register with Pre and Post images filtered to specific attributes
pacx plugin step register \
  --class Account_OnUpdate_TrackChanges \
  --message Update \
  --table account \
  --preImageAttributes ""name,accountnumber,telephone1"" \
  --postImageAttributes ""name,accountnumber""", "powershell");
			writer.WriteLine();

			writer.WriteParagraph("**Global message registration** (no table specified):");
			writer.WriteCodeBlock(@"# Register for a global message like Recalculate
pacx plugin step register --class GlobalRecalculate_Handler --message Recalculate", "powershell");
			writer.WriteLine();

			writer.WriteTitle3("Important Notes");
			writer.WriteList(
				"The plugin assembly must already be registered in the system before registering steps (use `pacx plugin push command`)",
				"If the solution is managed, the command will fail - use an unmanaged solution",
				"PreImage and PostImage can only be registered for entity-specific messages (not global messages)",
				"Image names are optional - if not provided, they default to `<tablename>_pre` and `<tablename>_post`",
				"The system will automatically add the registered step to the specified solution",
				"Filtering attributes help optimize performance by only triggering the plugin when specific fields change",
				"Use `--preImageAttributes` / `--postImageAttributes` with a comma-separated list of attribute logical names to reduce image payload size; specifying attributes implies the image is enabled",
				"Attribute logical names must be lowercase, start with a letter, and contain only letters, digits, and underscores");
		}
	}


}
