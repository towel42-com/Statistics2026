using MediaBrowser.Common;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using MediaBrowser.Controller.Notifications;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Controller.Security;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Net;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Services;
using MediaBrowser.Model.Tasks;
using MediaBrowser.Controller.Entities;
using Statistics2026.Configuration;
using Statistics2026.Utilities;
using System.Net;

namespace Statistics2026.Services
{
    [Route( "/Statistics2026/set_system_config", "POST", Summary = "Set the plugin's system config" )]
    [Authenticated]
    public class SetSystemConfig : IReturnVoid
    {
        public bool checkForOOD { get; set; } = false;
        public bool trackUserWatchData { get; set; } = false;
        public bool trackActors { get; set; } = false;
        public bool trackMissingEpisodes { get; set; } = false;
        public bool trackCollections { get; set; } = false;
        public bool trackMissingMovies { get; set; } = false;
        public bool provideStreamingInfo { get; set; } = false;
    }

    public class SetSystemConfigService : BaseService
    {
        public SetSystemConfigService(
            IFileSystem fileSystem,
            ILibraryManager libraryManager,
            ILogManager logManager,
            IServerApplicationPaths serverApplicationPaths,
            IUserDataManager userDataManager,
            IUserManager userManager,
            IApplicationHost appHost,
            IJsonSerializer jsonSerializer,
            IProviderManager providerManager,
            IServerConfigurationManager configManager,
            ITaskManager taskManager,
            ISessionManager sessionManager,
            IHttpClient httpClient,
            IAuthenticationRepository authenticationRepository,
            INotificationManager notificationManager,
            ISessionContext sessionContext
        ) : base(
                fileSystem,
                libraryManager,
                logManager,
                serverApplicationPaths,
                userDataManager,
                userManager,
                appHost,
                jsonSerializer,
                providerManager,
                configManager,
                taskManager,
                sessionManager,
                httpClient,
                authenticationRepository,
                notificationManager,
                sessionContext
                )
        {
        }

        public async Task Post( SetSystemConfig request )
        {
            PluginConfiguration pluginConfig = Plugin.Instance!.Configuration;
            
            pluginConfig.configSettings.checkForOOD = request.checkForOOD;
            pluginConfig.configSettings.trackUserWatchData = request.trackUserWatchData;
            pluginConfig.configSettings.trackActors = request.trackActors;
            pluginConfig.configSettings.trackMissingEpisodes = request.trackMissingEpisodes;
            pluginConfig.configSettings.trackCollections = request.trackCollections;
            pluginConfig.configSettings.trackMissingMovies = request.trackMissingMovies;
            pluginConfig.configSettings.provideStreamingInfo = request.provideStreamingInfo;

            pluginConfig.configSettings.beenConfigured = true;

            Plugin.Instance?.UpdateConfiguration( pluginConfig );
        }
    }
}