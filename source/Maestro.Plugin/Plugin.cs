#if PLUGIN
using System.ComponentModel.Composition;
using vatsys.Plugin;
using VatSysExtensions.Hosting;

namespace Maestro.Plugin;

/// <summary>
/// Runs the extension as a normal vatSys plugin, without the vatSys Extension Host. Only the plugin build
/// (<c>-p:BuildAsPlugin=true</c>) contains this class.
/// </summary>
[Export(typeof(IPlugin))]
public class Plugin() : ExtensionToPluginAdapter<Extension>(Extension.Id, Extension.Name);
#endif
