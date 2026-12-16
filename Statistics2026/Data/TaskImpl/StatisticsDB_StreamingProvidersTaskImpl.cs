using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using ServiceStack;
using SQLitePCL.pretty;
using Statistics2026.Utilities;
using System.Collections.Concurrent;
using System.Text.Json;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task AddAllMediaProvidersTaskImplAsync()
        {
            CheckIsValid( ECheckLevel.eUpdate );

            Logger().Debug( $"Starting Streaming Provider Analysis" );

            SetProgress( 0 );
            List<Series> seriesList = EmbyHelperFuncs.GetAllSeries( null, LibraryManager(), false );
            List<Video> videoList = EmbyHelperFuncs.GetAllEpisodesAndMovies( null, LibraryManager() );
            SetProgress( 100 );

            CancellationToken token = _CancellationToken.GetValueOrDefault();
            token.ThrowIfCancellationRequested();

            List<BaseItem> allItems = [];
            if( seriesList != null )
            {
                allItems.AddRange( seriesList );
            }
            if( videoList != null )
            {
                allItems.AddRange( videoList );
            }

            double count = allItems.Count;
            int completedCount = 0;

            TmdbStreamingProvider.ClearCache();
            JustWatchInterface.ClearCache();

            SetProgress( 0 );
            var existing = new ConcurrentDictionary<string, bool>();
            var sqlCmds = new List<SQLCmdDef>();
            TmdbStreamingProvider justWatchProvider = new()
            {
                ProviderId = 0,
                ProviderTLA = string.Empty,
                ProviderName = "JustWatch Store",
                LogoPath = "/aaFIYn2NGPCo0rpLiWokbvNqNJd.png",
                DisplayPriority = -1,
                ProviderType = string.Empty
            };
            sqlCmds.AddRange( justWatchProvider.GetAddProviderCmds() );

            if( allItems.Count != 0 )
            {
                using( _ = new AutoTimer( $"    Analyze Streaming Providers - Getting Commands", Logger() ) )
                {
                    TmdbInterface reader = await TmdbInterface.CreateAsync( _embyInterfaces, token ).ConfigureAwait( false );
                    token.ThrowIfCancellationRequested();

                    var results = new ConcurrentBag<(int index, List<SQLCmdDef?> cmds)>();

                    await HelperFuncs.ForEachAsync( Enumerable.Range( 0, allItems.Count ), HelperFuncs.maxWorkers( true ), token, async ( index, ct ) =>
                    {
                        await YieldIfHighPriorityActiveAsync( ct ).ConfigureAwait( false );
                        ct.ThrowIfCancellationRequested();

                        BaseItem baseItem = allItems[ index ];
                        if( baseItem == null )
                            return;

                        if( !existing.TryAdd( baseItem.Id.ToString(), true ) )
                            return;

                        string name = Utilities.MediaInfo.GetDescName( baseItem ).descName;
                        var cmds = new List<SQLCmdDef?>();
                        cmds.AddRange( await FindAllStreamingProvidersAsync( reader, baseItem ).ConfigureAwait( false ) );
                        ct.ThrowIfCancellationRequested();

                        results.Add( (index, cmds) );

                        int currProgress = Interlocked.Increment( ref completedCount );
                        SetProgress( 80.0 * currProgress / count );

                        Logger().Debug( $"    Processed Media ({currProgress} of {count}) - {name}" );
                    } ).ConfigureAwait( false );

                    sqlCmds.AddRange( results
                        .OrderBy( item => item.index )
                        .SelectMany( item => item.cmds )
                        .Where( subItem => subItem != null )
                        .Select( subItem => subItem! ) );
                }
            }

            token.ThrowIfCancellationRequested();

            using( _ = new AutoTimer( $"    Analyze Streaming Providers - Executing Commands", Logger() ) )
            {
                SetProgress( 80 );
                await ExecuteCommandsAsync( sqlCmds ).ConfigureAwait( false );
                SetProgress( 100 );
                Logger().Debug( $"Finished Streaming Provider Analysis" );
            }
        }

        private async Task<List<SQLCmdDef?>?> FindAllStreamingProvidersAsync( TmdbInterface reader, BaseItem baseItem )
        {
            List<SQLCmdDef?> retVal = [];

            string tmdbId = baseItem.GetProviderId( MetadataProviders.Tmdb );
            if( string.IsNullOrEmpty( tmdbId ) )
                return [];

            AddStreamingProvidersInfo? streamingProviders = null;
            try
            {
                streamingProviders = await reader.GetStreamingProvidersAsync( Logger(), baseItem ).ConfigureAwait( false );
                if( streamingProviders == null )
                    return [];

                Dictionary<string, Dictionary<int,string>> allProviders = streamingProviders?.allProviders ?? [];
                retVal.AddRange( streamingProviders?.addProviderCmds ?? [] );

                string allProvidersJSON = JsonSerializer.Serialize( allProviders );
                string sql = string.Empty;
                if( ( baseItem is Movie ) || ( baseItem is Episode ) )
                {
                    sql = "UPDATE Media SET StreamingProviders=@StreamingProviders WHERE ItemId=@ItemId";
                }
                else if( baseItem is Series )
                {
                    sql = "UPDATE Series SET StreamingProviders=@StreamingProviders WHERE ItemId=@ItemId";
                }

                List<(string name, object? value)> parameters =
                    [
                        ( "@StreamingProviders", allProvidersJSON ),
                        ( "@ItemId", baseItem.Id.ToString()),
                    ];

                retVal.Add( new SQLCmdDef( sql, parameters ) );
            }
            catch( Exception ex )
            {
                Logger().Error( $"Problem connecting to TMDB - {baseItem.Name} - {tmdbId}" );
                Logger().Error( ex.ToString() );
            }

            if( streamingProviders == null )
            {
                Logger().Warn( $"Could not find Streaming Providers for {baseItem.Name} - {tmdbId}" );
                return [];
            }


            return retVal;
        }
    }
}
