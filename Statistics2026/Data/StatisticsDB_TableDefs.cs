using MediaBrowser.Controller.Entities;
using SQLitePCL.pretty;
using Statistics2026.Configuration;
using Statistics2026.Utilities;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace Statistics2026.Data
{
    public class TableDefs
    {
        public const string sUserMediaTablePrefix = "UserMedia_";
        private readonly Dictionary<string, TableDef> _tableMap = [];
        private List<TableDef> _tableList = [];
        private TableDef? _userMediaTemplate = null;
        private Statistics2026DB? _db = null;
        private readonly EmbyInterfaces? _embyInterfaces = null;

        public TableDefs( EmbyInterfaces embyInterfaces )
        {
            _embyInterfaces = embyInterfaces ?? throw new ArgumentNullException( "embyInterfaces is null." );
            ConstructTables();
        }

        public void SetDatabase( Statistics2026DB db )
        {
            _db = db ?? throw new ArgumentNullException( "db is null." );
            if( !_db.HasConnection() )
                throw new ArgumentNullException( "db has no connection." );
        }

        private void ConstructTables()
        {
            _tableList =
            [
                new TableDef("LastUpdateTable",
                    [
                        new TableColDef( "Action", "TEXT", true, true, "System" ),
                        new TableColDef( "LastUpdated", "DATETIME", false ),
                        new TableColDef( "Reason", "TEXT", false ),
                        new TableColDef( "RunTimeMS", "INT", false ),
                        new TableColDef( "Version", "TEXT", false ),
                        new TableColDef( "BuildDate", "DATETIME", false )
                    ]
                )
                {
                    ValidationRequiresData = false,
                },
                new TableDef("StatusInfo",
                    [
                        new TableColDef( "LastUpdated", "DATETIME", false ),
                        new TableColDef( "Version", "TEXT", false ),
                        new TableColDef( "BuildDate", "DATETIME", false )
                    ]
                ){ DeprecatedTable = true },

                new TableDef("Media",
                    [
                        new TableColDef( "ItemId", "TEXT", true, true ),
                        new TableColDef( "PrimaryName", "TEXT", true ),
                        new TableColDef( "SortName", "TEXT", false ),
                        new TableColDef( "SecondaryName", "TEXT", false ),
                        new TableColDef( "StartYear", "INT", false ),
                        new TableColDef( "IsEpisode", "BOOLEAN", false ),
                        new TableColDef( "IsTVSpecial", "BOOLEAN", false ),
                        new TableColDef( "SeriesId", "TEXT", false ),
                        new TableColDef( "Season", "INT", false ),
                        new TableColDef( "Episode", "INT", false ),
                        new TableColDef( "NumEpisodes", "INT", false ),
                        new TableColDef( "ResolutionBase", "TEXT", false ),
                        new TableColDef( "ResolutionWidth", "INT", false ),
                        new TableColDef( "ResolutionHeight", "INT", false ),
                        new TableColDef( "ResolutionDetail", "TEXT", false ){DeprecatedColumn=true},
                        new TableColDef( "Codec", "TEXT", false ),
                        new TableColDef( "DolbyVisionProfile", "TEXT", false ),
                        new TableColDef( "SubtitleCodec", "TEXT", false ),
                        new TableColDef( "SubtitleCodecBinary", "BOOLEAN", false ),
                        new TableColDef( "StudioNames", "TEXT", false ),  // json array of text
                        new TableColDef( "Genres", "TEXT", false ), // json array of text
                        new TableColDef( "StreamingProviders", "TEXT", false ){FormerColumnName="StreamingServices"}, // json array of text
                        new TableColDef( "ActorIds", "TEXT", false ), // json array of text
                        new TableColDef( "ServerLocation", "TEXT", false ),
                        new TableColDef( "FileSize", "INT", false),
                        new TableColDef( "ImageUrl", "TEXT", false ),
                        new TableColDef( "RunTimeTicks", "INT", false ),
                        new TableColDef( "Rating", "REAL", false ),
                        new TableColDef( "TotalBitrate", "INT", false ),
                        new TableColDef( "PremiereDate", "DATETIME", false ),
                        new TableColDef( "DateAdded", "DATETIME", false ),
                        new TableColDef( "Validation", "TEXT", false )
                    ]
                ),

                new TableDef("Series",
                    [
                        new TableColDef( "ItemId", "TEXT", true, true ),
                        new TableColDef( "Name", "TEXT", true ),
                        new TableColDef( "SortName", "TEXT", false ),
                        new TableColDef( "PremiereDate", "DATETIME", false ),
                        new TableColDef( "NumEpisodes", "INT", false ),
                        new TableColDef( "NumSpecials", "INT", false ),
                        new TableColDef( "NumSeasons", "INT", false ),
                        new TableColDef( "HasSpecials", "BOOLEAN", false ),
                        new TableColDef( "DateAdded", "DATETIME", false ),
                        new TableColDef( "ImageUrl", "TEXT", false ),
                        new TableColDef( "FileSize", "INT", false),
                        new TableColDef( "RunTimeTicks", "INT", false ),
                        new TableColDef( "Rating", "REAL", false ),
                        new TableColDef( "Status", "TEXT" , false ),
                        new TableColDef( "AverageBitrate", "INT", false ),
                        new TableColDef( "StreamingProviders", "TEXT", false ){FormerColumnName="StreamingServices"}, // json array
                        new TableColDef( "ServerLocation", "TEXT", false ),
                    ]
                ),
                new TableDef("SeriesFilterList",
                    [
                        new TableColDef( "SeriesId", "TEXT", true ),
                        new TableColDef( "UserId", "TEXT", true, false, "<DEFAULT>" ),
                        new TableColDef( "TrackSeries", "BOOLEAN", false ),
                        new TableColDef( "TrackSpecials", "BOOLEAN", false ),
                        new TableColDef( "MinSeason", "INT", false ),
                        new TableColDef( "MaxSeason", "INT", false ),
                    ]
                )
                {
                    ValidationRequiresData = false,
                    CompositeIndex = new List<string>(){ "SeriesId", "UserId" }
                },
                new TableDef("Users",
                    [
                        new TableColDef( "UserId", "TEXT", true, true ),
                        new TableColDef( "UserName", "TEXT", true ),
                        new TableColDef( "ConnectUserId", "TEXT", false ),
                        new TableColDef( "IsAdministrator", "BOOLEAN", false ),
                        new TableColDef( "TotalTimeWatched", "INT", false ){DeprecatedColumn=true },
                        new TableColDef( "TotalWatchableTime", "INT", false ){DeprecatedColumn=true },
                        new TableColDef( "MediaTableName", "TEXT", false)
                    ]
                ),
                new TableDef("People",
                    [
                        new TableColDef( "ItemId", "TEXT", true, true ),
                        new TableColDef( "Name", "TEXT", false ),
                    ]
                ){ ValidationRequiresData = false },
                new TableDef("Missing",
                    [
                        new TableColDef( "Key", "TEXT", true, true),
                        new TableColDef( "TmdbId", "TEXT", true ),
                        new TableColDef( "Title", "TEXT", false ),
                        new TableColDef( "OriginalTitle", "TEXT", false ),
                        new TableColDef( "ReleaseDate", "DATETIME", false ),
                        new TableColDef( "Overview", "TEXT", false ),
                        new TableColDef( "PosterPath", "TEXT", false ),
                        new TableColDef( "ParentId", "TEXT", false ), // always an emby item id, could be series or collection id
                        new TableColDef( "IsEpisode", "BOOLEAN", true),
                        new TableColDef( "SeasonNum", "INT", false ),
                        new TableColDef( "EpisodeNum", "INT", false ),
                        new TableColDef( "StudioNames", "TEXT", false ),
                        new TableColDef( "StreamingProviders", "TEXT", false ){FormerColumnName="StreamingServices"}, // json array of text
                    ]
                ){ ValidationRequiresData = false },
                new TableDef("Collections",
                    [
                            new TableColDef( "ItemId", "TEXT", true, true),
                            new TableColDef( "TmdbId", "TEXT", false ),
                            new TableColDef( "Name", "TEXT", true ),
                            new TableColDef( "SortName", "TEXT", true ),
                            new TableColDef( "ImageUrl", "TEXT", true ),
                            new TableColDef( "NumMovies", "INT", false ),
                    ]
                ),
                new TableDef("CollectionMembership",
                    [
                        new TableColDef( "CollectionId", "TEXT", true ),
                        new TableColDef( "ItemId", "TEXT", true ),
                        new TableColDef( "CollectionName", "TEXT", false ) // for debugging purposes
                        {
                            DeprecatedColumn = true
                        }
                    ]
                )
                {
                    CompositeIndex = new List<string>(){"CollectionId", "ItemId" }
                },
                new TableDef("CachedStats",
                    [
                        new TableColDef( "LongestSeries", "TEXT", false ),
                        new TableColDef( "ShortestSeries", "TEXT", false ),
                        new TableColDef( "LargestSeries", "TEXT", false ),
                        new TableColDef( "SmallestSeries", "TEXT", false ),
                        new TableColDef( "TotalTVStudioCount", "INT", false ),
                        new TableColDef( "LongestMovie", "TEXT", false ),
                        new TableColDef( "ShortestMovie", "TEXT", false ),
                        new TableColDef( "LargestMovie", "TEXT", false ),
                        new TableColDef( "SmallestMovie", "TEXT", false ),
                        new TableColDef( "TotalMovieStudioCount", "INT", false ),
                    ]
                ){ DeprecatedTable = true },
                new TableDef("CachedWatchedAnalysis",
                    [
                        new TableColDef( "ItemId", "TEXT", false ),
                        new TableColDef( "Name", "TEXT", false ),
                        new TableColDef( "ImageUrl", "TEXT", false ),
                        new TableColDef( "NumEpisodes", "INT", false ),
                        new TableColDef( "NumWatched", "INT", false ),
                        new TableColDef( "PercentWatchedPerUser", "DOUBLE", false ),
                    ]
                ){ DeprecatedTable = true },
                new TableDef("UserVideoList",
                    [
                        new TableColDef( "ItemId", "TEXT", false ),
                        new TableColDef( "Name", "TEXT", false ),
                        new TableColDef( "ImageUrl", "TEXT", false ),
                        new TableColDef( "NumEpisodes", "INT", false ),
                        new TableColDef( "NumWatched", "INT", false ),
                        new TableColDef( "PercentWatchedPerUser", "DOUBLE", false ),
                    ]
                ){ DeprecatedTable = true },
                new TableDef( "StreamingProviders",
                [
                    new TableColDef( "ProviderId", "INT", false, true ),
                    new TableColDef( "ProviderTLA", "TEXT", false ),
                    new TableColDef( "Name", "TEXT", true, false ),
                    new TableColDef( "LogoPath", "TEXT", false, false ),
                    new TableColDef( "DisplayPriority", "INT", true, false, "32767" ),
                    new TableColDef( "UrlTemplate", "TEXT", false ){ DeprecatedColumn=true }
                ])
            ];

            _userMediaTemplate = new TableDef( $"{sUserMediaTablePrefix}<USER_ID>",
                    [
                        new TableColDef( "UserId", "TEXT", true ), // user
                        new TableColDef( "ItemId", "TEXT", true, true ), // video item
                        new TableColDef( "Name", "TEXT", false ), // Name of the show to reduce joins
                        new TableColDef( "IsPlayed", "BOOLEAN", false ),
                        new TableColDef( "PlayCount", "INT", false ),
                        new TableColDef( "LastPlayedDate", "DATETIME", false ),
                        new TableColDef( "StartTickPos", "INT", false) { DeprecatedColumn = true},
                        new TableColDef( "EndTickPos", "INT", false ) { DeprecatedColumn = true},
                        new TableColDef( "TotalTicksPlayed", "INT", false ) { FormerColumnName = "TotalTicks"},
                        new TableColDef( "IsEpisode", "BOOLEAN", false ),
                        new TableColDef( "NumEpisodes", "INT", false ), // for multi episode media
                        new TableColDef( "IsTVSpecial", "BOOLEAN", false ),
                        new TableColDef( "SeriesId", "TEXT", false ) // if episode add seriesid
                    ]
                );

            foreach( TableDef tableDef in _tableList )
            {
                if( tableDef.DeprecatedTable )
                    continue;

                _tableMap[ tableDef.Name ] = tableDef;
            }
        }

        public List<string> tableNames()
        {
            var retVal = new List<string>();
            foreach( TableDef table in _tableList )
            {
                if( table.DeprecatedTable )
                    continue;
                retVal.Add( table.Name );
            }

            return retVal;
        }

        public List<TableColDef> UserMediaUsageColumnDefs()
        {
            return _userMediaTemplate!.Columns;
        }

        private async Task<(string tableCmd, List<SQLCmdDef> cmds)> GetCreateTableCmdsAsync( TableDef.EAction action, TableDef tableDef, string? overrideTableName = null )
        {
            if( _db == null )
                throw new NullReferenceException( $"_db is null" );

            string? tableCmd = null;
            List<SQLCmdDef> sqlCmds = [];
            Dictionary<string, HelperFuncs.ColumnInfo> currentColumns = await HelperFuncs.ColumnInfosAsync( _db, overrideTableName ?? tableDef.Name ).ConfigureAwait( false );

            if( ( await tableDef.TableNeedsRebuildAsync( _db, overrideTableName ).ConfigureAwait( false ) ) )
            {
                tableCmd = "Rebuilding";
                sqlCmds.AddRange( await tableDef.RebuildTableAsync( _db, overrideTableName ).ConfigureAwait( false ) );
            }
            else
            {
                if( tableDef.DeprecatedTable )
                    tableCmd = "Deprecating";
                else
                    tableCmd = ( await HelperFuncs.TableExistsAsync( _db, overrideTableName ?? tableDef.Name ).ConfigureAwait( false ) ) ? "Altering/Confirming" : "Creating";
                sqlCmds.AddRange( tableDef.GetSQLCommands( action, currentColumns ) );
            }
            return (tableCmd, sqlCmds);
        }

        public async Task CreateTablesAsync( TableDef.EAction action, CancellationToken? cancellationToken, Func<double, bool> setProgress )
        {
            CheckIsValid();
            if( action != TableDef.EAction.eRecreate && action != TableDef.EAction.eCreate )
                throw new InvalidEnumArgumentException( $"Action must be {TableDef.EAction.eRecreate} or {TableDef.EAction.eCreate}" );

            if( Plugin.Instance == null )
                throw new NullReferenceException( $"Plugin.Instance is null" );

            if( !Plugin.Instance.IsDBStateSet( EDBState.eSystemTablesCreated ) )
            {
                using( _ = new AutoTimer( $"Creating/Updating System Databases", _embyInterfaces.Logger() ) )
                {
                    List<SQLCmdDef> sqlCmds = [];
                    setProgress( 0 );

                    for( int ii = 0; ii < _tableList.Count; ii++ )
                    {
                        TableDef tableDef = _tableList[ ii ];
                        (string tableCmd, List<SQLCmdDef> cmds) = await GetCreateTableCmdsAsync( action, tableDef ).ConfigureAwait( false );
                        sqlCmds.AddRange( cmds );
                        if( !setProgress( 80.0 * ( (double)( ii + 1 ) / _tableList.Count ) ) )
                        {
                            _embyInterfaces.Logger().Debug( $"{tableCmd} System Table - {ii + 1} of {_tableList.Count} - {tableDef.Name}" );
                        }
                        cancellationToken?.ThrowIfCancellationRequested();
                    }

                    setProgress( 80 );
                    cancellationToken?.ThrowIfCancellationRequested();

                    PluginConfiguration config = Statistics2026.Plugin.Instance!.Configuration;
                    if( config.systemSettings.resetPlayCount && action == TableDef.EAction.eRecreate && _userMediaTemplate != null )
                    {
                        sqlCmds.AddRange( await DropAllUserMediaCmdsAsync().ConfigureAwait( false ) );
                        Plugin.Instance.RemoveDBState( EDBState.eUserTablesCreated | EDBState.eUserDataInitialized );
                    }

                    using( _ = new AutoTimer( $"Executing Create System Tables commands", _embyInterfaces.Logger() ) )
                    {
                        await _db.ExecuteCommandsAsync( sqlCmds, progressPrefix: "Creating System Tables", paginateCommands: false ).ConfigureAwait( false );
                    }

                    Plugin.Instance.AddDBState( EDBState.eSystemTablesCreated );
                }
            }

            await InitWatchedMediaTablesAsync( cancellationToken, setProgress ).ConfigureAwait( false );
        }

        public TableDef? getTableDef( string tableName, bool isUserMediaTable = false, User? user = null )
        {
            if( isUserMediaTable )
            {
                return getUserMediaTableDef( user );
            }

            if( _tableMap.TryGetValue( tableName, out TableDef? tableDef ) )
            {
                return tableDef;
            }
            return null;
        }

        public TableDef? getUserMediaTableDef( User? user = null )
        {
            if( user == null )
                return null;
            if( _userMediaTemplate == null )
                return null;

            string? tableName = getUserTableName( user );
            var retVal = new TableDef( _userMediaTemplate );
            return retVal;
        }

        public Task ClearTableAsync( string tableName )
        {
            CheckIsValid();

            List<SQLCmdDef> sqlCmds = [];
            TableDef? tableDef = getTableDef( tableName );
            if( tableDef != null )
            {
                sqlCmds.AddRange( tableDef.GetSQLCommands( TableDef.EAction.eClear ) );
            }
            else
            {
                sqlCmds.Add( new SQLCmdDef( TableDef.clearTable( tableName ) ) );
            }

            return _db.ExecuteCommandsAsync( sqlCmds );
        }

        public List<SQLCmdDef> DropTableCmds( string tableName )
        {
            TableDef? tableDef = getTableDef( tableName );
            if( tableDef != null )
            {
                List<SQLCmdDef> sqlCmds = tableDef.GetSQLCommands( TableDef.EAction.eDrop );
                return sqlCmds;
            }

            return [ new SQLCmdDef( TableDef.dropTable( tableName ) ) ];
        }

        public Task DropTableAsync( string tableName )
        {
            CheckIsValid();

            List<SQLCmdDef> cmds = DropTableCmds( tableName );
            return _db.ExecuteCommandsAsync( cmds );
        }

        public async Task<List<string>> AllTablesAsync( (string regex, bool like)? regex = null )
        {
            CheckIsValid();

            var retVal = new List<string>();
            var clauses = new List<string>() { "type='table'", "name NOT LIKE 'sqlite_%'" };
            if( regex != null )
            {
                string clause = "name " + ( regex.Value.like ? "LIKE" : "NOT LIKE" ) + " '" + regex.Value.regex + "'";
                clauses.Add( clause );
            }

            string sql = "SELECT name FROM sqlite_master " + HelperFuncs.JoinWhereClauses( clauses );

            await _db.ExecuteCommandAsync( new SQLCmdDef( sql ), statement =>
            {
                IResultSet row = statement.Current;
                retVal.Add( row.GetString( 0 ) );
                return Task.FromResult( true );
            } ).ConfigureAwait( false );
            return retVal;
        }

        public async Task<List<SQLCmdDef>> DropAllUserMediaCmdsAsync()
        {
            var retVal = new List<SQLCmdDef>();
            if( _userMediaTemplate == null )
                return retVal;

            List<string> tables = await AllUserMediaTablesAsync( false ).ConfigureAwait( false );

            foreach( string table in tables )
                retVal.AddRange( DropTableCmds( table ) );

            return retVal;
        }

        public async Task<List<string>> AllUserMediaTablesAsync( bool existingOnly = true )
        {
            CheckIsValid();

            if( existingOnly )
                return await AllTablesAsync( (regex: $"{sUserMediaTablePrefix}%", like: true) ).ConfigureAwait( false );
            else
            {
                List<User> users = EmbyHelperFuncs.GetAllUsers( _embyInterfaces );

                HashSet<string> tableNameSet = [];
                foreach( User user in users ?? [] )
                {
                    string? tableName = getUserTableName( user );
                    if( tableName != null )
                        tableNameSet.Add( tableName );
                }
                return tableNameSet.ToList();
            }
        }

        public User? getUserForTableName( string tableName )
        {
            CheckIsValid();
            if( !tableName.StartsWith( sUserMediaTablePrefix ) )
                return null;

            string idString = tableName.Substring( sUserMediaTablePrefix.Length );
            var guid = new Guid( idString );

            return _embyInterfaces.GetUserById( guid );

        }

        public string? getUserTableName( User? user )
        {
            CheckIsValid();

            return user == null ? null : getUserTableName( user.Id.ToString() );
        }

        public string getUserTableName( string userId )
        {
            CheckIsValid();

            userId = userId.ToString().Replace( "-", string.Empty );
            return $"{sUserMediaTablePrefix}{userId}";
        }

        public async Task InitWatchedMediaTablesAsync( CancellationToken? cancellationToken, Func<double, bool> setProgress )
        {
            CheckIsValid();

            if( Plugin.Instance == null )
                throw new NullReferenceException( $"Plugin.Instance is null" );

            if( !Plugin.Instance.IsDBStateSet( EDBState.eUserTablesCreated ) )
            {
                using( _ = new AutoTimer( $"Creating User Tables", _embyInterfaces.Logger() ) )
                {
                    List<User> users = EmbyHelperFuncs.GetAllUsers( _embyInterfaces );
                    if( users == null )
                    {
                        return;
                    }

                    var sqlCmds = new List<SQLCmdDef>();
                    double curr = 0.0;
                    double count = users.Count;

                    using( _ = new AutoTimer( $"    Analyze User Watch Data - Getting Init Table Commands", _embyInterfaces.Logger() ) )
                    {
                        curr = 0;
                        foreach( User user in users )
                        {
                            (string tableCmd, string tableName, List<SQLCmdDef> cmds) = await GetInitWatchedMediaTableCommandsAsync( user ).ConfigureAwait( false );

                            sqlCmds.AddRange( cmds );

                            if( !setProgress( 80.0 * ( (double)( curr + 1 ) / _tableList.Count ) ) )
                            {
                                _embyInterfaces.Logger().Debug( $"{tableCmd} User Table - {curr + 1} of {users.Count} - {tableName}" );
                            }

                            cancellationToken?.ThrowIfCancellationRequested();
                            curr++;
                        }

                        cancellationToken?.ThrowIfCancellationRequested();
                    }

                    setProgress( 80 );
                    await _db.ExecuteCommandsAsync( sqlCmds, progressPrefix: "Creating User Tables" ).ConfigureAwait( false );
                    setProgress( 100 );

                    Plugin.Instance.AddDBState( EDBState.eUserTablesCreated );
                }
            }
        }


        [MemberNotNull( nameof( _userMediaTemplate ), nameof( _db ), nameof( _embyInterfaces ) )]
        public void CheckIsValid()
        {
            if( _userMediaTemplate == null )
                throw new Exception( $"_userMediaTemplate is null" );
            if( _db == null )
                throw new Exception( $"_db is null" );
            if( _embyInterfaces == null )
                throw new Exception( $"_embyInterfaces is null" );
        }

        public async Task<(string tableCmd, string tableName, List<SQLCmdDef> cmds)> GetInitWatchedMediaTableCommandsAsync( User? user )
        {
            CheckIsValid();

            if( user == null )
                throw new Exception( $"GetInitWatchedMediaTableCommands: User is null" );

            string? userTableName = getUserTableName( user );
            if( userTableName == null )
                return (string.Empty, string.Empty, []);

            (string tableCmd, List<SQLCmdDef> cmds) = await GetCreateTableCmdsAsync( TableDef.EAction.eCreate, _userMediaTemplate, userTableName ).ConfigureAwait( false );

            for( int ii = 0; ii < cmds.Count(); ++ii )
            {
                var cmd = new SQLCmdDef( cmds[ ii ] );
                cmd.Replace( $"{sUserMediaTablePrefix}<USER_ID>", userTableName );
                cmds[ ii ] = cmd;
            }

            return (tableCmd, userTableName, cmds);
        }
    }
}
