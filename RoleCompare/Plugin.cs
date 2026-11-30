using System;
using System.ComponentModel.Composition;
using XrmToolBox.Extensibility;
using XrmToolBox.Extensibility.Interfaces;
namespace D365.RoleCompare {
 [Export(typeof(IXrmToolBoxPlugin))]
 [ExportMetadata("Name", "D365 Security Role Compare")]
 [ExportMetadata("Description", "Compare Dataverse security roles and grant missing privileges")]
 [ExportMetadata("SmallImageBase64", null)]
 [ExportMetadata("BigImageBase64", null)]
 [ExportMetadata("BackgroundColor", "#0A4873")]
 [ExportMetadata("PrimaryFontColor", "White")]
 [ExportMetadata("SecondaryFontColor", "White")]
 public class Plugin : PluginBase { public override IXrmToolBoxPluginControl GetControl() => new CompareControl(); }
}
