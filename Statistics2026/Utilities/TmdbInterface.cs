#if DEBUG
#define DEBUG_PLUGIN
//#define DEBUG_DB
#endif

global using AddStreamingProvidersInfo = (
    System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<int, string>> allProviders,
    System.Collections.Generic.List<Statistics2026.Utilities.SQLCmdDef> addProviderCmds
    );
using MediaBrowser.Common.Net;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Serialization;
using ServiceStack;
using Statistics2026.Secrets;
using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.Serialization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Web;

namespace Statistics2026.Utilities
{
    public class TmdbInterface
    {
        private readonly EmbyInterfaces? _embyInterfaces = null;
        public readonly CancellationToken? _cancellationToken = null;

        public TmdbInterface()
        {
            if( Plugin.Instance == null )
                throw new ArgumentNullException( "Plugin.Instance can not be null" );
            _embyInterfaces = Plugin.Instance._embyInterfaces;
        }

        public static async Task<TmdbInterface> CreateAsync( EmbyInterfaces? embyInterfaces, CancellationToken? cancellationToken = null )
        {
            var retVal = new TmdbInterface( embyInterfaces, cancellationToken );
            retVal.CheckIsValidWithThrow();

            await retVal.LoginAsync().ConfigureAwait( false );

            return retVal;
        }

        private TmdbInterface( EmbyInterfaces? embyInterfaces, CancellationToken? cancellationToken = null )
        {
            _embyInterfaces = embyInterfaces;
            _cancellationToken = cancellationToken;
        }

        [MemberNotNullWhen( true, nameof( _embyInterfaces ) )]
        private bool _CheckIsValid( ref List<string> msgs )
        {
            if( _embyInterfaces == null )
            {
                msgs.Add( "_embyInterfaces is null" );
            }
            else
            {
                _embyInterfaces.CheckIsValid( ref msgs );
            }

            if( Plugin.Instance == null )
            {
                msgs.Add( "Plugin.Instance is null" );
            }

            return msgs.Count == 0;
        }

        [MemberNotNullWhen( true, nameof( _embyInterfaces ) )]
        private bool CheckIsValid()
        {
            List<string> msgs = [];
            if( !_CheckIsValid( ref msgs ) )
            {
                foreach( string msg in msgs )
                {
                    _embyInterfaces?.Logger().Error( msg );
                }
                return false;
            }
            return true;
        }

        [MemberNotNull( nameof( _embyInterfaces ) )]
        private bool CheckIsValidWithThrow()
        {
            List<string> msgs = [];
            if( !_CheckIsValid( ref msgs ) )
            {
                throw new ArgumentNullException( msgs.Join( "\n" ) );
            }
            return true;
        }

        private async Task LoginAsync()
        {
            if( !CheckIsValid() )
                return;

            var builder = new UriBuilder
            {
                Scheme = "https",
                Host = "api.themoviedb.org",
                Path = "/3/configuration",
                Query = $"api_key={TheMovieDB.getApiKeyV3()}"
            };

            string url = builder.Uri.ToString();
            HttpRequestOptions options = HelperFuncs.getRequestOptions( url, _cancellationToken );

            _ = await _embyInterfaces.HttpClient().GetResponse( options ).ConfigureAwait( false );
            _cancellationToken?.ThrowIfCancellationRequested();
        }

        public async Task<TmdbCollection?> GetRemoteCollectionMembersAsync( string tmdbId, int numDaysToAdd, string language = "en-US" )
        {
            if( string.IsNullOrEmpty( tmdbId ) )
                return null;

            if( !CheckIsValid() )
                return null;

            //string url = $"https://themoviedb.org/{tmdbCollectionId}?api_key={kApiKeyV3}&language={language}";
            var builder = new UriBuilder
            {
                Scheme = "https",
                Host = "api.themoviedb.org",
                Path = $"/3/collection/{tmdbId}"
            };

            NameValueCollection query = HttpUtility.ParseQueryString( builder.Query );
            query[ "api_key" ] = TheMovieDB.getApiKeyV3();
            query[ "language" ] = language;
            builder.Query = query.ToString();

            string url = builder.Uri.ToString();
            HttpRequestOptions options = HelperFuncs.getRequestOptions( url, _cancellationToken );

            using( HttpResponseInfo response = await _embyInterfaces.HttpClient().GetResponse( options ).ConfigureAwait( false ) )
            {
                string text = HelperFuncs.StreamToString( response.Content );

                TmdbCollection? collection = _embyInterfaces.JsonSerializer().DeserializeFromString<TmdbCollection>( text );
                if( collection == null )
                    return collection;

                DateTimeOffset lastDayToCountTowardsCollection = DateTimeOffset.UtcNow.AddDays( numDaysToAdd );
                collection.RemoveFutureMovies( lastDayToCountTowardsCollection );

                for( int ii = 0; ii < collection.Movies.Count; ++ii )
                {
                    _cancellationToken?.ThrowIfCancellationRequested();
                    TmdbMovie movie = collection.Movies[ ii ];
                    if( movie == null )
                        continue;

                    if( movie.ReleaseDate == null )
                        continue;

                    if( movie.ReleaseDate > lastDayToCountTowardsCollection )
                        continue;

                    try
                    {
                        collection.Movies[ ii ] = await GetMovieStudiosAsync( movie ).ConfigureAwait( false );
                    }
                    catch( Exception )
                    {
                        continue;
                    }
                }
                _cancellationToken?.ThrowIfCancellationRequested();
                return collection ?? null;
            }
        }

