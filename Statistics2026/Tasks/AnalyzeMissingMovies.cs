using MediaBrowser.Common;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Notifications;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Controller.Security;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Tasks;
using Statistics2026.Data;
using Statistics2026.Utilities;

namespace Statistics2026.ScheduledTasks
{
    public class AnalyzeMissingMoviesTask : IStatistics2026ScheduledTask
    {
        public EmbyInterfaces _embyInterfaces { get; }

        public AnalyzeMissingMoviesTask(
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
            INotificationManager notificationManager
            )
        {
            _embyInterfaces = new EmbyInterfaces()
            {
                _logger = logManager.GetLogger( "Statistics2026 - AnalyzeMissingMoviesTask" ),
                _appHost = appHost,
                _authenticationRepository = authenticationRepository,
                _fileSystem = fileSystem,
                _httpClient = httpClient,
                _jsonSerializer = jsonSerializer,
                _libraryManager = libraryManager,
                _logManager = logManager,
                _notificationManager = notificationManager,
                _providerManager = providerManager,
                _serverApplicationPaths = serverApplicationPaths,
                _configManager = configManager,
                _sessionManager = sessionManager,
                _taskManager = taskManager,
                _userDataManager = userDataManager,
                _userManager = userManager,
                _sessionContext = null
            };
            this.Name = TaskDef.GetTaskName( this.GetType() );
            this.Description = TaskDef.GetTaskDescription( this.GetType() );
        }

        public string Name { get; private set; } = "";
        public string Description { get; private set; } = "";
        public List<string> ReasonsForExecute { get; set; } = TaskDef.DefaultTaskReasons;

        string IScheduledTask.Key => "Statistics2026_Pages_MissingMoviesTask";

        string IScheduledTask.Category => "Statistics 2026";

        async Task IScheduledTask.Execute( CancellationToken cancellationToken, IProgress<double> progress )
        {
            if( Plugin.Instance!.Configuration.configSettings.beenConfigured == false )
            {
                _embyInterfaces.Logger().Debug( "Statistics 2026 has not been configured" );
                return;
            }

            if( Plugin.Instance!.Configuration.configSettings.trackCollections == false )
            {
                _embyInterfaces.Logger().Debug( "Tracking Collections is not enabled" );
                return;
            }

            if( Plugin.Instance!.Configuration.configSettings.trackMissingMovies == false )
            {
                _embyInterfaces.Logger().Debug( "Tracking Missing Movies is not enabled" );
                return;
            }

            MemoryUsage memoryReport = await MemoryUsage.RunAndReportMemoryAsync(
                async () =>
                {
                    if( TaskDef.IsStatistics2026TaskRunning( _embyInterfaces, GetType(), true ) )
                    {
                        throw new Exception( "Statistics 2026 task is running" );
                    }

                    string taskName = "Analyze Missing Movies";
                    _embyInterfaces.Logger().Info( $"Starting Statistics 2026 {taskName} task" );

                    Statistics2026DB db = await Statistics2026DB.GetInstanceAsync( _embyInterfaces, null, GetType().Name ).ConfigureAwait( false );
                    await using( db.ConfigureAwait( false ) )
                    {
                        await db.InitializeAsync( this, cancellationToken, progress ).ConfigureAwait( false );
                        await db.ClearLastUpdatedAsync( Statistics2026DB.EAction.MissingMoviesAnalysis ).ConfigureAwait( false );

                        long runtimeMS = 0;
                        using( var timer = new AutoTimer( $"Analyzing Missing", _embyInterfaces.Logger() ) )
                        {
                            try
                            {
                                await db.AnalyzeMissingMoviesTaskImplAsync().ConfigureAwait( false );
                                runtimeMS = timer.ElapsedMilliseconds();
                            }
                            catch( Exception ex )
                            {
                                _embyInterfaces.Logger().ErrorException( $"Problem running '{( (IScheduledTask)this ).Name}", ex );
                            }
                        }

                        cancellationToken.ThrowIfCancellationRequested();

                        HelperFuncs.RunTimeSummary( runtimeMS, taskName, _embyInterfaces );
                        await db.SetLastUpdatedAsync( Statistics2026DB.EAction.MissingMoviesAnalysis, ReasonsForExecute, runtimeMS ).ConfigureAwait( false );

                        db.ResetCancellationToken();
                    }
                } ).ConfigureAwait( false );
            memoryReport.Report( _embyInterfaces.Logger(), GetType().Name, LogSeverity.Info );
        }

        IEnumerable<TaskTriggerInfo> IScheduledTask.GetDefaultTriggers()
        {
            return Array.Empty<TaskTriggerInfo>();
        }
    }
}