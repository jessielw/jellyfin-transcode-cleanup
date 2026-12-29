using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.TranscodeCleanup;

public sealed class Settings : BasePluginConfiguration
{
    /// <summary>Off: only log what would be deleted.</summary>
    public bool DeleteFiles { get; set; }

    public int SilentMinutes { get; set; } = 10;
}

public sealed class Plugin : BasePlugin<Settings>, IHasWebPages
{
    public Plugin(IApplicationPaths paths, IXmlSerializer xml) : base(paths, xml) => Instance = this;

    public static Plugin? Instance { get; private set; }

    public override string Name => "Transcode Cleanup";

    public override string Description => "Deletes finished transcodes whose player has disappeared.";

    public override Guid Id => Guid.Parse("c1b7a0c4-3f0e-4d0b-8f43-6a4c1a0d92e7");

    public IEnumerable<PluginPageInfo> GetPages() => [new PluginPageInfo { Name = Name, EmbeddedResourcePath = "config.html" }];
}

public sealed class Services : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
        => serviceCollection.AddHostedService<CleanupService>();
}