        public async Task<TmdbMovie> GetMovieStudiosAsync( TmdbMovie movie, string language = "en-US" )
        {
            if( !CheckIsValid() )
                return movie;

            var builder = new UriBuilder
            {
                Scheme = "https",
                Host = "api.themoviedb.org",
                Path = $"/3/movie/{movie.Id}"
            };

            NameValueCollection query = HttpUtility.ParseQueryString( builder.Query );
            query[ "api_key" ] = TheMovieDB.getApiKeyV3();
            query[ "language" ] = language;
            query[ "append_to_response" ] = "watch/providers,release_dates";
            builder.Query = query.ToString();

            string url = builder.Uri.ToString();
            HttpRequestOptions options = HelperFuncs.getRequestOptions( url, _cancellationToken );

            using( HttpResponseInfo response = await _embyInterfaces.HttpClient().GetResponse( options ).ConfigureAwait( false ) )
            {
                string text = HelperFuncs.StreamToString( response.Content );

                TmdbMovie retVal = _embyInterfaces.JsonSerializer().DeserializeFromString<TmdbMovie>( text );
                _cancellationToken?.ThrowIfCancellationRequested();
                if( retVal == null )
                    return movie;
                movie = retVal;
            }
            return movie;
        }

        public async Task<TmdbSeries?> GetRemoteSeriesAsync( string tmdbId, string language = "en-US" )
        {
            TmdbSeries? retVal = null;
            if( string.IsNullOrEmpty( tmdbId ) )
                return retVal;

            if( !CheckIsValid() )
                return null;

            //string url = $"https://themoviedb.org/{tmdbCollectionId}?api_key={kApiKeyV3}&language={language}";
            var builder = new UriBuilder
            {
                Scheme = "https",
                Host = "api.themoviedb.org",
                Path = $"/3/tv/{tmdbId}"
            };

            NameValueCollection query = HttpUtility.ParseQueryString( builder.Query );
            query[ "api_key" ] = TheMovieDB.getApiKeyV3();
            query[ "language" ] = language;
            builder.Query = query.ToString();

            string url = builder.Uri.ToString();
            HttpRequestOptions options = HelperFuncs.getRequestOptions( url, _cancellationToken );

            using( HttpResponseInfo response = await _embyInterfaces.HttpClient().GetResponse( options ).ConfigureAwait( false ) )
            {
                string text = HelperFuncs.StreamToString( response.Content );
                TmdbSeries series = _embyInterfaces.JsonSerializer().DeserializeFromString<TmdbSeries>( text );
                if( series == null )
                    return retVal;
                if( series.Seasons != null && series.Seasons.Count > 0 )
                {
                    List<TmdbSeason> seasons = [];
                    foreach( TmdbSeason season in series.Seasons )
                    {
                        _cancellationToken?.ThrowIfCancellationRequested();
                        if( season == null )
                            continue;
                        seasons.Add( season );
                        if( seasons.Count == 20 )
                        {
                            retVal = await GetRemoteEpisodesAsync( retVal, seasons, tmdbId ).ConfigureAwait( false );
                            seasons.Clear();
                        }
                    }

                    if( seasons.Count > 0 )
                    {
                        _cancellationToken?.ThrowIfCancellationRequested();
                        retVal = await GetRemoteEpisodesAsync( retVal, seasons, tmdbId ).ConfigureAwait( false );
                    }
                }

            }
            return retVal;
        }

