#if DEBUG
//#define DEBUG_PLUGIN
#endif
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Entities;
using Statistics2026.Configuration;
using Statistics2026.Utilities;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task AnalyzeWatchedMediaDataTaskImplAsync()
        {
            CheckIsValid( ECheckLevel.eUpdate );

            SetProgress( 0 );
            List<User> users = EmbyHelperFuncs.GetAllUsers( _embyInterfaces );
            if( users == null )
                return;
            SetProgress( 100 );

            CancellationToken token = _CancellationToken.GetValueOrDefault();
            token.ThrowIfCancellationRequested();

            Logger().Debug( $"Starting User Watch Data Analysis" );

            if( users.Count != 0 )
            {
                double count = users.Count;
                int completedCount = 0;
                int startedCount = 0;
                double progressWindow = 100.0 / count;

                SetProgress( 0 );
                using( _ = new AutoTimer( $"    Analyze User Watch Data - Getting Commands", Logger() ) )
                {
                    await HelperFuncs.ForEachAsync( Enumerable.Range( 0, users.Count ), HelperFuncs.maxWorkers(), token, async ( index, ct ) =>
                    {
                        await YieldIfHighPriorityActiveAsync( ct ).ConfigureAwait( false );
                        ct.ThrowIfCancellationRequested();

                        User user = users[ index ];
                        if( user == null )
                            return;

                        HelperFuncs.MemoryUsage memoryReport = await HelperFuncs.RunAndReportMemoryAsync(
                            ConfigManager().CommonConfiguration?.EnableDebugLevelLogging ?? false,
                            async () =>
                            {
                                long runTimeMS = 0;
                                int userNum = Interlocked.Increment( ref startedCount );
                                List<SQLCmdDef> currCmds = [];
                                List<Video> allVideosForUser = [];

                                string? userTableName = TableDefs().getUserTableName( user );
                                if( userTableName == null )
                                {
                                    throw new Exception( $"AddWatchedDataForUser: TableDef for {user.Name} is null" );
                                }

                                using( var currTimer = new AutoTimer( $"    Processed User {user.Name}", Logger() ) )
                                {
                                    currTimer.Restart();
                                    (currCmds, allVideosForUser) = await AddWatchedDataForUserAsync( user, userTableName, userNum, users.Count ).ConfigureAwait( false );
                                    runTimeMS = currTimer.ElapsedMilliseconds();
                                }

                                ct.ThrowIfCancellationRequested();

                                using( _ = new AutoTimer( $"    Analyze User Watch Data - Executing Commands for user {user.Name}", Logger() ) )
                                {
                                    currCmds.Add( GetDeleteAllInvalidCmd( allVideosForUser.ConvertAll( item => (BaseItem)item ), userTableName, "ItemId" ) );
                                    await ExecuteCommandsAsync( currCmds, progressPrefix: $"Analyze User Watch Data - {user.Name}" ).ConfigureAwait( false );
                                }

                                int currProgress = Interlocked.Increment( ref completedCount );
                                SetProgress( progressWindow * currProgress );

                                Logger().Info( $"Processed User {user.Name} - {runTimeMS} ms {userNum} of {count}" );
                            } ).ConfigureAwait( false );

                        memoryReport.Report( Logger(), user.Name );
                    } ).ConfigureAwait( false );
                }
            }

            token.ThrowIfCancellationRequested();

            PluginConfiguration config = Statistics2026.Plugin.Instance!.Configuration;
            config.systemSettings.resetPlayCount = false;
            Statistics2026.Plugin.Instance.UpdateConfiguration( config );

            token.ThrowIfCancellationRequested();

            await ComputeUserDataDBStateAsync( true ).ConfigureAwait( false );
            if( !Plugin.Instance.IsDBStateSet( EDBState.eUserDataInitialized ) )
            {
                Logger().Error( "After initializing user watch data, user watch data still doesn't conform." );
            }

            Logger().Debug( $"Finished User Watch Data Analysis" );
        }

        private async Task<(List<SQLCmdDef>, List<Video>)> AddWatchedDataForUserAsync( User? user, string userTableName, int userIndex, int userCount )
        {
            CheckIsValid( ECheckLevel.eUpdate );

            if( user == null )
                throw new ArgumentNullException( "user" );

            PluginConfiguration config = Statistics2026.Plugin.Instance!.Configuration;

            List<Video> allVideosForUser = EmbyHelperFuncs.GetAllEpisodesAndMovies( user, LibraryManager() );
            if( allVideosForUser == null )
            {
                return ([], []);
            }

            //_tableList
            string sql =
                $"INSERT INTO {userTableName} " +
                "(" +
                    "  UserId" +
                    ", ItemId" +
                    ", IsPlayed" +
                    ", Name" +
                    ", PlayCount" +
                    ", LastPlayedDate" +
                    ", IsEpisode" +
                    ", NumEpisodes" +
                    ", IsTVSpecial" +
                    ", SeriesId" +
                ")" +
                " VALUES " +
                "(" +
                    "  @UserId" +
                    ", @ItemId" +
                    ", @IsPlayed" +
                    ", @Name" +
                    ", @PlayCount" +
                    ", @LastPlayedDate" +
                    ", @IsEpisode" +
                    ", @NumEpisodes" +
                    ", @IsTVSpecial" +
                    ", @SeriesId" +
                ") " +
                " ON CONFLICT(ItemId) " +
                " DO UPDATE " +
                " SET " +
                    "  IsPlayed=@IsPlayed" +
                    ", PlayCount=@PlayCount" +
                    ", LastPlayedDate=@LastPlayedDate" +
                    ", TotalTicksPlayed=@TotalTicksPlayed ";

            if( !config.systemSettings.resetPlayCount )
            {
                sql +=
                      " WHERE " +
                      " ItemId=@ItemId AND " +
                      "( ( TotalTicksPlayed IS NULL ) OR ( TotalTicksPlayed == 0 ) ) "
                      ;
            }

            int completedCount = 0;
            int totalVideos = allVideosForUser.Count;

            if( totalVideos == 0 )
            {
                return ([], allVideosForUser);
            }

            var orderedCmds = new SQLCmdDef?[ totalVideos ];
            string userIdStr = user.Id.ToString();
            bool isDebugEnabled = ConfigManager().CommonConfiguration?.EnableDebugLevelLogging ?? false;

            await HelperFuncs.ForEachAsync( Enumerable.Range( 0, totalVideos ), HelperFuncs.maxWorkers(), _CancellationToken.GetValueOrDefault(), async ( index, ct ) =>
            {
                if( ( index % 25 ) == 0 )
                    await YieldIfHighPriorityActiveAsync().ConfigureAwait( false );
                _CancellationToken?.ThrowIfCancellationRequested();

                Video video = allVideosForUser[ index ];
                if( video == null )
                    return;

                bool isPlayed = video.Played;
                int playCount = video.PlayCount;
                bool isFavorite = video.IsFavorite;

                if( config.systemSettings.resetPlayCount )
                    ResetPlayCount( user, video, ref isPlayed, ref playCount, ref isFavorite );

                DateTimeOffset? lastPlayedDate = video.LastPlayedDate;
                var mediaInfo = MediaInfo.CreateMinimal( Logger(), video );
                if( !mediaInfo.aOK )
                    return;

                if( !config.systemSettings.resetPlayCount )
                {
                    isPlayed = mediaInfo.IsPlayed ?? false;
                    playCount = mediaInfo.PlayCount ?? 0;
                }

                orderedCmds[ index ] = new SQLCmdDef( sql,
                [
                    ( "@UserId", userIdStr ),
                    ( "@ItemId", video.Id.ToString() ),
                    ( "@Name", mediaInfo.PrimaryName ),
                    ( "@IsEpisode", mediaInfo.IsEpisode ),
                    ( "@NumEpisodes", mediaInfo.NumEpisodes ),
                    ( "@IsTVSpecial", mediaInfo.IsTVSpecial ),
                    ( "@IsPlayed", isPlayed ),
                    ( "@PlayCount", playCount ),
                    ( "@LastPlayedDate", HelperFuncs.ToDateTimeParamValue( lastPlayedDate.HasValue ? lastPlayedDate.Value : null ) ),
                    ( "@SeriesId", mediaInfo.SeriesId ),
                    ( "@TotalTicksPlayed", mediaInfo.TotalTicksPlayed ),
                ] );

                int currProgress = Interlocked.Increment( ref completedCount );
                if( isDebugEnabled )
                {
                    Logger().Debug( $"User: {user.Name} {userIndex + 1} of {userCount} - Analyzed video '{mediaInfo.DescriptiveName}' - {currProgress} of {totalVideos}" );
                }
            } ).ConfigureAwait( false );

            var sqlCmds = new List<SQLCmdDef>( totalVideos + 1 );
            for( int ii = 0; ii < orderedCmds.Length; ii++ )
            {
                if( orderedCmds[ ii ] != null )
                {
                    sqlCmds.Add( orderedCmds[ ii ]! );
                }
            }

            if( config.systemSettings.resetPlayCount )
            {
                string sqlUpdateTicks =
                    $"UPDATE {userTableName} " +
                    $" SET " +
                    $"  TotalTicksPlayed=(IsPlayed*PlayCount)*Media.RunTimeTicks " +
                    $" FROM Media " +
                    $" WHERE Media.ItemId={userTableName}.ItemId"
                    ;
                sqlCmds.Add( new SQLCmdDef( sqlUpdateTicks ) );

                ValidateResetMapResults( user );
            }

            return (sqlCmds, allVideosForUser);
        }


