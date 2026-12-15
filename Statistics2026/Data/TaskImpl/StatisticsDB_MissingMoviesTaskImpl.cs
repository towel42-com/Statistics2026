using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Model.Entities;
using ServiceStack;
using Statistics2026.Utilities;
using System.Collections.Concurrent;
using System.Text.Json;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task AnalyzeMissingMoviesTaskImplAsync()
        {
            CheckIsValid( ECheckLevel.eUpdate );

            Logger().Debug( $"Starting Missing Movies Analysis" );
            SetProgress( 0 );
            List<BoxSet> collections = EmbyHelperFuncs.GetAllBoxSets( null, LibraryManager() );
            if( collections == null )
                return;

            collections.Sort( ( a, b ) => StringComparer.OrdinalIgnoreCase.Compare( a?.SortName, b?.SortName ) );
            SetProgress( 100 );

            CancellationToken token = _CancellationToken.GetValueOrDefault();
            token.ThrowIfCancellationRequested();

            double count = collections.Count;
            int completedCount = 0;

            List<SQLCmdDef> sqlCmds = [];
            List<object> missingTMDBids = [];
            SetProgress( 0 );

            if( collections.Count != 0 )
            {
                TmdbInterface reader = await TmdbInterface.CreateAsync( _embyInterfaces, token ).ConfigureAwait( false );
                token.ThrowIfCancellationRequested();

                using( _ = new AutoTimer( $"    Analyze Missing Movies - Getting Commands", Logger() ) )
                {
                    string isoCode = await HelperFuncs.GetCountryCodeAsync( _CurrRequest, _embyInterfaces, _cancellationToken: token ).ConfigureAwait( false );
                    token.ThrowIfCancellationRequested();

                    var results = new ConcurrentBag<(int index, List<SQLCmdDef> cmds, List<string> missingTMDBids)>();

                    await HelperFuncs.ForEachAsync( Enumerable.Range( 0, collections.Count ), HelperFuncs.maxWorkers(), token, async ( index, ct ) =>
                    {
                        await YieldIfHighPriorityActiveAsync( ct ).ConfigureAwait( false );
                        ct.ThrowIfCancellationRequested();

                        BoxSet collection = collections[ index ];
                        if( collection == null )
                            return;

                        (List<SQLCmdDef> itemCmds, List<string> itemMissingTmdbIds) =
                            await AnalyzeMissingMoviesInCollectionAsync( reader, collection, isoCode ).ConfigureAwait( false );

                        ct.ThrowIfCancellationRequested();
                        results.Add( (index, itemCmds ?? [], itemMissingTmdbIds ?? []) );

                        int currProgress = Interlocked.Increment( ref completedCount );
                        SetProgress( 80.0 * currProgress / count );

                        Logger().Info( $"    Processed Collection ({currProgress} of {count}) - {collection.Name}" );
                    } ).ConfigureAwait( false );

                    (int index, List<SQLCmdDef> cmds, List<string> missingTMDBids)[] sortedResults = results
                        .OrderBy( item => item.index )
                        .ToArray();

                    missingTMDBids.AddRange( sortedResults
                        .SelectMany( item => item.missingTMDBids )
                        .Where( id => id != null )
                        .Cast<object>() );

                    SQLCmdDef deleteCmd = SQLCmdDef.CreateSQLCmdDef( $"DELETE FROM Missing WHERE NOT IsEpisode AND TmdbId NOT IN (<KEYLIST>)", "<KEYLIST>", missingTMDBids );
                    sqlCmds.Add( deleteCmd );

                    sqlCmds.AddRange( sortedResults
                        .SelectMany( item => item.cmds )
                        .Where( cmd => cmd != null ) );
                }
            }
            else
            {
                SQLCmdDef deleteCmd = SQLCmdDef.CreateSQLCmdDef( $"DELETE FROM Missing WHERE NOT IsEpisode AND TmdbId NOT IN (<KEYLIST>)", "<KEYLIST>", missingTMDBids );
                sqlCmds.Add( deleteCmd );
            }

            token.ThrowIfCancellationRequested();

            using( _ = new AutoTimer( $"    Analyze Missing Movies - Executing Commands", Logger() ) )
            {
                SetProgress( 80 );
                await ExecuteCommandsAsync( sqlCmds ).ConfigureAwait( false );
                SetProgress( 100 );
                Logger().Debug( $"Finished Missing Movies Analysis" );
            }
        }

        private async Task<(List<SQLCmdDef> cmds, List<string> missingTMDBids)> AnalyzeMissingMoviesInCollectionAsync( TmdbInterface reader, BoxSet collection, string isoCode )
        {
            Logger().Info( $"    Analyzing Collection '{collection.Name}' - checking for missing movies" );

            string collectionTmbdId = collection.GetProviderId( MetadataProviders.Tmdb );
            if( string.IsNullOrEmpty( collectionTmbdId ) )
                return ([],[]);

            TmdbCollection? tmdbCollection = null;
            try
            {
                tmdbCollection = await reader.GetRemoteCollectionMembersAsync( collectionTmbdId, Plugin.Instance!.Configuration.movieSettings.numDaysForMovieStreaming ).ConfigureAwait( false );
            }
            catch( Exception ex )
            {
                Logger().Error( $"Problem connecting to TMDB - {collection.Name} - {collectionTmbdId}" );
                Logger().Error( ex.ToString() );
            }

            if( tmdbCollection == null )
            {
                Logger().Warn( $"Could not find TMDB collection for {collection.Name} - {collectionTmbdId}" );
                return ([], []);
            }

            List<SQLCmdDef> cmds = [];
            List<string> missingTMDBids = [];
            DateTimeOffset daysAgo = DateTimeOffset.UtcNow.AddDays( -1 * Plugin.Instance!.Configuration.movieSettings.numDaysForMovieStreaming );
            foreach( TmdbMovie tmdbMovie in tmdbCollection.Movies )
            {
                await YieldIfHighPriorityActiveAsync().ConfigureAwait( false );

                if( HelperFuncs.InvalidDateForMissingAnalysis( tmdbMovie.ReleaseDate, Plugin.Instance!.Configuration.tvSettings.numDaysFutureForMissing ) )
                    continue;

                if( ( tmdbMovie.ReleaseDate != null ) && ( tmdbMovie.ReleaseDate >= daysAgo ) && !tmdbMovie.HasWatchProvider( isoCode ) )
                    continue;

                string movieTmdbId = tmdbMovie.Id;

                Logger().Debug( $"        Checking for movie {tmdbMovie.Title} for {collection.Name} on server" );
                Movie? embyMovie = EmbyHelperFuncs.GetMovieByTmdbId( LibraryManager(), movieTmdbId );

                if( embyMovie == null )
                {
                    Logger().Info( $"            {tmdbMovie.Title} is missing from collection {collection.Name}" );
                    AddStreamingProvidersInfo? addStreamingProviderInfo = null;
                    try
                    {
                        addStreamingProviderInfo = await reader.GetStreamingProvidersAsync( Logger(), movieTmdbId, false, tmdbMovie.Title ).ConfigureAwait( false );
                        cmds.AddRange( addStreamingProviderInfo?.addProviderCmds ?? [] );
                    }
                    catch( Exception ex )
                    {
                        Logger().Error( ex.ToString() );
                    }

                    string key = $"{tmdbCollection.Id}-{tmdbMovie.Id}";
                    cmds.Add( new SQLCmdDef( kSQLAddToMissing,
                    [
                        ("@Key", key ),
                        ("@TmdbId", tmdbMovie.Id ),
                        ("@Title", tmdbMovie.Title ),
                        ("@OriginalTitle", tmdbMovie.OriginalTitle ),
                        ("@ReleaseDate", HelperFuncs.ToDateTimeParamValue( tmdbMovie.ReleaseDate ) ),
                        ("@Overview", tmdbMovie.Overview ),
                        ("@PosterPath", tmdbMovie.PosterPath ),
                        ("@ParentId", collection.Id.ToString() ),
                        ("@IsEpisode", false ),
                        ("@StudioNames", tmdbMovie.StudioNames() ),
                        ("@StreamingProviders", JsonSerializer.Serialize(addStreamingProviderInfo?.allProviders ?? new object()))

                    ] ) );
                    missingTMDBids.Add( tmdbMovie.Id );
                }
                else
                {
                    Logger().Debug( $"        Found movie {tmdbMovie.Title} for {collection.Name} on server" );
                }
            }

            return (cmds, missingTMDBids);
        }
    }
}