        public async Task<TmdbSeries?> GetRemoteEpisodesAsync( TmdbSeries? retVal, List<TmdbSeason> seasons, string tmdbId, string language = "en-US" )
        {
            if( !CheckIsValid() )
                return retVal;

            if( seasons.Count == 0 )
                return retVal;

            if( seasons.Count > 20 )
            {
                throw new ArgumentOutOfRangeException( "Can only get up to 20 seasons at a time" );
            }

            //string url = $"https://themoviedb.org/{tmdbCollectionId}?api_key={kApiKeyV3}&language={language}";

            var builder = new UriBuilder
            {
                Scheme = "https",
                Host = "api.themoviedb.org",
                Path = $"/3/tv/{tmdbId}"
            };

            NameValueCollection query = HttpUtility.ParseQueryString( builder.Query );
            query[ "api_key" ] = TheMovieDB.getApiKeyV3();
            query[ "language" ] = language;
            List<string> seasonStrings = [];
            foreach( TmdbSeason season in seasons )
            {
                _cancellationToken?.ThrowIfCancellationRequested();
                seasonStrings.Add( $"season/{season.SeasonNumber}" );
            }

            query[ "append_to_response" ] = string.Join( ",", seasonStrings );
            builder.Query = query.ToString();

            string url = builder.Uri.ToString();
            HttpRequestOptions options = HelperFuncs.getRequestOptions( url, _cancellationToken );

            using( Stream response = await _embyInterfaces.HttpClient().Get( options ).ConfigureAwait( false ) )
            {
                _cancellationToken?.ThrowIfCancellationRequested();
                string text = HelperFuncs.StreamToString( response );
                retVal = TmdbSeries.FromJson( retVal, text, _embyInterfaces.JsonSerializer() );
                return retVal;
            }
        }

        private static readonly ConcurrentDictionary<string, string> _ProviderCache = new ConcurrentDictionary<string, string>();
        public static void ClearCache()
        {
            _ProviderCache.Clear();
        }

        public async Task<AddStreamingProvidersInfo> GetStreamingProvidersAsync( ILogger logger, BaseItem baseItem, string language = "en-US" )
        {
            if( baseItem == null )
                return new AddStreamingProvidersInfo();
            if( baseItem is Movie )
                return await GetStreamingProvidersAsync( logger, ( baseItem as Movie )!, language ).ConfigureAwait( false );
            if( baseItem is Episode )
                return await GetStreamingProvidersAsync( logger, ( baseItem as Episode )!, language ).ConfigureAwait( false );
            if( baseItem is Series )
                return await GetStreamingProvidersAsync( logger, ( baseItem as Series )!, language ).ConfigureAwait( false );
            return new AddStreamingProvidersInfo();
        }

        public async Task<AddStreamingProvidersInfo> GetStreamingProvidersAsync( ILogger logger, Movie movie, string language = "en-US" )
        {
            if( !CheckIsValid() )
                return new AddStreamingProvidersInfo();

            if( movie == null )
                return new AddStreamingProvidersInfo();

            string dispName = MediaInfo.GetDisplayName( movie );
            string tmdbId = movie.GetProviderId( MetadataProviders.Tmdb );

            return await GetStreamingProvidersAsync( logger, tmdbId, false, dispName, language ).ConfigureAwait( false );
        }

        public async Task<AddStreamingProvidersInfo> GetStreamingProvidersAsync( ILogger logger, Episode? episode, string language = "en-US" )
        {
            if( !CheckIsValid() )
                return new AddStreamingProvidersInfo();

            if( episode == null || episode.Series == null )
                return new AddStreamingProvidersInfo();

            return await GetStreamingProvidersAsync( logger, episode.Series, language ).ConfigureAwait( false );
        }

        public async Task<AddStreamingProvidersInfo> GetStreamingProvidersAsync( ILogger logger, Series? series, string language = "en-US" )
        {
            if( !CheckIsValid() )
                return new AddStreamingProvidersInfo();

            if( series == null )
                return new AddStreamingProvidersInfo();

            string dispName = series.Name;
            string tmdbId = series.GetProviderId( MetadataProviders.Tmdb );

            return await GetStreamingProvidersAsync( logger, tmdbId, true, dispName, language ).ConfigureAwait( false );
        }

