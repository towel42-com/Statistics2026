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
using Statistics2026.Features;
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
                        Id = "Statistics20206.EpisodeNowAvailable",
                        Name = "Episode Now Available",
                        CategoryId = "Statistics20206.Statistics2026",
                        CategoryName = "Statistics 2026",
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
                _logger = logManager.GetLogger( "Statistics2026 - Plugin" ),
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
            string prefix = GetType().Namespace;

            HashSet<string> knownPagePrefixes = new HashSet<string>()
            {
                $"Statistics.Resources",
                $"Statistics.Pages",
                $"{prefix}.Resources",
                $"{prefix}.Pages",
                $"tabulator"
            };

            HashSet<string> mainMenuPages = new HashSet<string>() { $"{prefix}_Pages_AdminPages_System_SystemSummary" };

            Dictionary<string, (string menuSection, string displayName)> userPages = new Dictionary<string, (string menuSection, string displayName)>()
            {
                { $"{prefix}_Pages_UserPages_UserSummary", ("User Statistics", "Statistics 2026") },
                { $"{prefix}_Pages_UserPages_MovieSummary", ("User Statistics", "Movie Summary") },
                { $"{prefix}_Pages_UserPages_CollectionsTable", ("User Statistics", "Collections") },
                { $"{prefix}_Pages_UserPages_MovieTable", ("User Statistics", "Movies") },
                { $"{prefix}_Pages_UserPages_TVSummary", ("User Statistics", "TV Summary") },
                { $"{prefix}_Pages_UserPages_SeriesTable", ("User Statistics", "Series") },
                { $"{prefix}_Pages_UserPages_EpisodeTable", ("User Statistics", "Episodes") },
                { $"{prefix}_Pages_UserPages_TVSeriesProgress", ("User Statistics", "TV Progress") },
                { $"{prefix}_Pages_UserPages_UserReportSettings", ("User Statistics", "Settings") }
            };

            HashSet<string> userMenuPages = new HashSet<string>()
            {
                $"{prefix}_Pages_UserPages_UserSummary"
            };

            HashSet<string> allowedFilesAndExtensions = new HashSet<string>()
            {
                ".css",
                ".js",
                ".html",
            };

            bool isPathAllowed( string path )
            {
                int maxNumSeparators = 1;
                foreach( string currPrefix in knownPagePrefixes )
                {
                    int currNum = currPrefix.Count( c => c == '.' );
                    maxNumSeparators = Math.Max( maxNumSeparators, currNum );
                }

                bool isKnownPath( string path, int maxNumSeparators )
                {
                    int separatorCount = 0;
                    int pos = 0;
                    while( separatorCount < maxNumSeparators )
                    {
                        pos = path.IndexOf( '.', pos + 1 );
                        if( pos == -1 )
                            break;
                        string currPrefix = path.Substring( 0, pos );
                        if( knownPagePrefixes.Contains( currPrefix ) )
                            return true;
                        separatorCount++;
                    }
                    return false;
                }

                string ext = Path.GetExtension( path );
                if( !allowedFilesAndExtensions.Contains( path ) && !allowedFilesAndExtensions.Contains( ext ) )
                {
                    return false;
                }

                if( !isKnownPath( path, maxNumSeparators + 1 ) )
                {
                    return false;
                }

                return true;
            }

            List<PluginPageInfo> generatedPages = GeneratePages( isPathAllowed, mainMenuPages, userPages, userMenuPages );

            if( !_beenValidated )
            {
                EmbyHelperFuncs.validatePluginResourcePages( generatedPages, isPathAllowed, this, GetType().Namespace, "Statistics", _embyInterfaces );
                _beenValidated = true;
            }

            return generatedPages;
        }

        public List<PluginPageInfo> GeneratePages( Func<string, bool> isAllowedPath, HashSet<string> mainMenuPages, Dictionary<string, (string menuSection, string displayName)> userPages, HashSet<string> userMenuPages )
        {
            string ns = this.GetType().Namespace;
            string[] resourcePaths = this.GetType().Assembly.GetManifestResourceNames();

            List<PluginPageInfo> retVal = [];

            StringBuilder builder = new();
            foreach( string path in resourcePaths )
            {
                if( !isAllowedPath( path ) )
                {
                    builder.AppendLine( $"Skipping embedded file: {path}" );
                    continue;
                }

                string pageName = EmbyHelperFuncs.GetExpectedNameForResourcePath( path, ns, "Statistics" );
                string resourcePath = path;
                builder.AppendLine( $"Adding Embedded File/Page: {path} - {pageName} - {resourcePath}" );
                PluginPageInfo currPage = new PluginPageInfo()
                {
                    Name = pageName,
                    EmbeddedResourcePath = resourcePath,
                    FeatureId = Feature.StaticId
                };

                bool hasAttribute = false;

                void addAttribute( string attributeName )
                {
                    if( !hasAttribute )
                        builder.Append( "    Attributes: " );
                    else
                        builder.Append( ", " );
                    hasAttribute = true;
                    builder.Append( attributeName );
                }

                currPage.EnableInMainMenu = false;
                currPage.IsMainConfigPage = false;
                if( mainMenuPages.Contains( pageName ) )
                {
                    currPage.EnableInMainMenu = true;
                    currPage.IsMainConfigPage = true;
                    addAttribute( "Menu Page" );
                }

                if( userPages.TryGetValue( pageName, out (string menuSection, string displayName) pageInfo ) )
                {
                    //currPage.MenuSection = pageInfo.menuSection;
                    currPage.DisplayName = pageInfo.displayName;
                    currPage.FeatureId = Feature.StaticId;
                    addAttribute( "User Page" );
                }

                if( userMenuPages.Contains( pageName ) )
                {
                    currPage.EnableInUserMenu = true;
                    currPage.IsMainConfigPage = true;
                    addAttribute( "User Menu Page" );
                }
                if ( hasAttribute )
                    builder.AppendLine();
                retVal.Add( currPage );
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
        public override string ConfigurationFileName => "Statistics2026.xml";

        public override string Description => "Get the statistics for your media collection";

        public Stream GetThumbImage()
        {
            Type type = GetType();
            return type.Assembly.GetManifestResourceStream( "Statistics.Resources.thumb.png" );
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

                bool movieSettingsChanged = ( !newConfig.movieSettings.AnalysisEquals( prevMovieSettings ) );
                bool tvSettingsChanged = ( !newConfig.tvSettings.AnalysisEquals( prevTVSettings ) );
                bool resetPlayCount = oldConfig.systemSettings.resetPlayCount;
                bool playCountDivider = ( oldConfig.systemSettings.playCountDivider != newConfig.systemSettings.playCountDivider );
                bool resetDBState = oldConfig.systemSettings.resetDBState != newConfig.systemSettings.resetDBState;

                bool needsRun = tvSettingsChanged || movieSettingsChanged || resetPlayCount || playCountDivider;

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