#if DEBUG_PLUGIN
        private readonly Dictionary<string, (bool hit, int playCount)> _baseCount = new()
                        {
                            { "Rocky", ( false, 100 ) },
                            { "Star Wars", ( false, 200) },
                            { "The Empire Strikes Back", ( false, 100) },
                            { "Return of the Jedi", ( false, 100) },
                            { "Captain America: The First Avenger", ( false, 100) },
                            { "Captain America: Civil War", ( false, 20) },
                            { "Avengers: Endgame", ( false, 30) },
                            { "Top Gun: Maverick", ( false, 30) },
                            { "Caddyshack", ( false, 30) },
                            { "Wonder Woman", ( false, 20) },
                            { "Avengers: Infinity War", ( false, 10) },
                            { "The Avengers", ( false, 10) },
                            { "Fight Club", ( false, 10) },
                            { "Harry Potter and The Sorcerer's Stone", ( false, 10 ) },
                            { "Harry Potter and The Philosopher's Stone", ( false, 10 ) },
                            { "Harry Potter and The Chamber of Secrets", ( false, 10 ) },
                            { "Harry Potter and The Goblet of Fire", ( false, 10 ) },
                            { "Harry Potter and The Prisoner of Azkaban", ( false, 10 ) },
                            { "Harry Potter and The Order of the Phoenix", ( false, 10 ) },
                            { "Harry Potter and The Half-Blood Prince", ( false, 10 ) },
                            { "Harry Potter and The Deathly Hallows: Part 1", ( false, 10 ) },
                            { "Harry Potter and The Deathly Hallows: Part 2", ( false, 10 ) },
                            { "Tropic Thunder", ( false, 8) },
                            { "Ready Player One", ( false, 5) },
                            { "Rudy", ( false, 5) },
                            { "Free Guy", ( false, 4) },
                            { "Baby Driver", ( false, 3) },

                            { "The Sopranos", ( false, 20) },
                            { "Band of Brothers", ( false, 15) },
                            { "Sons of Anarchy", ( false, 10) },
                            { "Seinfeld", ( false, 5) },
                            { "South Park", ( false, 5) },
                            { "Better Call Saul", ( false, 5) },
                            { "Entourage", ( false, 5) },
                            { "Reacher", ( false, 2) },
                            { "Silicon Valley", ( false, 2) },
                            { "House", ( false, 2) },
                            { "Mr. Robot", ( false, 2) },
                            { "Schoolhouse Rock!", ( false, 2) },
                        };
        private static bool ResetMapFixed = false;

        private void FixResetMap()
        {
            if( ResetMapFixed )
                return;
            var tmp = new Dictionary<string, (bool, int)>( _baseCount );
            _baseCount.Clear();
            foreach( var curr in tmp )
            {
                _baseCount[ curr.Key.ToLower() ] = curr.Value;
            }

            ResetMapFixed = true;
        }