        public async Task<AddStreamingProvidersInfo> GetStreamingProvidersAsync( ILogger logger, string? tmdbId, bool isEpisode, string dispName, string language = "en-US" )
        {
            if( !CheckIsValid() )
                return new AddStreamingProvidersInfo();

            if( ( tmdbId == null ) || tmdbId.IsEmpty() || !long.TryParse( tmdbId, out _ ) )
            {
                return new AddStreamingProvidersInfo();
            }

            if( !_ProviderCache.TryGetValue( tmdbId, out string? providerResponseText ) )
            {
                //string url = https://themoviedb.org/3/movie|tv|series/{tmdbid}/watch/providers?api_key={kApiKeyV3}&language={language}";
                string videoType = isEpisode ? "tv" : "movie";
                var builder = new UriBuilder
                {
                    Scheme = "https",
                    Host = "api.themoviedb.org",
                    Path = $"/3/{videoType}/{tmdbId}/watch/providers"
                };

                NameValueCollection query = HttpUtility.ParseQueryString( builder.Query );
                query[ "api_key" ] = TheMovieDB.getApiKeyV3();
                query[ "language" ] = language;
                builder.Query = query.ToString();

                string url = builder.Uri.ToString();
                HttpRequestOptions options = HelperFuncs.getRequestOptions( url, _cancellationToken );

                try
                {
                    using( Stream response = await _embyInterfaces.HttpClient().Get( options ).ConfigureAwait( false ) )
                    {
                        _cancellationToken?.ThrowIfCancellationRequested();
                        string text = HelperFuncs.StreamToString( response );

                        providerResponseText = text;
                        _ProviderCache[ tmdbId ] = providerResponseText;
                    }
                }
                catch( Exception )
                {
                    logger.Error( $"Could not get streaming services for video: '{dispName} - {tmdbId} - {url}'" );
                    return new AddStreamingProvidersInfo();
                }
            }

            if( providerResponseText == null )
                return new AddStreamingProvidersInfo();

            TmdbStreamingProviders providerResponse = _embyInterfaces.JsonSerializer().DeserializeFromString<TmdbStreamingProviders>( providerResponseText );
            if( providerResponse == null )
                return new AddStreamingProvidersInfo();

            (Dictionary<string, Dictionary<int, string>> allProviders, List<SQLCmdDef> addProviderCmds) retVal = await providerResponse.GetProvidersAndSqlForProvidersAsync( _embyInterfaces ).ConfigureAwait( false );
            return retVal;
        }
    }

    /// <summary>
    /// Root response wrapper returned by the /watch/providers endpoints.
    /// </summary>
    [DataContract]
    public class TmdbStreamingProviders
    {
        [DataMember( Name = "id" )]
        public int Id { get; set; } = -1; // -1 indicates an uninitialized or missing ID

        /// <summary>
        /// Keyed by ISO 3166-1 country code strings (e.g., "US", "CA", "GB").
        /// </summary>
        [DataMember( Name = "results" )]
        public Dictionary<string, TmdbStreamingProviderRegion> Results { get; set; } = new Dictionary<string, TmdbStreamingProviderRegion>();

        [OnDeserializing]
        private void InitializeDefaults( StreamingContext context )
        {
            Id = -1;
            Results = new Dictionary<string, TmdbStreamingProviderRegion>();
        }

        public async Task<AddStreamingProvidersInfo> GetProvidersAndSqlForProvidersAsync( EmbyInterfaces embyInterfaces )
        {
            Dictionary<string, Dictionary<int, string>> currServiceMap = [];
            List<SQLCmdDef> cmds = [];

            foreach( KeyValuePair<string, TmdbStreamingProviderRegion> regionKeyValuePair in Results )
            {
                if( regionKeyValuePair.Value != null )
                {
                    string countryCode = regionKeyValuePair.Key;
                    (Dictionary<int, string> providerIds, List<SQLCmdDef> sqlCmds) value = await regionKeyValuePair.Value.GetProvidersAndSqlForProvidersAsync( embyInterfaces, countryCode ).ConfigureAwait( false );
                    currServiceMap.Add( countryCode, value.providerIds );
                    cmds.AddRange( value.sqlCmds );
                }
            }
            return (currServiceMap, cmds);
        }
    }

    /// <summary>
    /// Represents the regional breakdown of availability options.
    /// </summary>
    [DataContract]
    public class TmdbStreamingProviderRegion
    {
        [DataMember( Name = "link" )]
        public string DeepLinkUrl { get; set; } = string.Empty;

        /// <summary>
        /// Streaming services included in a flat-rate subscription package (e.g., Netflix, Hulu).
        /// </summary>
        [DataMember( Name = "flatrate" )]
        public List<TmdbStreamingProvider> FlatRate { get; set; } = new List<TmdbStreamingProvider>();

