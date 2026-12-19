using System;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Fallout.Common;
using Fallout.Common.CI.GitHubActions;
using Fallout.Common.Git;
using Fallout.Common.IO;
using Fallout.Common.Tools.Docker;
using Fallout.Common.Tools.DotNet;
using Fallout.Common.Tools.Git;
using Fallout.Common.Tools.GitHub;
using Fallout.Common.Tools.ILRepack;
using Octokit;
using Serilog;
using VatSysExtensions.Fallout;

[GitHubActions(
    "build",
    GitHubActionsImage.WindowsLatest,
    OnPushBranches = ["main"],
    OnPullRequestBranches = ["main"],
    InvokedTargets = [nameof(CompilePlugin), nameof(CompileServer), nameof(CompileTools), nameof(Test)],
    FetchDepth = 0)]
[GitHubActions(
    "release",
    GitHubActionsImage.WindowsLatest,
    OnPushTags = ["v*"],
    InvokedTargets = [nameof(Release)],
    ImportSecrets = [nameof(GitHubToken)],
    EnableGitHubToken = true,
    FetchDepth = 0,
    WritePermissions = [GitHubActionsPermissions.Contents])]
class Build : FalloutBuild
{
    /// Support plugins are available for:
    ///   - JetBrains ReSharper        https://nuke.build/resharper
    ///   - JetBrains Rider            https://nuke.build/rider
    ///   - Microsoft VisualStudio     https://nuke.build/visualstudio
    ///   - Microsoft VSCode           https://nuke.build/vscode

    public static int Main () => Execute<Build>();

    [Parameter("Configuration to build - Default is 'Debug' for local development, 'Release' will be used in CI")]
    readonly Configuration Configuration = IsLocalBuild ? Configuration.Debug : Configuration.Release;

    [Parameter("The name of the vatSys profile to install the extension to. If empty, the extension is installed for all the profiles (usually in Program Files).")]
    readonly string ProfileName;

    [Parameter("Path to vatSys.exe. If empty, the build downloads vatSys.")]
    readonly AbsolutePath VatSysExePath;

    [Parameter("The GitHub token to use when creating releases")]
    [Secret]
    readonly string GitHubToken;

    [Parameter("Output directory for server build")]
    readonly string ServerOutputDirectory;

    [GitRepository]
    readonly GitRepository GitRepository;


    const string ReleasePluginName = "MaestroPlugin";
    const string DebugPluginName = "MaestroPlugin - Debug";
    const string PluginAssemblyFileName = "Maestro.Plugin.dll";

    string PluginName => Configuration == Configuration.Debug ? DebugPluginName : ReleasePluginName;

    // Test projects
    AbsolutePath CoreTestsProjectPath => RootDirectory / "source" / "Maestro.Core.Tests" / "Maestro.Core.Tests.csproj";
    AbsolutePath PluginTestsProjectPath => RootDirectory / "source" / "Maestro.Plugin.Tests" / "Maestro.Plugin.Tests.csproj";
    AbsolutePath ContractTestsProjectPath => RootDirectory / "source" / "Maestro.Contracts.Tests" / "Maestro.Contracts.Tests.csproj";
    AbsolutePath ServerTestsProjectPath => RootDirectory / "source" / "Maestro.Server.Tests" / "Maestro.Server.Tests.csproj";

    // Plugin paths. The project builds as a vatSys extension, and as a normal vatSys plugin.
    AbsolutePath PluginProjectPath => RootDirectory / "source" / "Maestro.Plugin" / "Maestro.Plugin.csproj";
    AbsolutePath ExtensionBuildOutputDirectory => TemporaryDirectory / "build-extension";
    AbsolutePath PluginBuildOutputDirectory => TemporaryDirectory / "build-plugin";
    AbsolutePath ExtensionPackageDirectory => TemporaryDirectory / "package-extension";
    AbsolutePath PluginZipPath => TemporaryDirectory / $"MaestroPlugin.{GetSemanticVersion()}.zip";
    AbsolutePath PluginPackageDirectory => TemporaryDirectory / "package-plugin";

