#if DEBUG
//#define DEBUG_PLUGIN
#endif
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using ServiceStack;
using Statistics2026.Notifications;
using Statistics2026.Utilities;
using System.Collections.Concurrent;
using System.Text.Json;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task AnalyzeMissingEpisodesTaskImplAsync()
        {
            CheckIsValid( ECheckLevel.eUpdate );

            Logger().Debug( $"Starting Missing Episodes Analysis" );
            SetProgress( 0 );
            List<Series> seriesList = EmbyHelperFuncs.GetAllSeries( null, LibraryManager(), false );
            if( seriesList == null )
                return;

            seriesList.Sort( ( a, b ) => StringComparer.OrdinalIgnoreCase.Compare( a?.SortName, b?.SortName ) );
            SetProgress( 100 );

            CancellationToken token = _CancellationToken.GetValueOrDefault();
            token.ThrowIfCancellationRequested();

            double count = seriesList.Count;
            int completedCount = 0;

            List<SQLCmdDef> sqlCmds = [];
            List<string> nowAvailable = [];
            List<object> missingTMDBids = [];

            SetProgress( 0 );

            if( seriesList.Count != 0 )
            {
                TmdbInterface reader = await TmdbInterface.CreateAsync( _embyInterfaces, token ).ConfigureAwait( false );
                token.ThrowIfCancellationRequested();

                using( _ = new AutoTimer( $"    Analyze Missing Episodes - Getting Commands", Logger() ) )
                {
                    var results = new ConcurrentBag<(int index, List<SQLCmdDef> sqlCmds, List<string> missingTMDBids, List<string> nowAvailable)>();

                    await HelperFuncs.ForEachAsync( Enumerable.Range( 0, seriesList.Count ), HelperFuncs.maxWorkers(), token, async ( index, ct ) =>
                    {
                        await YieldIfHighPriorityActiveAsync( ct ).ConfigureAwait( false );
                        ct.ThrowIfCancellationRequested();

                        Series series = seriesList[ index ];
                        if( series == null )
                            return;

                        (List<SQLCmdDef> itemSqlCmds, List<string> itemMissingTmdbIds, List<string> itemNowAvailable) =
                            await AnalyzeMissingEpisodesAsync( reader, series ).ConfigureAwait( false );

                        ct.ThrowIfCancellationRequested();
                        results.Add( (index, itemSqlCmds ?? [], itemMissingTmdbIds ?? [], itemNowAvailable ?? []) );

                        int currProgress = Interlocked.Increment( ref completedCount );
                        SetProgress( 80.0 * currProgress / count );

                        Logger().Info( $"    Processed Series ({currProgress} of {count}) - {series.Name}" );
                    } ).ConfigureAwait( false );

                    (int index, List<SQLCmdDef> sqlCmds, List<string> missingTMDBids, List<string> nowAvailable)[] sortedResults = results
                        .OrderBy( item => item.index )
                        .ToArray();

                    missingTMDBids.AddRange( sortedResults
                        .SelectMany( item => item.missingTMDBids )
                        .Where( id => id != null )
                        .Cast<object>() );

                    // delete all not in tmdbids
                    SQLCmdDef deleteCmd = SQLCmdDef.CreateSQLCmdDef( $"DELETE FROM Missing WHERE IsEpisode AND TmdbId NOT IN (<KEYLIST>)", "<KEYLIST>", missingTMDBids );
                    sqlCmds.Add( deleteCmd );

                    sqlCmds.AddRange( sortedResults
                        .SelectMany( item => item.sqlCmds )
                        .Where( cmd => cmd != null ) );

                    nowAvailable.AddRange( sortedResults
                        .SelectMany( item => item.nowAvailable )
                        .Where( item => item != null ) );
                }
            }
            else
            {
                SQLCmdDef deleteCmd = SQLCmdDef.CreateSQLCmdDef( $"DELETE FROM Missing WHERE IsEpisode AND TmdbId NOT IN (<KEYLIST>)", "<KEYLIST>", missingTMDBids );
                sqlCmds.Add( deleteCmd );
            }

            token.ThrowIfCancellationRequested();

            using( _ = new AutoTimer( $"    Analyze Missing Episodes - Executing Commands", Logger() ) )
            {
                SetProgress( 80 );
                await ExecuteCommandsAsync( sqlCmds ).ConfigureAwait( false );
                SetProgress( 100 );
                Logger().Debug( $"Finished Missing Episodes Analysis" );
            }

            token.ThrowIfCancellationRequested();

            if( nowAvailable.Count != 0 )
            {
                DateTimeOffset? lastUpdated = ( await GetLastUpdatedAsync( EAction.NotifyAvailableToday ).ConfigureAwait( false ) ).when;
                if( lastUpdated == null || lastUpdated.Value.LocalDateTime.Date != DateTimeOffset.Now.LocalDateTime.Date )
                {
                    NotificationSender.SendEpisodesAvailableNotification( nowAvailable, _embyInterfaces );
                }
                await SetLastUpdatedAsync( EAction.NotifyAvailableToday, [ "Task" ], 0 ).ConfigureAwait( false );
            }
        }

        private async Task<(List<SQLCmdDef> cmds, List<string> missingTMDBids, List<string> episodesNowAvailable)> AnalyzeMissingEpisodesAsync( TmdbInterface reader, Series series )
        {
            Logger().Info( $"     Analyzing Series '{series.Name}' - checking for missing episodes" );

            string seriesTmbdId = series.GetProviderId( MetadataProviders.Tmdb );
            if( string.IsNullOrEmpty( seriesTmbdId ) )
                return ([], [], []);

            List<SQLCmdDef> sqlCmds = [];
            List<string> missingTMDBids = [];
            List<string> episodesNowAvailable = [];

            TmdbSeries? tmdbSeries = null;
            AddStreamingProvidersInfo? streamingProviders = null;
            try
            {
                tmdbSeries = await reader.GetRemoteSeriesAsync( seriesTmbdId ).ConfigureAwait( false );
                streamingProviders = await reader.GetStreamingProvidersAsync( Logger(), series ).ConfigureAwait( false );
                sqlCmds.AddRange( streamingProviders?.addProviderCmds ?? [] );
            }
            catch( Exception ex )
            {
                Logger().Error( $"Problem connecting to TMDB - {series.Name} - {seriesTmbdId}" );
                Logger().Error( ex.ToString() );
            }

            if( tmdbSeries == null )
            {
                Logger().Warn( $"Could not find TMDB series for {series.Name} - {seriesTmbdId}" );
                return ([], [], []);
            }

            foreach( TmdbSeason tmdbSeason in tmdbSeries.Seasons )
            {
                if( tmdbSeason.SeasonNumber == 0 && !Plugin.Instance!.Configuration.tvSettings.reportOnMissingSpecials )
                    continue;

                Season? embySeason = EmbyHelperFuncs.GetSeasonFromSeries( series, tmdbSeason.SeasonNumber );

                foreach( TmdbEpisode tmdbEpisode in tmdbSeason.Episodes )
                {
                    await YieldIfHighPriorityActiveAsync().ConfigureAwait( false );

                    string episodeTmdbId = tmdbEpisode.Id;
                    string episodeIdent = $"S{tmdbSeason.SeasonNumber:D2}E{tmdbEpisode.EpisodeNumber:D2}";
                    string episodeAirDate = $"Episode Air Date: Text '{tmdbEpisode.AirDateStr}' - Evaluated '{( tmdbEpisode.AirDate?.ToString() ?? "Invalid Air Date" )}'";
                    Logger().Debug( $"         Checking for episode {episodeIdent} for {series.Name} on server - {episodeAirDate} " );

                    if( HelperFuncs.InvalidDateForMissingAnalysis( tmdbEpisode.AirDate, Plugin.Instance!.Configuration.tvSettings.numDaysFutureForMissing ) )
                    {
                        Logger().Warn( $"         Episode {episodeIdent} for {series.Name} air date from Tmdb could not be computed - {episodeAirDate} " );
                        continue;
                    }

                    Episode? embyEpisode = ( embySeason != null ) ? EmbyHelperFuncs.GetEpisodeFromTmdbId( LibraryManager(), embySeason, episodeTmdbId, tmdbEpisode.EpisodeNumber ) : null;

                    bool isMissing = embyEpisode == null;
#if DEBUG_PLUGIN
                    if( series.Name.Contains( '&' ) )
                        isMissing = true;
#endif

                    if( isMissing )
                    {
                        Logger().Info( $"             {series.Name} - {episodeIdent} is missing - Series ID: {series.Id.ToString()} - {episodeAirDate}" );

                        string key = $"{tmdbSeries.Id}-{tmdbSeason.Id}-{tmdbEpisode.Id}";

                        string title = $"{tmdbSeries.Name} - S{tmdbSeason.SeasonNumber:D2}E{tmdbEpisode.EpisodeNumber:D2} - {tmdbEpisode.Name}";
                        if( tmdbEpisode.AirDate?.LocalDateTime.Date == DateTimeOffset.Now.Date )
                        {
                            episodesNowAvailable.Add( title );
                        }
                        sqlCmds.Add( new SQLCmdDef( kSQLAddToMissing,
                        [
                            ("@Key", key ),
                            ("@TmdbId", tmdbEpisode.Id ),
                            ("@Title", title ),
                            ("@OriginalTitle", string.Empty ),
                            ("@ReleaseDate", HelperFuncs.ToDateTimeParamValue( tmdbEpisode.AirDate ) ),
                            ("@Overview", tmdbEpisode.Overview ),
                            ("@PosterPath", tmdbEpisode.StillPath ),
                            ("@ParentId", series.Id.ToString() ),
                            ("@IsEpisode", true ),
                            ("@SeasonNum", tmdbSeason.SeasonNumber ),
                            ("@EpisodeNum", tmdbEpisode.EpisodeNumber ),
                            ("@StudioNames", JsonSerializer.Serialize(series.Studios)),
                            ("@StreamingProviders", JsonSerializer.Serialize(streamingProviders?.allProviders ?? new object()))
                        ] ) );
                        missingTMDBids.Add( tmdbEpisode.Id );
                    }
                    else
                    {
                        Logger().Debug( $"         Found episode {episodeIdent} for {series.Name} on server" );
                    }

                    _CancellationToken?.ThrowIfCancellationRequested();
                }
            }

            return (sqlCmds, missingTMDBids, episodesNowAvailable);
        }
    }
}