        /// <summary>
        /// Services where the title can be rented on a transactional basis (e.g., Apple TV, Vudu).
        /// </summary>
        [DataMember( Name = "rent" )]
        public List<TmdbStreamingProvider> Rent { get; set; } = new List<TmdbStreamingProvider>();

        /// <summary>
        /// Services where the title can be purchased digitally (e.g., Amazon, Google Play).
        /// </summary>
        [DataMember( Name = "buy" )]
        public List<TmdbStreamingProvider> Buy { get; set; } = new List<TmdbStreamingProvider>();

        /// <summary>
        /// Ad-supported channels streaming the title for free (e.g., Tubi, Pluto TV).
        /// </summary>
        [DataMember( Name = "ads" )]
        public List<TmdbStreamingProvider> Ads { get; set; } = new List<TmdbStreamingProvider>();

        /// <summary>
        /// Premium add-on channels within another host provider (e.g., Paramount+ via Prime Video).
        /// </summary>
        [DataMember( Name = "addons" )]
        public List<TmdbStreamingProvider> AddOns { get; set; } = new List<TmdbStreamingProvider>();

        /// <summary>
        /// Platforms hosting the title completely free with no account requirements.
        /// </summary>
        [DataMember( Name = "free" )]
        public List<TmdbStreamingProvider> Free { get; set; } = new List<TmdbStreamingProvider>();

        [OnDeserializing]
        private void InitializeDefaults( StreamingContext context )
        {
            DeepLinkUrl = string.Empty;
            FlatRate = new List<TmdbStreamingProvider>();
            Rent = new List<TmdbStreamingProvider>();
            Buy = new List<TmdbStreamingProvider>();
            Ads = new List<TmdbStreamingProvider>();
            AddOns = new List<TmdbStreamingProvider>();
            Free = new List<TmdbStreamingProvider>();
        }


        public async Task<(Dictionary<int, string> providerIds, List<SQLCmdDef> sqlCmds)> GetProvidersAndSqlForProvidersAsync( EmbyInterfaces embyInterfaces, string countryCode )
        {
            UpdateProviderTypes();
            Dictionary<int, string> providerIds = [];
            List<SQLCmdDef> sqlCmds = [];


            //Dictionary<string, Dictionary<int, string>> newAllProviders = new();
            //foreach( KeyValuePair<string, Dictionary<int, string>> item in retVal.allProviders )
            //{
            //    Dictionary<int, string> newMap = new();
            //    foreach( int id in item.Value.Keys )
            //    {
            //        if( shortNames.TryGetValue( id, out string shortName ) )
            //        {
            //            newMap[ id ] = shortName;
            //        }
            //    }
            //    newAllProviders[ item.Key ] = newMap;
            //}


            Dictionary<int, string> shortNames = await JustWatchProviderHelper.GetProviderShortNamesAsync( embyInterfaces, countryCode ).ConfigureAwait( false );

            List<TmdbStreamingProvider> allProviders = GetAllProviders();
            foreach( TmdbStreamingProvider tmdbProvider in allProviders )
            {
                (int providerId, List<SQLCmdDef> sqlCmds) current = tmdbProvider.GetProvidersAndSqlForProviders();
                if( current.providerId != -1 )
                {
                    if( shortNames.TryGetValue( current.providerId, out string shortName ) )
                    {
                        providerIds[ current.providerId ] = shortName;
                    }

                }
                if( current.sqlCmds != null && current.sqlCmds.Count() > 0 )
                {
                    sqlCmds.AddRange( current.sqlCmds );
                }
            }
            return (providerIds, sqlCmds);
        }

        private void UpdateProviderTypes()
        {
            UpdateProviderType( FlatRate, "flatrate" );
            UpdateProviderType( Rent, "rent" );
            UpdateProviderType( Buy, "buy" );
            UpdateProviderType( Ads, "ads" );
            UpdateProviderType( AddOns, "addons" );
            UpdateProviderType( Free, "free" );
        }

        private List<TmdbStreamingProvider> GetAllProviders()
        {
            var retVal = new List<TmdbStreamingProvider>();

            retVal.AddRange( FlatRate );
            retVal.AddRange( Rent );
            retVal.AddRange( Buy );
            retVal.AddRange( Ads );
            retVal.AddRange( AddOns );
            retVal.AddRange( Free );

            retVal.Sort( ( lhs, rhs ) => lhs.DisplayPriority.CompareTo( rhs.DisplayPriority ) );
            return retVal;
        }


