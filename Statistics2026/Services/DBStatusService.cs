using MediaBrowser.Common;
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
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Services;
using MediaBrowser.Model.Tasks;
using Statistics2026.Data;
using Statistics2026.Responses;
using Statistics2026.Utilities;
using System.Net.Http.Headers;

namespace Statistics2026.Services
{
    [Route( "/Statistics2026/database_status", "GET" )]
    [Authenticated]
    public class GetDatabaseStatus : IReturn<GetDatabaseStatusReponse>
    {
    }

    public class DBStatusService : BaseService
    {
        public DBStatusService(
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

        public Task<object> Get( GetDatabaseStatus request )
        {
            return HelperFuncs.HandleRequestAsync<object>( request.GetType().Name, _embyInterfaces, async ( timer ) =>
            {
                GetDatabaseStatusReponse retVal;
                if( Plugin.Instance == null )
                    retVal = new GetDatabaseStatusReponse();
                else
                {
                    if ( !Plugin.Instance.DBStateInitialized() )
                    {
                        Statistics2026DB db = await Statistics2026DB.GetInstanceAsync( _embyInterfaces, null, "DBStatusService" ).ConfigureAwait( false );
                    }
                    retVal = new GetDatabaseStatusReponse( Plugin.Instance.Configuration, _embyInterfaces );
                }

                return retVal;
            } );
        }
    }
}
