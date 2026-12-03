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
    public class ItemAddedMonitorEntryPoint : IServerEntryPoint, IHasEmbyInterface
    {
        public EmbyInterfaces _embyInterfaces { get; }
        private readonly System.Timers.Timer _debounceTimer;
        private List<string> Reasons = [];

        public ItemAddedMonitorEntryPoint(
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
                _logger = logManager.GetLogger( "Statistics2026 - ItemAddedMonitorEntryPoint" ),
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
            _debounceTimer = new System.Timers.Timer( 30000 );
            _debounceTimer.AutoReset = false;
            _debounceTimer.Elapsed += OnTimerElapsed;
        }

        private static PluginConfiguration? PluginConfiguration => Plugin.Instance?.Configuration ?? null;

        public void Run()
        {
            _embyInterfaces.LibraryManager().ItemAdded += OnItemAdded;
            _embyInterfaces.UserManager().UserCreated += OnUserCreated;
            _embyInterfaces.UserManager().UserDeleted += OnUserDeleted;
        }

        public void Dispose()
        {
            _embyInterfaces.LibraryManager().ItemAdded -= OnItemAdded;
            _embyInterfaces.UserManager().UserCreated -= OnUserCreated;
            _embyInterfaces.UserManager().UserDeleted -= OnUserDeleted;
            _debounceTimer.Dispose();
        }

        private void OnItemAdded( object sender, ItemChangeEventArgs e )
        {
            if( e.Item == null )
                return;
            string enabledStr = _debounceTimer.Enabled ? "Enabled" : "NOT Enabled";
            _embyInterfaces.Logger().Debug( $"Notification of item added: Timer currently {enabledStr}" );
            Reasons.Add( "Item Added" );
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }

        private void OnUserCreated( object sender, GenericEventArgs<User> e )
        {
            if( e.Argument == null )
                return;

            string enabledStr = _debounceTimer.Enabled ? "Enabled" : "NOT Enabled";
            _embyInterfaces.Logger().Debug( $"Notification of user added: Timer currently {enabledStr}" );
            Reasons.Add( "User Added" );
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }

        [SuppressMessage( "Style", "IDE1006:Naming Styles", Justification = "Event handler cannot return Task" )]
        private async void OnUserDeleted( object sender, GenericEventArgs<User> e )
        {
            if( e.Argument == null || Plugin.Instance is null )
                return;

            string enabledStr = _debounceTimer.Enabled ? "Enabled" : "NOT Enabled";
            _embyInterfaces.Logger().Debug( $"Notification of user deleted: Timer currently {enabledStr}" );
            await Plugin.Instance!.DeleteConfigForUserAsync( e.Argument ).ConfigureAwait( false );
            Reasons.Add( "User Deleted" );
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }
        
        [ SuppressMessage( "Style", "IDE1006:Naming Styles", Justification = "Event handler cannot return Task" )]
        private async void OnTimerElapsed( object sender, ElapsedEventArgs e )
        {
            _embyInterfaces.Logger().Debug( $"Timer Expired" );
            await HelperFuncs.CheckForOODAsync( _embyInterfaces, Reasons, GetType(), false ).ConfigureAwait( false );
            Reasons.Clear();
            _debounceTimer.Stop();
        }
    }
}