---
sidebar_position: 1
---

# Plugin Installation

This page covers how to install the vMaestro plugin into vatSys.

## Prerequisites

- [vatSys](https://virtualairtrafficsystem.com/) version 1.4.20 or later
- .NET Framework 4.7.2 or later

## Installation

Each release contains vMaestro as an extension and as a plugin. Install only one of them. If you install both, vatSys runs vMaestro two times.

### As an extension

The [vatSys Extension Host](https://github.com/YuKitsune/vatSysToolbox/tree/main/source/VatSysExtensionHost) loads the extension. It can update the extension while vatSys runs.

1. Install the vatSys Extension Host.
2. Download the `dev.eoinmotherway.maestro-<version>.vsext` file from the [latest release](https://github.com/YuKitsune/vMaestro/releases)
3. Put the file into your vatSys plugins directory:
   ```
   Documents\vatSys Files\Profiles\<Profile Name>\Plugins
   ```

### As a plugin

1. Download the `Maestro.Plugin.<version>.zip` file from the [latest release](https://github.com/YuKitsune/vMaestro/releases)
2. Extract `Maestro.Plugin.<version>.zip` into your vatSys plugins directory:
   ```
   Documents\vatSys Files\Profiles\<Profile Name>\Plugins\MaestroPlugin
   ```
3. Run `unblock-dlls.bat` (included in the zip) to unblock the DLL files

The release does not include the configuration (`Maestro.yaml`). Put it in the vatSys profile, in one of the locations in [Unable to locate Maestro.yaml](#unable-to-locate-maestroyaml). The repository has a minimal example configuration. This will need to be customised for your airport(s) before operational use.

## Verification

1. Open vatSys
2. Look for the `TFMS` menu item in the menu bar
3. Click `TFMS` and select an airport
4. If the vMaestro window appears, installation was successful

## Troubleshooting

### TFMS menu item not appearing

If you installed the plugin, the DLL files may be blocked by Windows security.

1. Locate `unblock-dlls.bat` in the plugin folder (or a parent folder)
2. Run the script by double-clicking it
3. Press `Y` when prompted to confirm
4. Restart vatSys

### DPI Awareness Issues

On high-resolution displays, graphical issues may occur.

1. Locate `dpiawarefix.bat` in the plugin folder
2. Run the script
3. Restart vatSys

### Unable to locate Maestro.yaml

The plugin cannot find its configuration file.

Ensure `Maestro.yaml` is placed in one of the following locations (searched in order):

1. `{ProfileDirectory}/Plugins/Configs/Maestro/Maestro.yaml`
2. `{ProfileDirectory}/Plugins/Configs/Maestro.yaml`
3. `{ProfileDirectory}/Plugins/Maestro.yaml`
4. `{ProfileDirectory}/Maestro.yaml`
5. `{PluginDirectory}/Maestro.yaml` (only for the plugin: the extension host extracts the extension to a cache, and removes the old files)

See [Plugin Configuration](./02-plugin-configuration.md) for configuration details.

## Next Steps

Once installation is verified, proceed to [Plugin Configuration](./02-plugin-configuration.md) to customise vMaestro for your airport(s).