        private void UpdateProviderType( List<TmdbStreamingProvider> providersList, string typeName )
        {
            if( providersList == null )
                return;

            for( int ii = 0; ii < providersList.Count; ii++ )
            {
                if( providersList[ ii ] != null )
                {
                    providersList[ ii ].ProviderType = typeName;
                }
            }
        }
    }

    public class StreamingProvider
    {
        public int ProviderId { get; set; } = -1;
        public string ProviderName { get; set; } = string.Empty;
        public string LogoPath { get; set; } = string.Empty;
        public int DisplayPriority { get; set; } = int.MaxValue; // Pushes uninitialized items to the end of custom sorting layouts
        public string ProviderType { get; set; } = string.Empty;
        public string UrlTemplate { get; set; } = string.Empty;

        public string TargetUrl( string title, string isoCode )
        {
            if( UrlTemplate.IsNullOrEmpty() )
                return string.Empty;

            string encodedTitle = System.Uri.EscapeDataString( title );

            return UrlTemplate.Replace( "{searchInfo}", encodedTitle ).Replace( "{isoCode}", isoCode );
        }

        public (string imageUrl, string itemText) ImageUrl( bool showImage = true )
        {
            (string imageUrl, string itemText, string itemUrl) retVal = HelperFuncs.GetTMDBLink( LogoPath, ProviderName, showImage: showImage );
            return (retVal.imageUrl, retVal.itemText);
        }

        public (string imageUrl, string itemText, string itemUrl) ImageUrl( string targetUrl, string targetHtml, string posterSize = "w300", string? imageHeight = "105px", string? imageWidth = null, bool showImage = true ) //html uses <TARGET_URL> and <TARGET_TEXT> as placeholders
        {
            return HelperFuncs.GetTMDBLink( LogoPath, ProviderName, (targetUrl, targetHtml), posterSize, imageHeight, imageWidth, showImage );
        }
    }

    /// <summary>
    /// Structural definition of a single streaming platform metadata asset.
    /// </summary>
    [DataContract]
    public class TmdbStreamingProvider
    {
        [DataMember( Name = "provider_id" )]
        public int ProviderId { get; set; } = -1;

        [DataMember( Name = "provider_name" )]
        public string ProviderName { get; set; } = string.Empty;

        [DataMember( Name = "logo_path" )]
        public string LogoPath { get; set; } = string.Empty;

        [DataMember( Name = "display_priority" )]
        public int DisplayPriority { get; set; } = int.MaxValue; // Pushes uninitialized items to the end of custom sorting layouts

        [OnDeserializing]
        private void InitializeDefaults( StreamingContext context )
        {
            ProviderId = -1;
            ProviderName = string.Empty;
            LogoPath = string.Empty;
            DisplayPriority = int.MaxValue;
        }

        public string ProviderType { get; set; } = string.Empty;
        static public ConcurrentDictionary<string, (int providerId, List<SQLCmdDef> sqlCmds)> sProviderCache = [];

        public string key() { return $"{ProviderName.Trim()}_{LogoPath.Trim()}"; }

        static public void ClearCache()
        {
            sProviderCache.Clear();
        }

        public (int providerId, List<SQLCmdDef> sqlCmds) GetProvidersAndSqlForProviders()
        {
            if( ProviderId < 0 )
            {
                return (-1, []);
            }

            string key = this.key();
            if( sProviderCache.TryGetValue( key, out (int providerId, List<SQLCmdDef> sqlCmds) retVal ) )
            {
                return (retVal.providerId, []);
            }

            string templateUrl = HelperFuncs.GetProviderTemplateUrl( ProviderId );

            List<(string name, object? value)> parameters =
                [
                    ("@ProviderId", ProviderId),
                    ("@Name", ProviderName.Trim()),
                    ("@LogoPath", LogoPath.Trim()),
                    ("@DisplayPriority", DisplayPriority),
                    ("@UrlTemplate", templateUrl)
                ];


            List<SQLCmdDef> cmds = GetAddProviderCmds();
            sProviderCache[ key ] = (ProviderId, cmds);
            return (ProviderId, cmds);
        }

