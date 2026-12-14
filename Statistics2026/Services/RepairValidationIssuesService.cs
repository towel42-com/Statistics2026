using MediaBrowser.Common;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Entities.TV;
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
using Statistics2026.ScheduledTasks;
using Statistics2026.Utilities;
using static Statistics2026.Utilities.RepairValidationIssuesTracker;

namespace Statistics2026.Services
{
    [Route( "/Statistics2026/RepairValidationIssues/Start", "POST" )]
    [Authenticated( Roles = "admin" )]
    public class StartRepairValidationIssuesAction : IReturn<RepairValidationIssuesTracker.JobStatusSnapshot>
    {
    }

    [Route( "/Statistics2026/RepairValidationIssues/Status", "GET" )]
    [Authenticated( Roles = "admin" )]
    public class GetRepairValidationIssuesActionStatus : IReturn<RepairValidationIssuesTracker.JobStatusSnapshot>
    {
    }

    [Route( "/Statistics2026/RepairValidationIssues/Cancel", "POST" )]
    [Authenticated( Roles = "admin" )]
    public class CancelRepairValidationIssuesAction : IReturn<RepairValidationIssuesTracker.JobStatusSnapshot>
    {
    }

    public class RepairValidationIssuesService : BaseService
    {
        private static RepairValidationIssuesTracker Tracker => RepairValidationIssuesTracker.Instance;

        public RepairValidationIssuesService(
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

        public object Post( StartRepairValidationIssuesAction request )
        {
            return HelperFuncs.HandleRequestAsync( request.GetType().Name, _embyInterfaces, _CurrRequest, async ( timer, db ) =>
            {
                List<Episode> episodes = await db.GetEpisodesWithValidationIssuesAsync().ConfigureAwait( false );
                int total = episodes.Count();

                Tracker.TryStart( async ( ct, report ) =>
                {
                    for( int ii = 0; ii < total; ii++ )
                    {
                        ct.ThrowIfCancellationRequested();
                        Episode currEpisode = episodes[ ii ];
                        MediaInfo? info = MediaInfo.CreateMinimal( _embyInterfaces.Logger(), currEpisode );
                        if( currEpisode != null && info != null )
                        {
                            string name = info.ListDisplayName;
                            report( ( ( 1.0 * ii ) / total ) * 100.0, $"Repairing item {name} - {ii} of {total}" );
                            bool success = await EmbyHelperFuncs.RecomputeEpisodeNumbersAsync( currEpisode, name, _embyInterfaces, ct ).ConfigureAwait( false );
                            if( success )
                            {
                                MediaInfo.ClearCacheEntry( currEpisode );
                                info = MediaInfo.CreateMinimal( _embyInterfaces.Logger(), currEpisode );
                                _embyInterfaces.Logger().Debug( $"New displayName = {info.ListDisplayName}" );
                            }
                            report( ( ( ii + 1.0 ) / total ) * 100.0, $"Repairing item {name} - {ii + 1} of {total}" );
                        }
                    }
                    List<TaskDef?> tasks = [];
                    tasks.Add( TaskDef.GetTaskDef( typeof( AnalyzeMediaTask ) ) );
                    tasks.Add( TaskDef.GetTaskDef( typeof( AnalyzeMissingEpisodesTask ) ) );
                    _ = TaskDef.ExecuteSubTasksAsync( _embyInterfaces, tasks, new List<string>() { "Validation Correction" }, null, false );
                } );

                return Tracker.GetSnapshot();
            } );
        }

        public object Get( GetRepairValidationIssuesActionStatus _ )
        {
            JobStatusSnapshot retVal = Tracker.GetSnapshot();
            return retVal;
        }

        public object Post( CancelRepairValidationIssuesAction _ )
        {
            Tracker.Cancel();
            return Tracker.GetSnapshot();
        }
    }
}
