#if DEBUG
#define DEBUG_PLUGIN
#endif
using Emby.Notifications;
using MediaBrowser.Common;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Net;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Notifications;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Controller.Security;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Drawing;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Tasks;
using Statistics2026.Configuration;
using Statistics2026.Data;
using Statistics2026.ScheduledTasks;
using Statistics2026.Utilities;
using System.Text;

namespace Statistics2026
{
    public partial class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages, IHasThumbImage, IHasEmbyInterface
    {
        public EmbyInterfaces _embyInterfaces { get; }
        public readonly TableDefs _tableDefs;

        public class NotificationTypeFactory : INotificationTypeFactory
        {
            public List<NotificationTypeInfo> GetNotificationTypes( string locale )
            {
                return new List<NotificationTypeInfo>
                {
                    new NotificationTypeInfo
                    {
                        Id = $"{Constants.InternalPluginName}.EpisodeNowAvailable",
                        Name = "Episode Now Available",
                        CategoryId = $"{Constants.InternalPluginName}.{Constants.InternalPluginName}",
                        CategoryName = Constants.DescriptivePluginName,
                    }
                };
            }
        }

        public Plugin(
            IApplicationPaths applicationPaths,
            IXmlSerializer xmlSerializer,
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
            : base( applicationPaths, xmlSerializer )
        {
            Instance = this;
            Instance.ServerId = appHost.SystemId;

            _embyInterfaces = new EmbyInterfaces()
            {
                _logger = logManager.GetLogger( $"{Constants.InternalPluginName} - Plugin" ),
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
            _tableDefs = new TableDefs( _embyInterfaces );
            _UserStore = new UserConfigStore( _embyInterfaces );

            HelperFuncs.PreDebugRun( _embyInterfaces );

            _tableDefs = new TableDefs( _embyInterfaces );
        }

        public IEnumerable<PluginPageInfo> GetPages()
        {
            List<PluginPageInfo> generatedPages = GeneratePages();

            //if( !_beenValidated )
            //{
            //    //EmbyHelperFuncs.validatePluginResourcePages( generatedPages, isPathAllowed, this, GetType().Namespace, "Statistics", _embyInterfaces );
            //    _beenValidated = true;
            //}

            return generatedPages;
        }

        public List<PluginPageInfo> GeneratePages()
        {
            List<string> resourcePaths = this.GetType().Assembly.GetManifestResourceNames().ToList();

            List<PluginPageInfo> retVal = [];

            StringBuilder builder = new();
            if( Plugin.Instance!.Configuration.configSettings.beenConfigured == false )
            {
                builder.AppendLine( "The plugin has not been configured, therefore ONLY the setup page will be loaded, and only as a main config page" );
            }

            foreach( string resourcePath in resourcePaths )
            {
                PageCreator pageCreator = new( Constants.InternalPluginName, resourcePath );
                ( PluginPageInfo? currPage, bool isMainConfigPage ) = pageCreator.CreatePage();
                builder.Append( pageCreator.StringBuilder );

                if( currPage == null )
                    continue;

                if( isMainConfigPage )
                    retVal.Insert( 0, currPage );
                else
                    retVal.Add( currPage! );
            }
            _embyInterfaces.Logger().LogMultiline( $"Adding Embedded Files/Pages:", LogSeverity.Debug, builder );

            return retVal;
        }

        public override Guid Id => new( "23ADB024-F759-438F-B9A7-D5912A75596C" );

        private static bool _beenValidated { get; set; } = false;
        public static Plugin? Instance { get; private set; } = null;
        public static string StaticName = "Statistics 2026";

        private string? _serverId { get; set; } = null;

        private static readonly object _pluginPadlock = new();

        public string? ServerId
        {
            get => _serverId;
            set
            {
                if( _serverId != null )
                    return;
                _serverId = value;
            }
        } // set when a embyInterfaces is constructed

        public override string Name => StaticName;
        public override string ConfigurationFileName => $"{Constants.InternalPluginName}.xml";

        public override string Description => "Get the statistics for your media collection";

        public Stream GetThumbImage()
        {
            Type type = GetType();
            return type.Assembly.GetManifestResourceStream( type.Namespace + ".Resources.thumb.png" );
        }

        public ImageFormat ThumbImageFormat => ImageFormat.Png;

        public override void UpdateConfiguration( BasePluginConfiguration configuration )
        {
            PluginConfiguration currConfig = Configuration;
            base.UpdateConfiguration( configuration );
            _ = UpdateConfigurationAsync( currConfig, configuration as PluginConfiguration );
        }

        private static readonly SemaphoreSlim _updateConfigSemaphore = new SemaphoreSlim( 1, 1 );
        private async Task UpdateConfigurationAsync( PluginConfiguration oldConfig, PluginConfiguration? newConfig )
        {
            if( newConfig == null )
                return;

            if( _embyInterfaces == null )
                return;

            await _updateConfigSemaphore.WaitAsync().ConfigureAwait( false );
            try
            {
                MovieSettings prevMovieSettings = oldConfig.movieSettings;
                TVSettings prevTVSettings = oldConfig.tvSettings;

                bool isConfiguredChanged = ( newConfig.configSettings != oldConfig.configSettings );
                bool movieSettingsChanged = ( !newConfig.movieSettings.AnalysisEquals( prevMovieSettings ) );
                bool tvSettingsChanged = ( !newConfig.tvSettings.AnalysisEquals( prevTVSettings ) );
                bool resetPlayCount = oldConfig.systemSettings.resetPlayCount;
                bool playCountDivider = ( oldConfig.systemSettings.playCountDivider != newConfig.systemSettings.playCountDivider );
                bool resetDBState = oldConfig.systemSettings.resetDBState != newConfig.systemSettings.resetDBState;

                bool needsRun = isConfiguredChanged || tvSettingsChanged || movieSettingsChanged || resetPlayCount || playCountDivider;

                if( !needsRun && resetDBState )
                {
                    Debouncer debouncer = new Debouncer();
                    debouncer.RunLater( 500, async ( cancellationToken ) =>
                            {
                                Statistics2026DB db = await Statistics2026DB.GetInstanceAsync( _embyInterfaces, null, "ResetDBState" ).ConfigureAwait( false );
                                Configuration.systemSettings.resetDBState = false;
                                Plugin.Instance?.UpdateConfiguration( Configuration );
                                return false;
                            } );
                    return;
                }

                if( needsRun )
                {
                    Debouncer debouncer = new Debouncer();
                    debouncer.RunLater( 500, async ( cancellationToken ) =>
                    {
                        List<Type> taskTypes = [];
                        if( isConfiguredChanged )
                        {
                            taskTypes.Add( typeof( RunAllTasksTask ) );
                        }
                        else
                        {
                            if( tvSettingsChanged )
                            {
                                taskTypes.Add( typeof( AnalyzeMissingEpisodesTask ) );
                            }

                            if( movieSettingsChanged )
                            {
                                taskTypes.Add( typeof( AnalyzeMissingMoviesTask ) );
                            }

                            if( resetPlayCount || playCountDivider )
                            {
                                taskTypes.Add( typeof( AnalyzeWatchedMediaDataTask ) );
                            }
                        }

                        if( TaskDef.IsStatistics2026TaskRunning( _embyInterfaces, false ) )
                            return true;

                        await TaskDef.ExecuteSubTasksAsync( _embyInterfaces, taskTypes, [ "ConfigUpdated" ], cancellationToken, false ).ConfigureAwait( false );
                        return false;
                    } );
                }
            }
            finally
            {
                _updateConfigSemaphore.Release();
            }
        }
    }
}