        public List<SQLCmdDef> GetAddProviderCmds()
        {
            string templateUrl = HelperFuncs.GetProviderTemplateUrl( ProviderId );

            List<(string name, object? value)> parameters =
                [
                    ("@ProviderId", ProviderId),
                    ("@Name", ProviderName.Trim()),
                    ("@LogoPath", LogoPath.Trim()),
                    ("@DisplayPriority", DisplayPriority),
                    ("@UrlTemplate", templateUrl)
                ];

            TableDef? tableDef = Plugin.Instance?._tableDefs.getTableDef( "StreamingProviders" ) ?? null;
            if( tableDef == null )
            {
                throw new Exception( "Could not find table defintion for StreamingProviders" );
            }

            List<SQLCmdDef> addProviderCmds = tableDef.GetSQLCommands( TableDef.EAction.eInsertUpdateOnConflict, null, parameters );
            if( addProviderCmds == null )
            {
                throw new Exception( "Could not insert into table StreamingProviders" );
            }
            return addProviderCmds!;
        }
    }

    // Data contracts mapped exactly to TMDB's native collection response footprint
    [DataContract]
    public class TmdbCollection
    {
        [DataMember( Name = "id" )]
        public string Id { get; set; } = string.Empty;

        [DataMember( Name = "name" )]
        public string Name { get; set; } = string.Empty;

        [DataMember( Name = "overview" )]
        public string Overview { get; set; } = string.Empty;

        [DataMember( Name = "parts" )]
        public List<TmdbMovie> Movies { get; set; } = [];

        public void RemoveFutureMovies( DateTimeOffset lastValidDate )
        {
            Movies = Movies.Where( movie =>
                   ( movie != null )
                && ( movie.ReleaseDate != null )
                && ( movie.ReleaseDate <= lastValidDate ) ).ToList();
        }
    }


    [DataContract]
    public class TmdbCountryProviders
    {
        [DataMember( Name = "flatrate" )]
        public List<object>? Flatrate { get; set; }

        [DataMember( Name = "free" )]
        public List<object>? Free { get; set; }

        [DataMember( Name = "ads" )]
        public List<object>? Ads { get; set; }

        [DataMember( Name = "rent" )]
        public List<object>? Rent { get; set; }

        [DataMember( Name = "buy" )]
        public List<object>? Buy { get; set; }

        public bool HasAnyProvider()
        {
            return ( Flatrate?.Count > 0 ) ||
                   ( Free?.Count > 0 ) ||
                   ( Ads?.Count > 0 ) ||
                   ( Rent?.Count > 0 ) ||
                   ( Buy?.Count > 0 );
        }
    }
    [DataContract]
    public class TmdbWatchProvidersResponse
    {
        [DataMember( Name = "results" )]
        public Dictionary<string, TmdbCountryProviders> Results { get; set; } = [];
    }

    [DataContract]
    public class TmdbMovie
    {
        [DataMember( Name = "id" )]
        public string Id { get; set; } = string.Empty; // The TMDB Movie ID (Crucial for Emby matching)

        [DataMember( Name = "title" )]
        public string Title { get; set; } = string.Empty;

        [DataMember( Name = "original_title" )]
        public string OriginalTitle { get; set; } = string.Empty;

        [DataMember( Name = "release_date" )]
        public string ReleaseDateText { get; set; } = string.Empty;

        [DataMember( Name = "overview" )]
        public string Overview { get; set; } = string.Empty;

        [DataMember( Name = "poster_path" )]
        public string PosterPath { get; set; } = string.Empty;

        [DataMember( Name = "production_companies" )]
        public List<TmdbStudio> Studios { get; set; } = [];

        [DataMember( Name = "watch/providers" )]
        public TmdbWatchProvidersResponse? WatchProviders { get; set; }

        public bool HasWatchProvider( string countryCode )
        {
            if( WatchProviders?.Results == null )
                return false;

            if( WatchProviders.Results.TryGetValue( countryCode, out TmdbCountryProviders? country ) )
                return country.HasAnyProvider();

            return false;
        }

        public bool HasAnyGlobalWatchProvider()
        {
            if( WatchProviders?.Results == null )
                return false;

            foreach( TmdbCountryProviders country in WatchProviders.Results.Values )
            {
                if( country.HasAnyProvider() )
                    return true;
            }

            return false;
        }

        public DateTimeOffset? ReleaseDate => HelperFuncs.ReadDateTime( ReleaseDateText, "+00:00" );

        public string StudioNames()
        {
            List<string> names = [];
            foreach( TmdbStudio studio in Studios )
            {
                names.Add( studio.Name );
            }
            return JsonSerializer.Serialize( names );
        }
    }

