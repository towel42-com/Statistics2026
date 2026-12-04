using Emby.Media.Common.Extensions;
using MediaBrowser.Common;
using MediaBrowser.Common.Net;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using MediaBrowser.Controller.Notifications;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Controller.Security;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Querying;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Services;
using MediaBrowser.Model.Tasks;
using Statistics2026.Responses;
using Statistics2026.Utilities;

namespace Statistics2026.Services
{
    [Route( "/Statistics2026/total_missing_movies", "GET", Summary = "Get the total number of movies missing from Collections" )]
    [Authenticated( Roles = "admin" )]
    public class GetTotalMissingMovies : IReturn<object>
    {
    }

    [Route( "/Statistics2026/total_missing_episodes", "GET", Summary = "Get the total number of episodes missing from Series" )]
    [Authenticated( Roles = "admin" )]
    public class GetTotalMissingEpisodes : IReturn<object>
    {
    }

    [Route( "/Statistics2026/series_filters", "GET", Summary = "Gets Series Filter" )]
    [Authenticated]
    public class GetSeriesFilters : TabulatorTableOptions, IReturn<QueryResult<SeriesFilterResponse>>
    {
    }

    [Route( "/Statistics2026/default_series_filters", "GET", Summary = "Gets Series Filter" )]
    [Authenticated( Roles = "admin" )]
    public class GetDefaultSeriesFilters : TabulatorTableOptions, IReturn<QueryResult<SeriesFilterResponse>>
    {
    }

    public class SetSeriesFilterBase : IReturn<object>
    {
        public string series_id { get; set; } = string.Empty;
        public bool track_series { get; set; } = false;
        public bool track_specials { get; set; } = false;
        public int min_season { get; set; } = -1;
        public int max_season { get; set; } = -1;
    }

    [Route( "/Statistics2026/set_series_filter", "POST", Summary = "Sets a Series Filter" )]
    [Authenticated]
    public class SetSeriesFilter : SetSeriesFilterBase
    {
    }

    [Route( "/Statistics2026/set_default_series_filter", "POST", Summary = "Sets a Series Filter" )]
    [Authenticated( Roles = "admin" )]
    public class SetDefaultSeriesFilter : SetSeriesFilterBase
    {
    }

    public class MissingService : BaseService
    {
        public MissingService(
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

        public Task<object> Get( GetTotalMissingMovies request )
        {
            return HelperFuncs.HandleRequestAsync( request.GetType().Name, _embyInterfaces, _CurrRequest, async ( timer, db ) =>
            {
                StatCard groupData = await db.TotalMissingMoviesAsync().ConfigureAwait( false );
                if( groupData == null )
                    return new StatCardResponse();

                object vgReponse = groupData.createStat();
                return vgReponse;
            } );
        }

        public Task<object> Get( GetTotalMissingEpisodes request )
        {
            return HelperFuncs.HandleRequestAsync( request.GetType().Name, _embyInterfaces, _CurrRequest, async ( timer, db ) =>
            {
                StatCard groupData = await db.TotalMissingEpisodesAsync().ConfigureAwait( false );
                if( groupData == null )
                    return new StatCardResponse();

                object vgReponse = groupData.createStat();
                return vgReponse;
            } );
        }

        public Task<object> Get( GetSeriesFilters request )
        {
            return HelperFuncs.HandleRequestAsync<object>( request.GetType().Name, _embyInterfaces, _CurrRequest, async ( timer, db ) =>
            {
                int startIndex = Math.Max( 0, request.StartIndex );
                int limit = ( request.Limit > 0 ) ? request.Limit : 50;

                User? user = EmbyHelperFuncs.GetCurrentUser( _CurrRequest, _embyInterfaces );
                if( user == null )
                    return new object();

                return await db.GetSeriesFiltersAsync( user, true, request ).ConfigureAwait( false );
            } );
        }

        public Task<object> Get( GetDefaultSeriesFilters request )
        {
            return HelperFuncs.HandleRequestAsync<object>( request.GetType().Name, _embyInterfaces, _CurrRequest, async ( timer, db ) =>
            {
                int startIndex = Math.Max( 0, request.StartIndex );
                int limit = ( request.Limit > 0 ) ? request.Limit : 50;

                return await db.GetSeriesFiltersAsync( null, true, request ).ConfigureAwait( false );
            } );
        }

        public async Task<object> Post( SetSeriesFilter request )
        {
            object retVal = await HelperFuncs.HandleRequestAsync( request.GetType().Name, _embyInterfaces, _CurrRequest, async ( timer, db ) =>
            {
                var seriesFilter = new SeriesFilterResponse()
                {
                    SeriesId = request.series_id,
                    TrackSeries = request.track_series,
                    TrackSpecials = request.track_specials,
                    MinSeason = request.min_season,
                    MaxSeason = request.max_season
                };

                if( seriesFilter.SeriesId.IsNullOrEmpty() )
                    return new object();

                User? user = EmbyHelperFuncs.GetCurrentUser( _CurrRequest, _embyInterfaces );
                bool aOK = await db.SaveSeriesFilterAsync( user, seriesFilter ).ConfigureAwait( false );
                if( !aOK )
                    return new object();
                return aOK;
            } ).ConfigureAwait( false );
            return retVal;
        }

        public async Task<object> Post( SetDefaultSeriesFilter request )
        {
            object retVal = await HelperFuncs.HandleRequestAsync( request.GetType().Name, _embyInterfaces, _CurrRequest, async ( timer, db ) =>
            {
                var seriesFilter = new SeriesFilterResponse()
                {
                    SeriesId = request.series_id,
                    TrackSeries = request.track_series,
                    TrackSpecials = request.track_specials,
                    MinSeason = request.min_season,
                    MaxSeason = request.max_season
                };

                if( seriesFilter.SeriesId.IsNullOrEmpty() )
                    return new object();

                bool aOK = await db.SaveSeriesFilterAsync( null, seriesFilter ).ConfigureAwait( false );
                if( !aOK )
                    return new object();
                return aOK;
            } ).ConfigureAwait( false );
            return retVal;
        }
    }
}