    // Server paths (self-contained linux-x64)
    const string ServerRuntimeIdentifier = "linux-x64";
    AbsolutePath ServerProjectPath => RootDirectory / "source" / "Maestro.Server" / "Maestro.Server.csproj";
    AbsolutePath ServerBuildOutputDirectory => !string.IsNullOrEmpty(ServerOutputDirectory)
        ? (AbsolutePath)ServerOutputDirectory
        : TemporaryDirectory / "build-server";
    AbsolutePath ServerZipPath => TemporaryDirectory / $"Maestro.Server.{GetSemanticVersion()}.{ServerRuntimeIdentifier}.zip";
    AbsolutePath ServerPackageDirectory => TemporaryDirectory / "package-server";

    // Tools paths
    static readonly string[] ToolsRuntimeIdentifiers = ["win-x64", "linux-x64", "osx-arm64"];
    AbsolutePath ToolsProjectPath => RootDirectory / "source" / "Maestro.Tools" / "Maestro.Tools.csproj";
    AbsolutePath ToolsBuildOutputDirectory => TemporaryDirectory / "build-tools";
    AbsolutePath ToolsPackageDirectory(string rid) => TemporaryDirectory / "package-tools" / rid;
    AbsolutePath ToolsZipPath(string rid) => TemporaryDirectory / $"Maestro.Tools.{GetSemanticVersion()}.{rid}.zip";

    public Target CheckVersion => _ => _
        .Description("Prints the semantic version that will be assigned to the binaries.")
        .Unlisted()
        .Executes(() => Log.Information("Version: {Version}", GetSemanticVersion()));

    public Target CreateRelease => _ => _
        .Description("Tags the current commit with an appropriate version, triggering the release workflow in GitHub.")
        .Requires(() => IsLocalBuild)
        .Executes(() =>
        {
            var semanticVersion = GetSemanticVersion();
            var tagName = $"v{semanticVersion}";
            Log.Information("Tagging {CommitSha} with version {Version}", GitRepository.Commit, tagName);

            GitTasks.Git($"tag {tagName}");
            GitTasks.Git($"push origin {tagName}");

            Log.Information("{Version} pushed", tagName);
        });

    Target CompilePlugin => _ => _
        .Description("Compiles the extension and the plugin")
        .Executes(async () =>
        {
            var version = GetSemanticVersion();
            var vatSysExePath = await GetVatSysExePath();
            Log.Information(
                "Building version {Version} with configuration {Configuration}",
                version,
                Configuration);

            CompileExtensionBuild(vatSysExePath, version);
            CompilePluginBuild(vatSysExePath, version);
        });

    Target RepackPlugin => _ => _
        .Description("Combines all plugin dependencies into a single assembly using ILRepack. This helps avoid dependency conflicts with other vatSys plugins, and vatSys itself.")
        .DependsOn(CompilePlugin)
        .Executes(() =>
        {
            RepackAssembly(ExtensionBuildOutputDirectory);
            RepackAssembly(PluginBuildOutputDirectory);
        });

    Target TestContracts => _ => _
        .Executes(() =>
        {
            Log.Information("Running Contract tests");
            DotNetTasks.DotNetTest(s => s
                .SetProjectFile(ContractTestsProjectPath)
                .SetConfiguration(Configuration));
        });

    Target TestPlugin => _ => _
        .Executes(async () =>
        {
            var vatSysExePath = await GetVatSysExePath();
            Log.Information("Running Plugin tests");
            DotNetTasks.DotNetTest(s => s
                .SetProjectFile(PluginTestsProjectPath)
                .SetConfiguration(Configuration)
                .SetProperty("VatSysExePath", vatSysExePath));
        });

    Target TestCore => _ => _
        .Executes(() =>
        {
            Log.Information("Running Core tests");
            DotNetTasks.DotNetTest(s => s
                .SetProjectFile(CoreTestsProjectPath)
                .SetConfiguration(Configuration));
        });