#endif

        private void ValidateResetMapResults( User user )
        {
#if DEBUG_PLUGIN
            if( user == null || user.Name != "scott" )
                return;

            _ = Statistics2026.Plugin.Instance!.Configuration;
            foreach( var curr in _baseCount )
            {
                if( curr.Value.hit == false )
                {
                    Logger().Warn( $"Video {curr.Key} not hit for scott" );
                }
            }
#endif
        }

        private (bool isCustomUser, bool justReturn) CustomResetForUser( Video video, User user, int playCount, ref int? newPlayCount, bool isPlayed, ref bool? newIsPlayed, bool isFavorite, ref bool? newFavorite )
        {
#if DEBUG_PLUGIN
            if( user.Name == "scott" )
            {
                var name = video!.Name;
                if( video is Episode episode )
                {
                    name = episode.Series.Name;
                }

                if( _baseCount.TryGetValue( name.ToLower(), out var pc ) )
                {
                    newPlayCount = pc.playCount;
                    _baseCount[ name.ToLower() ] = (true, pc.playCount);
                    newFavorite = true;
                }
                else
                {
                    if( playCount > 0 && !isPlayed )
                    {
                        newIsPlayed = true;
                        newPlayCount = 1;
                    }

                    newFavorite = false;
                }
                return (true, false);
            }
            else if( user.Name == "amy" )
            {
                var name = video!.Name;
                if( video is Episode episode )
                {
                    name = episode.Series.Name;
                }

                if( !isPlayed && playCount > 0 )
                {
                    newIsPlayed = true;
                    newPlayCount = playCount;
                }
                else if( name.StartsWith( "Outlander" ) )
                {
                    return (true, true);
                }
                return (true, false);
            }
#endif
            return (false, false);
        }

        private void ResetPlayCount( User user, Video video, ref bool isPlayed, ref int playCount, ref bool isFavorite )
        {
            CheckIsValid( ECheckLevel.eUpdate );

#if DEBUG_PLUGIN
            FixResetMap();
#endif

            bool? newIsPlayed = null;
            int? newPlayCount = null;
            DateTimeOffset? newLastPlayedDate = null;
            bool? newHideFromResume = null;
            bool? newFavorite = null;
            bool updateLastPlayedDate = false;

            UserItemData userData = UserDataManager().GetUserData( user, video );
            if( userData == null )
                return;

            if( user.Policy.IsAdministrator )
            {
                newIsPlayed = true;
                newPlayCount = 0;
                newLastPlayedDate = null;
                updateLastPlayedDate = true;
                newHideFromResume = true;
                newFavorite = false;
            }
            else
            {
                (bool isCustom, bool justReturn) = CustomResetForUser( video, user, playCount, ref newPlayCount, isPlayed, ref newIsPlayed, isFavorite, ref newFavorite );

                if( justReturn )
                {
                    return;
                }

                if( !isCustom )
                {
                    if( playCount > 0 && !isPlayed )
                    {
                        newIsPlayed = true;
                        newPlayCount = 1;
                    }
                }
            }

            bool update = false;
            if( newIsPlayed != null && ( userData.Played != newIsPlayed.Value ) )
            {
                userData.Played = newIsPlayed.Value;
                isPlayed = newIsPlayed.Value;
                update = true;
            }

            if( newPlayCount != null && ( userData.PlayCount != newPlayCount.Value ) )
            {
                userData.PlayCount = newPlayCount.Value;
                playCount = newPlayCount.Value;
                update = true;
            }

            if( updateLastPlayedDate )
            {
                bool wasIsNull = userData.LastPlayedDate == null;
                bool nowIsNull = newLastPlayedDate == null;
                if( wasIsNull != nowIsNull )
                {
                    userData.LastPlayedDate = newLastPlayedDate;
                    update = true;
                }
            }

            if( newHideFromResume != null && ( userData.HideFromResume != newHideFromResume.Value ) )
            {
                userData.HideFromResume = newHideFromResume.Value;
                update = true;
            }

            if( newFavorite != null && ( userData.IsFavorite != newFavorite.Value ) )
            {
                userData.IsFavorite = newFavorite.Value;
                update = true;
            }

            _CancellationToken?.ThrowIfCancellationRequested();

            if( !update )
                return;

            UserDataManager().SaveUserData( user, video, userData, UserDataSaveReason.Import, _CancellationToken ?? CancellationToken.None );
        }
    }
}