    public class TmdbStudio
    {
        [DataMember( Name = "id" )]
        public string Id { get; set; } = string.Empty; // The TMDB Movie ID (Crucial for Emby matching)

        [DataMember( Name = "name" )]
        public string Name { get; set; } = string.Empty;
    }

    [DataContract]
    public class TmdbSeries
    {
        [DataMember( Name = "id" )]
        public string Id { get; set; } = string.Empty;

        [DataMember( Name = "name" )]
        public string Name { get; set; } = string.Empty;

        [DataMember( Name = "overview" )]
        public string Overview { get; set; } = string.Empty;

        [DataMember( Name = "seasons" )]
        public List<TmdbSeason> Seasons { get; set; } = [];

        public List<int> listOfSeasons()
        {
            List<int> retVal = [];
            foreach( TmdbSeason season in Seasons )
            {
                if( season == null )
                    continue;

                retVal.Add( season.SeasonNumber );
            }

            return retVal;
        }

        public static TmdbSeries? FromJson( TmdbSeries? series, string jsonString, IJsonSerializer jsonSerializer )
        {
            TmdbSeries? retVal = series;
            if( retVal == null )
                retVal = jsonSerializer.DeserializeFromString<TmdbSeries>( jsonString );

            if( retVal == null )
                return null;

            List<int> seasons = retVal.listOfSeasons();
            JsonNode? jsonNode = System.Text.Json.Nodes.JsonObject.Parse( jsonString );
            if( jsonNode == null )
                return null;

            JsonObject jsonObject = jsonNode.AsObject();

            foreach( int seasonNum in seasons )
            {
                string keyName = $"season/{seasonNum}";
                if( !jsonObject.ContainsKey( keyName ) )
                {
                    continue;
                }

                JsonObject detailedSeasonObj = jsonObject[ keyName ]!.AsObject();
                if( detailedSeasonObj == null )
                    continue;

                string detailedSeasonString = detailedSeasonObj.ToJsonString();
                TmdbSeason detailedSeason = jsonSerializer.DeserializeFromString<TmdbSeason>( detailedSeasonString );
                if( detailedSeason == null )
                    continue;

                TmdbSeason existingSeason = retVal.Seasons.FirstOrDefault( s => ( s != null ) && ( s.SeasonNumber == detailedSeason.SeasonNumber ) );
                if( existingSeason != null )
                {
                    // Merge the full episode array into your main dataset
                    existingSeason.Episodes = detailedSeason.Episodes;
                }
                else
                {
                    // Fallback just in case TMDB returns a season not present in the array
                    retVal.Seasons.Add( detailedSeason );
                }
            }

            return retVal;
        }
    }

    [DataContract]
    public class TmdbSeason
    {
        [DataMember( Name = "id" )]
        public string Id { get; set; } = string.Empty;

        [DataMember( Name = "name" )]
        public string Name { get; set; } = string.Empty;

        [DataMember( Name = "season_number" )]
        public int SeasonNumber { get; set; } = 0;

        [DataMember( Name = "episode_count" )]
        public int EpisodeCount { get; set; } = 0;

        [DataMember( Name = "air_date" )]
        public string AirDateStr { get; set; } = string.Empty;

        [DataMember( Name = "overview" )]
        public string Overview { get; set; } = string.Empty;

        [DataMember( Name = "poster_path" )]
        public string PosterPath { get; set; } = string.Empty;

        [DataMember( Name = "episodes" )]
        public List<TmdbEpisode> Episodes { get; set; } = [];

        // Helper method for safely parsing the date string
        public DateTimeOffset? AirDate => HelperFuncs.ReadDateTime( AirDateStr, "+00:00" );
    }

    [DataContract]
    public class TmdbEpisode
    {
        [DataMember( Name = "id" )]
        public string Id { get; set; } = string.Empty;

        [DataMember( Name = "name" )]
        public string Name { get; set; } = string.Empty;

        [DataMember( Name = "air_date" )]
        public string AirDateStr { get; set; } = string.Empty;

        [DataMember( Name = "overview" )]
        public string Overview { get; set; } = string.Empty;

        [DataMember( Name = "still_path" )]
        public string StillPath { get; set; } = string.Empty;

        [DataMember( Name = "episode_number" )]
        public int EpisodeNumber { get; set; } = 0;

        // Helper method for safely parsing the date string
        public DateTimeOffset? AirDate => HelperFuncs.ReadDateTime( AirDateStr, "+00:00" );
    }
}