    Target TestServer => _ => _
        .Executes(() =>
        {
            Log.Information("Running Server tests");
            DotNetTasks.DotNetTest(s => s
                .SetProjectFile(ServerTestsProjectPath)
                .SetConfiguration(Configuration));
        });

    Target Test => _ => _
        .DependsOn(TestContracts, TestCore, TestPlugin, TestServer);

    Target Uninstall => _ => _
        .Description("Uninstalls the extension or the plugin.")
        .Executes(() =>
        {
            ExtensionBuildTasks.Uninstall(DebugPluginName, ProfileName);
            ExtensionBuildTasks.Uninstall(ReleasePluginName, ProfileName);

            var pluginsDirectory = ExtensionBuildTasks.GetPluginsDirectory(ProfileName);
            var configFilePath = pluginsDirectory / "Configs" / "Maestro" / "Maestro.yaml";
            if (configFilePath.FileExists())
            {
                configFilePath.DeleteFile();
                Log.Information("Config file {ConfigFile} deleted", configFilePath);
            }
        });

    Target InstallExtension => _ => _
        .Description("Installs the extension, or the plugin with --install-as-plugin.")
        .DependsOn(RepackPlugin)
        .DependsOn(Uninstall)
        .Executes(() =>
        {
            var pluginsDirectory = ExtensionBuildTasks.GetPluginsDirectory(ProfileName);
            ExtensionBuildTasks.Install(ExtensionBuildOutputDirectory, PluginName, ProfileName);

            // Copy config
            var configFile = RootDirectory / "Maestro.yaml";
            var configDestinationDirectory = pluginsDirectory / "Configs" / "Maestro";
            configDestinationDirectory.CreateOrCleanDirectory();

            configFile.CopyToDirectory(configDestinationDirectory, ExistsPolicy.MergeAndOverwrite);
        });

    Target InstallPlugin => _ => _
        .Description("Installs the extension, or the plugin with --install-as-plugin.")
        .DependsOn(RepackPlugin)
        .DependsOn(Uninstall)
        .Executes(() =>
        {
            var pluginsDirectory = ExtensionBuildTasks.GetPluginsDirectory(ProfileName);
            var pluginDirectory = pluginsDirectory / PluginName;
            
            try
            {
                pluginDirectory.CreateOrCleanDirectory();
                foreach (var file in PluginBuildOutputDirectory.GetFiles())
                    file.CopyToDirectory(pluginDirectory, ExistsPolicy.MergeAndOverwrite);
            }
            catch (UnauthorizedAccessException ex)
            {
                // Usually, the plugins directory for all the profiles is in Program Files
                throw new UnauthorizedAccessException(
                    $"Cannot change {pluginDirectory}: {ex.Message} Run the build again as an administrator, or set " +
                    "--profile-name to install the plugin to a profile.",
                    ex);
            }

            Log.Information("Plugin installed to {PluginDirectory}", pluginDirectory);

            // Copy config
            var configFile = RootDirectory / "Maestro.yaml";
            var configDestinationDirectory = pluginsDirectory / "Configs" / "Maestro";
            configDestinationDirectory.CreateOrCleanDirectory();

            configFile.CopyToDirectory(configDestinationDirectory, ExistsPolicy.MergeAndOverwrite);
        });

