using Greg.Xrm.Command.Model;
using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;

namespace Greg.Xrm.Command.Services.Plugin
{
	[TestClass]
	public class PluginRegistrationToolkitTest
	{
		private sealed class TestSdkMessage(Entity entity) : SdkMessage(entity)
		{
		}

		[TestMethod]
		public void RegisterPluginStep_WithoutFilter_ShouldCreateStepWithoutFilter()
		{
			var crmMock = new Mock<IOrganizationServiceAsync2>();
			Entity? created = null;
			crmMock
				.Setup(c => c.Create(It.IsAny<Entity>()))
				.Callback<Entity>(e =>
				{
					created = new Entity(e.LogicalName);
					created.Attributes.AddRange(e.Attributes);
				})
				.Returns(Guid.NewGuid());

			var toolkit = new PluginRegistrationToolkit(crmMock.Object, new OutputToMemory());

			var pluginType = new PluginType { name = "Contoso.Plugins.Recalc" };
			((IEntityWrapperInternal)pluginType).SetId(Guid.NewGuid());
			var message = new TestSdkMessage(new Entity("sdkmessage", Guid.NewGuid()) { ["name"] = "Recalculate" });

			var step = toolkit.RegisterPluginStep(
				pluginType, message, null,
				PluginRegistrationToolkit.Stage.PreOperation,
				PluginRegistrationToolkit.Mode.Sync,
				PluginRegistrationToolkit.Deployment.ServerOnly,
				[], 1, null, null, null, false, false, null, null);

			Assert.IsNotNull(step);
			Assert.IsNotNull(created);
			Assert.IsNull(created.GetAttributeValue<EntityReference>("sdkmessagefilterid"));
			StringAssert.Contains(created.GetAttributeValue<string>("name"), "any Entity");
		}
	}
}
