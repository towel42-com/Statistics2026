//#if DEBUG
//#define DEBUG_PLUGIN
//#endif

using MediaBrowser.Common;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Notifications;
using MediaBrowser.Controller.Plugins;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Controller.Security;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Events;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Tasks;
using Statistics2026.Configuration;
using Statistics2026.Data;
using Statistics2026.ScheduledTasks;
using Statistics2026.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;

namespace Statistics2026.EventMonitorEntryPoints
{
    public class StartupCheckForOODEntryPoint : IServerEntryPoint, IHasEmbyInterface
    {
        public EmbyInterfaces _embyInterfaces { get; }
        private readonly System.Timers.Timer _debounceTimer;

        public StartupCheckForOODEntryPoint(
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
                _logger = logManager.GetLogger( "Statistics2026 - StartupCheckForOODEntryPoint" ),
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
            _debounceTimer = new System.Timers.Timer( 10000 );
            _debounceTimer.AutoReset = false;
            _debounceTimer.Elapsed +=
                async ( sender, e ) =>
            {
                try
                {
                    _embyInterfaces.Logger().Info( $"Startup Timer Expired" );
#if !DEBUG_PLUGIN
                    await HelperFuncs.CheckForOODAsync( _embyInterfaces, new List<string>() { "Startup" }, GetType(), true ).ConfigureAwait( false );
#else
                    _embyInterfaces.Logger().Info( $"Skipping running CheckForOODAsync in NON DEBUG_PLUGIN mode " );
#endif
                }
                catch( Exception ex )
                {
                    _embyInterfaces.Logger().ErrorException( "Error checking OOD in startup", ex );
                }
                _debounceTimer.Stop();
            };
            _debounceTimer.Start();
        }

        private static PluginConfiguration? PluginConfiguration => Plugin.Instance?.Configuration ?? null;

        public void Run()
        {
        }

        public void Dispose()
        {
            _debounceTimer.Dispose();
        }

        [SuppressMessage( "Style", "IDE1006:Naming Styles", Justification = "Event handler cannot return Task" )]
        private async void OnTimerElapsed( object sender, ElapsedEventArgs e )
        {
        }
    }
}