    Target PackagePlugin => _ => _
        .Description("Bundles the extension into a .vsext package, and the plugin along with supplementary files into a zip archive.")
        .DependsOn(CompilePlugin)
        .DependsOn(RepackPlugin)
        .DependsOn(TestContracts, TestCore, TestPlugin)
        .Requires(() => Configuration == Configuration.Release)
        .Executes(() =>
        {
            var dpiAwareFixScript = RootDirectory / "dpiawarefix.bat";
            var unblockDllsScript = RootDirectory / "unblock-dlls.bat";
            var configFile = RootDirectory / "Maestro.yaml";

            // The extension
            ExtensionPackageDirectory.CreateOrCleanDirectory();
            ExtensionBuildTasks.Pack(ExtensionBuildOutputDirectory, ExtensionPackageDirectory, "MaestroExtension", GetSemanticVersion());

            // The plugin
            PluginPackageDirectory.CreateOrCleanDirectory();

            // Copy plugin assemblies
            foreach (var absolutePath in PluginBuildOutputDirectory.GetFiles().Where(f => f.Extension != ".pdb"))
            {
                absolutePath.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.MergeAndOverwrite);
            }

            dpiAwareFixScript.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.FileOverwrite);
            unblockDllsScript.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.FileOverwrite);
            configFile.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.FileOverwrite);

            if (PluginZipPath.FileExists())
                PluginZipPath.DeleteFile();

            Log.Information("Packaging {OutputDirectory} to {ZipPath}", PluginPackageDirectory, PluginZipPath);
            PluginPackageDirectory.ZipTo(PluginZipPath);
        });

    Target CompileServer => _ => _
        .Description("Compiles the server")
        .DependsOn(TestServer, TestContracts)
        .Executes(() =>
        {
            var version = GetSemanticVersion();
            Log.Information(
                "Publishing Maestro.Server version {Version} with configuration {Configuration}",
                version,
                Configuration);

            DotNetTasks.DotNetPublish(s => s
                .SetProject(ServerProjectPath)
                .SetConfiguration(Configuration)
                .SetOutput(ServerBuildOutputDirectory)
                .SetVersion(version)
                .SetRuntime(ServerRuntimeIdentifier)
                .SetAssemblyVersion(GetMajorMinorPatch())
                .SetFileVersion(GetMajorMinorPatch())
                .SetInformationalVersion(version));

            Log.Information("Server published to {OutputDirectory}", ServerBuildOutputDirectory);
        });

    Target PackageServer => _ => _
        .Description("Bundles the server into a zip archive.")
        .DependsOn(CompileServer)
        .Requires(() => Configuration == Configuration.Release)
        .Executes(() =>
        {
            ServerPackageDirectory.CreateOrCleanDirectory();

            // Copy all published server files
            foreach (var absolutePath in ServerBuildOutputDirectory.GetFiles().Where(f => f.Extension != ".pdb"))
            {
                absolutePath.CopyToDirectory(ServerPackageDirectory, ExistsPolicy.MergeAndOverwrite);
            }

            if (ServerZipPath.FileExists())
                ServerZipPath.DeleteFile();

            Log.Information("Packaging {OutputDirectory} to {ZipPath}", ServerPackageDirectory, ServerZipPath);
            ServerPackageDirectory.ZipTo(ServerZipPath);
        });

    Target CompileTools => _ => _
        .Description("Publishes the CLI tool as self-contained single-file executables for each supported platform.")
        .Executes(() =>
        {
            var version = GetSemanticVersion();
            foreach (var rid in ToolsRuntimeIdentifiers)
            {
                var outputDir = ToolsBuildOutputDirectory / rid;
                Log.Information("Publishing Maestro.Tools {Version} for {RID}", version, rid);

                DotNetTasks.DotNetPublish(s => s
                    .SetProject(ToolsProjectPath)
                    .SetConfiguration(Configuration)
                    .SetOutput(outputDir)
                    .SetRuntime(rid)
                    .SetSelfContained(true)
                    .SetVersion(version)
                    .SetAssemblyVersion(GetMajorMinorPatch())
                    .SetFileVersion(GetMajorMinorPatch())
                    .SetInformationalVersion(version)
                    .SetProperty("PublishSingleFile", "true")
                    .SetProperty("IncludeNativeLibrariesForSelfExtract", "true"));
            }
        });

    Target PackageTools => _ => _
        .Description("Bundles each platform build of the CLI tool into its own zip archive.")
        .DependsOn(CompileTools)
        .Requires(() => Configuration == Configuration.Release)
        .Executes(() =>
        {
            foreach (var rid in ToolsRuntimeIdentifiers)
            {
                var packageDir = ToolsPackageDirectory(rid);
                packageDir.CreateOrCleanDirectory();

                var files = (ToolsBuildOutputDirectory / rid)
                    .GetFiles()
                    .Where(f => f.Extension != ".pdb");

                foreach (var file in files)
                    file.CopyToDirectory(packageDir, ExistsPolicy.MergeAndOverwrite);

                var zipPath = ToolsZipPath(rid);
                if (zipPath.FileExists())
                    zipPath.DeleteFile();

                Log.Information("Packaging {OutputDirectory} to {ZipPath}", packageDir, zipPath);
                packageDir.ZipTo(zipPath);
            }
        });

    Target Release => _ => _
        .Description("Creates a GitHub release with the extension, plugin, and server binaries, and the example configuration attached.")
        .DependsOn(PackagePlugin, PackageServer, PackageTools)
        .Requires(() => GitHubToken)
        .Requires(() => GitRepository)
        .Requires(() => Configuration == Configuration.Release)
        .Executes(async () =>
        {
            var version = GetSemanticVersion();
            var tagName = $"v{version}";

            Log.Information("Creating GitHub release {TagName}", tagName);

            var credentials = new Credentials(GitHubToken);
            var githubClient = new GitHubClient(new ProductHeaderValue("nuke-build"))
            {
                Credentials = credentials
            };

            var repositoryOwner = GitRepository.GetGitHubOwner();
            var repositoryName = GitRepository.GetGitHubName();

            var newRelease = new NewRelease(tagName)
            {
                Name = version,
                Draft = false,
                Prerelease = false,
                GenerateReleaseNotes = true
            };

            var release = await githubClient.Repository.Release.Create(repositoryOwner, repositoryName, newRelease);
            Log.Information("Release created: {ReleaseUrl}", release.HtmlUrl);

            // Upload the extension package as an asset. The .vsext package is a zip file too.
            foreach (var extensionPackagePath in ExtensionPackageDirectory.GetFiles())
            {
                using var extensionPackageStream = File.OpenRead(extensionPackagePath);
                var extensionAssetUpload = new ReleaseAssetUpload
                {
                    FileName = extensionPackagePath.Name,
                    ContentType = "application/zip",
                    RawData = extensionPackageStream
                };

                var extensionAsset = await githubClient.Repository.Release.UploadAsset(release, extensionAssetUpload);
                Log.Information("Extension asset uploaded: {AssetUrl}", extensionAsset.BrowserDownloadUrl);
            }

            // Upload the plugin zip as an asset
            using var pluginZipStream = File.OpenRead(PluginZipPath);
            var pluginAssetUpload = new ReleaseAssetUpload
            {
                FileName = PluginZipPath.Name,
                ContentType = "application/zip",
                RawData = pluginZipStream
            };

            var pluginAsset = await githubClient.Repository.Release.UploadAsset(release, pluginAssetUpload);
            Log.Information("Plugin asset uploaded: {AssetUrl}", pluginAsset.BrowserDownloadUrl);

            // Upload the example configuration as a separate asset. The extension package and the plugin zip do not
            // contain it, because the configuration must be in the vatSys profile.
            var configFile = RootDirectory / "Maestro.yaml";
            using var configStream = File.OpenRead(configFile);
            var configAssetUpload = new ReleaseAssetUpload
            {
                FileName = configFile.Name,
                ContentType = "application/yaml",
                RawData = configStream
            };

            var configAsset = await githubClient.Repository.Release.UploadAsset(release, configAssetUpload);
            Log.Information("Configuration asset uploaded: {AssetUrl}", configAsset.BrowserDownloadUrl);

            // Upload the server zip as an asset
            using var serverZipStream = File.OpenRead(ServerZipPath);
            var serverAssetUpload = new ReleaseAssetUpload
            {
                FileName = ServerZipPath.Name,
                ContentType = "application/zip",
                RawData = serverZipStream
            };

            var serverAsset = await githubClient.Repository.Release.UploadAsset(release, serverAssetUpload);
            Log.Information("Server asset uploaded: {AssetUrl}", serverAsset.BrowserDownloadUrl);

            // Upload a tools zip per platform
            foreach (var rid in ToolsRuntimeIdentifiers)
            {
                var toolsZipPath = ToolsZipPath(rid);
                using var toolsZipStream = File.OpenRead(toolsZipPath);
                var toolsAssetUpload = new ReleaseAssetUpload
                {
                    FileName = toolsZipPath.Name,
                    ContentType = "application/zip",
                    RawData = toolsZipStream
                };

                var toolsAsset = await githubClient.Repository.Release.UploadAsset(release, toolsAssetUpload);
                Log.Information("Tools asset uploaded ({RID}): {AssetUrl}", rid, toolsAsset.BrowserDownloadUrl);
            }
        });

    Target PushDockerImage => _ => _
        .Description("Builds and pushes a multi-platform Docker image to GitHub Container Registry.")
        .Requires(() => !IsLocalBuild)
        .Requires(() => Configuration == Configuration.Release)
        .Requires(() => GitHubToken)
        .Requires(() => GitRepository)
        .Executes(() =>
        {
            var version = GetSemanticVersion();
            var repositoryOwner = GitRepository.GetGitHubOwner().ToLowerInvariant();
            var imageName = $"ghcr.io/{repositoryOwner}/vmaestro";
            var tags = new[] { $"{imageName}:{version}", $"{imageName}:latest" };

            Log.Information("Logging in to GitHub Container Registry");

            DockerTasks.DockerLogin(s => s
                .SetServer("ghcr.io")
                .SetUsername(repositoryOwner)
                .SetPassword(GitHubToken));

            Log.Information("Building and pushing multi-platform Docker image {ImageName} with tags: {Tags}", imageName, string.Join(", ", tags));

            DockerTasks.DockerBuildxBuild(s => s
                .SetPath(RootDirectory)
                .SetFile(RootDirectory / "source" / "Maestro.Server" / "Dockerfile")
                .SetTag(tags)
                .SetBuildArg($"VERSION={version}")
                .SetPlatform("linux/amd64,linux/arm64")
                .EnablePush());

            Log.Information("Docker image pushed successfully");
        });

    // Do not set the assembly version in these builds. The SDK makes it from the version. If the build or the project
    // sets it, the XAML compiler adds it to the pack URIs of the views, and WPF can read the XAML of another build that
    // has the same assembly version (for example, two debug builds).

    // Builds the vatSys extension
    void CompileExtensionBuild(AbsolutePath vatSysExePath, string version)
    {
        DotNetTasks.DotNetBuild(s => s
            .SetProjectFile(PluginProjectPath)
            .SetConfiguration(Configuration)
            .SetOutputDirectory(ExtensionBuildOutputDirectory)
            .SetVersion(version)
            .SetFileVersion(GetMajorMinorPatch())
            .SetInformationalVersion(version)
            .SetProperty("VatSysExePath", vatSysExePath));
    }

    // Builds the normal vatSys plugin. The PLUGIN symbol adds the Plugin class.
    void CompilePluginBuild(AbsolutePath vatSysExePath, string version)
    {
        DotNetTasks.DotNetBuild(s => s
            .SetProjectFile(PluginProjectPath)
            .SetConfiguration(Configuration)
            .SetOutputDirectory(PluginBuildOutputDirectory)
            .SetVersion(version)
            .SetFileVersion(GetMajorMinorPatch())
            .SetInformationalVersion(version)
            .SetProperty("VatSysExePath", vatSysExePath)
            .SetProperty("BuildAsPlugin", true)
            // The plugin build has its own obj directory, so that the two builds do not use the files of each other
            .SetProperty("IntermediateOutputPath", @"obj\Plugin\"));

        // The VatSysExtensions.Hosting package copies extension.json to the output directory. The plugin build must not
        // contain it: in a vatSys plugins directory, the extension host would also load the plugin as an extension.
        (PluginBuildOutputDirectory / ExtensionBuildTasks.ManifestFileName).DeleteFile();
    }

    // Merges all the dependencies into the plugin assembly, and deletes the merged files
    void RepackAssembly(AbsolutePath outputDirectory)
    {
        var mainAssembly = outputDirectory / PluginAssemblyFileName;
        var assembliesToMerge = outputDirectory
            .GlobFiles("*.dll")
            .Except([mainAssembly])
            .ToArray();

        if (!mainAssembly.FileExists())
            throw new Exception($"Main assembly not found: {mainAssembly}");

        if (assembliesToMerge.Length == 0)
        {
            Log.Information("No assemblies found to repack, skipping");
            return;
        }

        // Do not internalize: the extension host finds the VatSysExtensions.Hosting types by their public full names
        var settings = new ILRepackSettings()
            .SetAssemblies([mainAssembly.ToString(), ..assembliesToMerge.Select(a => a.ToString())])
            .SetInternalize(false)
            .SetParallel(true)
            .SetOutput(mainAssembly.ToString())
            .SetLib(outputDirectory.ToString())  // Tell ILRepack where to find referenced assemblies
            // MessagePack.Annotations 3.x ships BCL polyfills that clash with net472 runtime and BCL polyfill DLLs
            .AddAllowDuplicate("System.Runtime.CompilerServices.AsyncMethodBuilderAttribute")
            .AddAllowDuplicate("System.Runtime.CompilerServices.CallerArgumentExpressionAttribute")
            .AddAllowDuplicate("System.Runtime.CompilerServices.CollectionBuilderAttribute")
            .AddAllowDuplicate("System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute")
            .AddAllowDuplicate("System.Runtime.CompilerServices.IsExternalInit")
            .AddAllowDuplicate("System.Runtime.CompilerServices.SkipLocalsInitAttribute")
            .AddAllowDuplicate("System.Diagnostics.CodeAnalysis.ConstantExpectedAttribute")
            .AddAllowDuplicate("System.Diagnostics.CodeAnalysis.DoesNotReturnAttribute")
            .AddAllowDuplicate("System.Diagnostics.CodeAnalysis.DoesNotReturnIfAttribute")
            .AddAllowDuplicate("System.Diagnostics.CodeAnalysis.ExperimentalAttribute")
            .AddAllowDuplicate("System.Diagnostics.CodeAnalysis.StringSyntaxAttribute")
            .AddAllowDuplicate("System.Diagnostics.CodeAnalysis.UnscopedRefAttribute")
            .AddAllowDuplicate("Microsoft.CodeAnalysis.EmbeddedAttribute");

        Log.Information("Repacking {Count} assemblies into {MainAssembly}", assembliesToMerge.Length, mainAssembly);
        foreach (var assembly in assembliesToMerge)
            Log.Information("  - {Assembly}", assembly.Name);

        ILRepackTasks.ILRepack(settings);

        // Clean up original merged DLLs
        foreach (var assembly in assembliesToMerge)
            assembly.DeleteFile();
    }

    // The parameter, or the vatSys that is installed, or a vatSys that the build downloaded before or downloads now. So
    // you do not need vatSys to build the plugin (for example, in GitHub Actions).
    async Task<AbsolutePath> GetVatSysExePath() =>
        VatSysExePath ?? await VatSysBuildTasks.FindOrDownloadVatSys();

    private string GetSemanticVersion()
    {
        var exactTag = GitTasks.Git("tag --points-at HEAD")
            .Select(o => o.Text.Trim())
            .FirstOrDefault(t => t.StartsWith("v"));

        return exactTag != null ? exactTag.TrimStart('v') : "0.0.0-local";
    }

    private string GetMajorMinorPatch() => GetSemanticVersion().Split('-')[0];
}
