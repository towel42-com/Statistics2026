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
    [Route( "/Statistics2026/get_user_config", "GET", Summary = "Get the pluging config for the current user" )]
    [Authenticated]
    public class GetUserConfig : IReturn<UserConfig>
    {
    }

    [Route( "/Statistics2026/set_user_config", "POST", Summary = "Set the pluging config for the current user" )]
    [Authenticated]
    public class SetUserConfig : UserConfig, IReturnVoid
    {
    }

    public class UserConfigService : BaseService
    {
        public UserConfigService(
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

        public object Get( GetUserConfig _ )
        {
            User? user = EmbyHelperFuncs.GetCurrentUser( _CurrRequest, _embyInterfaces );
            if( user == null )
            {
                return new object();
            }
            PluginConfiguration config = Plugin.Instance!.Configuration;

            UserConfig userConfig = config.ConfigForUser( user! );

            return userConfig ?? new object();
        }

        public void Post( SetUserConfig request )
        {
            User? user = EmbyHelperFuncs.GetCurrentUser( _CurrRequest, _embyInterfaces );
            if( user == null )
            {
                return;
            }

            PluginConfiguration config = Plugin.Instance!.Configuration;

            UserConfig targetConfig = config.ConfigForUser( user );
            targetConfig.CopyData( request );

            config.SetConfigForUser( user, targetConfig );

            Plugin.Instance.SaveConfiguration();
        }
    }
}