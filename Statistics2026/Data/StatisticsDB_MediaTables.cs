using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Querying;
using ServiceStack;
using SQLitePCL.pretty;
using Statistics2026.Configuration;
using Statistics2026.Responses;
using Statistics2026.Services;
using Statistics2026.Utilities;
using System.Text.RegularExpressions;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public enum EWhichMediaList
        {
            eOnServer = 0x01,
            eMissing = 0x02,
            eEpisodes = 0x10,
            eMovies = 0x20,
            eEpisodesOnServer = eEpisodes | eOnServer,
            eEpisodesMissing = eEpisodes | eMissing,
            eMoviesOnServer = eMovies | eOnServer,
            eMoviesMissing = eMovies | eMissing,
        };

        public string ToString( EWhichMediaList mediaList )
        {
            List<string> retVal = [];
            if( ( mediaList & EWhichMediaList.eEpisodes ) != 0 )
                retVal.Add( "Episodes" );

            if( ( mediaList & EWhichMediaList.eMovies ) != 0 )
                retVal.Add( "Episodes" );

            if( ( mediaList & EWhichMediaList.eOnServer ) != 0 )
                retVal.Add( "OnServer" );

            if( ( mediaList & EWhichMediaList.eMissing ) != 0 )
                retVal.Add( "Missing" );

            return string.Join( ", ", retVal );
        }

        public enum EMediaTableResponseColumns
        {
            eMissing,
            eTitle,
            eSortName,
            ePremiereDate,
            eStudioNames,
            eStreamingProviders,
            eResolutionDetail,
            eCodec,
            eDolbyVisionProfile,
            eSubtitleCodec,
            eServerLocation,
            eItemId,
            eItemImageUrl,
            eParentInfoJSON,
            ePosterPath,
            eSeasonNum,
            eEpisodeNum,
            eParentId, // empty if on server
            eParentName,
            eResolutionWidth,
            eResolutionHeight,
            eValidation
        };

        private string getMediaTableResponseMissingCmd( EWhichMediaList whichMedia, bool filterOutFuture )
        {
            bool episodes = ( whichMedia & EWhichMediaList.eEpisodes ) != 0;

            List<string> columns = [];
            columns.Add( "1 as IsMissing" );
            columns.Add( "Missing.Title AS Title" );
            columns.Add( "Missing.Title AS SortName" );
            columns.Add( "Missing.ReleaseDate AS PremiereDate" );
            columns.Add( "Missing.StudioNames" );
            columns.Add( "Missing.StreamingProviders AS StreamingProviders" );
            columns.Add( "'' AS ResolutionDetail" );
            columns.Add( "'' AS Codec" );
            columns.Add( "'' AS DolbyVisionProfile" );
            columns.Add( "'' AS SubtitleCodec" );
            columns.Add( "'' AS ServerLocation" );
            columns.Add( "'' AS ItemId" );
            columns.Add( "'' AS ImageURL" );

            string parentTableName = episodes ? "Series" : "Collections";
            columns.Add(
                $"'[' || \n" +
                $"   GROUP_CONCAT( \n" +
                $"                json_object(  'id',        {parentTableName}.ItemId\n" +
                $"                            , 'name',      {parentTableName}.Name\n" +
                $"                            , 'sort_name', {parentTableName}.SortName\n" +
                $"                            , 'url',       {parentTableName}.ImageUrl\n" +
                $"                           )\n" +
                $"   )\n" +
                "|| ']' AS ParentInfo"
                );

            columns.Add( "Missing.PosterPath AS PosterPath" );
            columns.Add( "Missing.SeasonNum AS SeasonNum" );
            columns.Add( "Missing.EpisodeNum AS EpisodeNum" );
            columns.Add( "Missing.ParentId AS ParentId" );
            columns.Add( $"{parentTableName}.Name AS ParentName" );
            columns.Add( "0 AS ResolutionWidth" );
            columns.Add( "0 AS ResolutionHeight" );
            columns.Add( "NULL AS Validation" );

            string from = "Missing";
            List<string> joins = [];
            List<string> whereClauses = [];

            if( episodes )
            {
                joins.Add( "LEFT JOIN Series ON Series.ItemId=Missing.ParentId" );
                whereClauses.Add( "Missing.IsEpisode" );
            }
            else
            {
                joins.Add( "LEFT JOIN Collections ON Collections.ItemId=Missing.ParentId" );
                whereClauses.Add( "NOT Missing.IsEpisode" );
            }

            if( filterOutFuture )
            {
                whereClauses.Add( "ReleaseDate < date('now', '+1 day')" );
            }

            var groupByClauses = new List<string>() { "Missing.Title" };
            string retVal = SQLCmdDef.CreateCmd( from, columns, joins, whereClauses, groupByClauses, null );
            return retVal;
        }

        private string getMediaTableResponseCmd( EWhichMediaList whichMedia )
        {
            bool episodes = ( whichMedia & EWhichMediaList.eEpisodes ) != 0;

            List<string> columns = [];
            columns.Add( "0 as IsMissing" );
            columns.Add( episodes ? "Media.PrimaryName || ' - S' || printf( '%02d', Media.Season ) || 'E' || printf('%02d', Media.Episode) || ' - ' || Media.SecondaryName AS Title" : "Media.PrimaryName AS Title" );
            columns.Add( "Media.SortName as SortName" );
            columns.Add( "Media.PremiereDate AS PremiereDate" );
            columns.Add( "Media.StudioNames AS StudioNames" );
            if( episodes )
                columns.Add( "Series.StreamingProviders AS StreamingProviders" );
            else
                columns.Add( "Media.StreamingProviders AS StreamingProviders" );
            columns.Add( "CONCAT(Media.ResolutionBase, ' (', ResolutionWidth, 'x', ResolutionHeight, ')') AS ResolutionDetail" );
            columns.Add( "Media.Codec AS Codec" );
            columns.Add( "Media.DolbyVisionProfile AS DolbyVisionProfile" );
            columns.Add( "CONCAT(Media.SubtitleCodec, ' (', IIF(Media.SubtitleCodecBinary, 'Binary', 'Text'), ')') AS SubtitleCodec" );
            columns.Add( "Media.ServerLocation AS ServerLocation" );
            columns.Add( "Media.ItemId AS ItemId" );
            columns.Add( "Media.ImageUrl AS ImageUrl" );

            string parentTableName = episodes ? "Series" : "Collections";
            columns.Add(
                $"'[' || \n" +
                $"   GROUP_CONCAT( \n" +
                $"                json_object(  'id',        {parentTableName}.ItemId\n" +
                $"                            , 'name',      {parentTableName}.Name\n" +
                $"                            , 'sort_name', {parentTableName}.SortName\n" +
                $"                            , 'url',       {parentTableName}.ImageUrl\n" +
                $"                           )\n" +
                $"   )\n" +
                "|| ']' AS ParentInfo"
                );

            columns.Add( "'' AS PosterPath" );
            columns.Add( "Media.Season AS SeasonNum" );
            columns.Add( "Media.Episode AS EpisodeNum" );
            columns.Add( "'' AS ParentId" );
            columns.Add( $"{parentTableName}.Name AS ParentName" );
            columns.Add( "ResolutionWidth AS ResolutionWidth" );
            columns.Add( "ResolutionHeight AS ResolutionHeight" );
            columns.Add( "Validation AS Validation" );

            string from = "Media";
            List<string> joins = [];
            List<string> whereClauses = [];
            if( episodes )
            {
                joins.Add( "FULL OUTER JOIN Series ON Series.ItemId = Media.SeriesId" );
                whereClauses.Add( "Media.IsEpisode" );
                whereClauses.Add( "NOT Media.IsTVSpecial" );
            }
            else
            {
                joins.Add( "FULL OUTER JOIN CollectionMembership ON Media.ItemId = CollectionMembership.ItemId" );
                joins.Add( "FULL OUTER JOIN Collections ON CollectionMembership.CollectionId = Collections.ItemId" );
                whereClauses.Add( "NOT Media.IsEpisode" );
            }

            var groupByClauses = new List<string>() { "Media.ItemId" };

            return SQLCmdDef.CreateCmd( from, columns, joins, whereClauses, groupByClauses, null );
        }

        private string getSeriesTableResponseCmd( string orderByClause )
        {
            List<string> columns = [];
            columns.Add( "0 AS IsMissing" );
            columns.Add( "Series.Name AS Title" );
            columns.Add( "Series.SortName as SortName" );
            columns.Add( "Series.PremiereDate AS PremiereDate" );
            columns.Add( "'' AS StudioNames" );
            columns.Add( "Series.StreamingProviders AS StreamingProviders" );
            columns.Add( "'' AS ResolutionDetail" );
            columns.Add( "'' AS Codec" );
            columns.Add( "'' AS DolbyVisionProfile" );
            columns.Add( "'' AS SubtitleCodec" );
            columns.Add( "ServerLocation AS ServerLocation" );
            columns.Add( "Series.ItemId AS ItemId" );
            columns.Add( "Series.ImageUrl AS ImageUrl" );
            columns.Add( "'' AS ParentInfo" );

            columns.Add( "'' AS PosterPath" );
            columns.Add( "'' AS SeasonNum" );
            columns.Add( "'' AS EpisodeNum" );
            columns.Add( "'' AS ParentId" );
            columns.Add( "'' AS ParentName" );
            columns.Add( "0 AS ResolutionWidth" );
            columns.Add( "0 AS ResolutionHeight" );
            columns.Add( "NULL AS Validation" );
            columns.Add( "NumEpisodes as NumEpisodes" );
            columns.Add( "(SELECT SUM(NumEpisodes) FROM Media WHERE Series.ItemId=Media.SeriesId AND Media.IsEpisode AND NOT Media.IsTVSpecial AND Media.Season > 0 AND Media.Episode > 0 AND ServerLocation NOT like '%featurettes%') AS EpisodesCollected" );
            columns.Add( "NumSpecials as NumSpecials" );
            columns.Add( "(SELECT SUM(NumEpisodes) FROM Media WHERE Series.ItemId=Media.SeriesId AND Media.IsEpisode AND     ( Media.IsTVSpecial OR Media.Season == 0 OR Media.Episode <= 0 ) ) AS SpecialsCollected" );
            columns.Add( $"Series.Name AS ParentName" );

            string from = "Series";
            List<string> joins = [];
            List<string> whereClauses = [];
            List<string> groupByClauses = [];
            List<string> orderBy = new() { orderByClause };

            return SQLCmdDef.CreateCmd( from, columns, joins, whereClauses, groupByClauses, orderBy );
        }

        private string getCollectionTableResponseOnServerCmd( string orderByClause )
        {
            List<string> columns = [];
            columns.Add( "0 AS IsMissing" );
            columns.Add( "Collections.Name AS Title" );
            columns.Add( "Collections.SortName as SortName" );
            columns.Add( "'''' AS PremiereDate" );
            columns.Add( "'' AS StudioNames" );
            columns.Add( "'' AS StreamingProviders" );
            columns.Add( "'' AS ResolutionDetail" );
            columns.Add( "'' AS Codec" );
            columns.Add( "'' AS DolbyVisionProfile" );
            columns.Add( "'' AS SubtitleCodec" );
            columns.Add( "'' AS ServerLocation" );
            columns.Add( "Collections.ItemId AS ItemId" );
            columns.Add( "Collections.ImageUrl AS ImageUrl" );
            columns.Add( "'' AS ParentInfo" );

            columns.Add( "'' AS PosterPath" );
            columns.Add( "'' AS SeasonNum" );
            columns.Add( "'' AS EpisodeNum" );
            columns.Add( "'' AS ParentId" );
            columns.Add( "Collections.Name AS ParentName" );
            columns.Add( "0 AS ResolutionWidth" );
            columns.Add( "0 AS ResolutionHeight" );
            columns.Add( "NULL AS Validation" );
            columns.Add( "NumMovies as NumMovies" );
            columns.Add( "(SELECT COUNT(*) FROM CollectionMembership WHERE Collections.ItemId=CollectionMembership.CollectionId ) AS collectedMovies" );

            string from = "Collections";
            List<string> joins = [];
            List<string> whereClauses = [];
            List<string> groupByClauses = [];
            List<string> orderBy = string.IsNullOrEmpty( orderByClause ) ? [] : [ orderByClause ];

            return SQLCmdDef.CreateCmd( from, columns, joins, whereClauses, groupByClauses, orderBy );
        }

        private string CleanSortName( string sortName )
        {
            string retVal = Regex.Replace( sortName, @"^[^a-zA-Z0-9]+", "" );
            return retVal;
        }

        public async Task<QueryResult<MediaItemResponse>> GetCollectionTableResponseAsync( TabulatorTableOptions tableOptions )
        {
            if( _embyInterfaces == null )
                return new QueryResult<MediaItemResponse>();

            User? user = GetCurrentUser();
            if( user == null )
                return new QueryResult<MediaItemResponse>();

            string orderByClause = BuildCollectionOrderByClause( tableOptions.SortBy, tableOptions.SortOrder );
            string baseSql = getCollectionTableResponseOnServerCmd( orderByClause );
            if( tableOptions.Limit <= 0 )
                tableOptions.Limit = 25;

            List<string> whereClauses = BuildWhereClausesFromFilterMap(
                tableOptions.GetFilterMap(),
                CollectionListFilterColumnMap,
                out List<(string name, object? value)> filterParams );

            whereClauses.Insert( 0, "(NumMovies > 0 OR collectedMovies > 0)" );
            string whereClause = HelperFuncs.JoinWhereClauses( whereClauses );

            // 1. Get total count excluding empty collections (NumMovies == 0 && collectedMovies == 0)
            int totalRecordCount = 0;
            string countSql = $"SELECT COUNT(*) FROM (\n{getCollectionTableResponseOnServerCmd( string.Empty )}\n) AS count_subquery\n{whereClause}";
            await ExecuteCommandAsync( new SQLCmdDef( countSql, filterParams ), ( statement ) =>
            {
                totalRecordCount = statement.Current.GetInt( 0 );
                return Task.FromResult( false );
            } ).ConfigureAwait( false );

            // 2. Filter empty collections and apply LIMIT/OFFSET
            string pagedSql = $"SELECT * FROM (\n{baseSql}\n) AS paged_subquery{whereClause}";

            int safeOffset = Math.Max( 0, tableOptions.StartIndex );
            pagedSql += $"\nLIMIT {tableOptions.Limit} OFFSET {safeOffset}";

            string isoCode = await HelperFuncs.GetCountryCodeAsync( _CurrRequest, _embyInterfaces, _CancellationToken ).ConfigureAwait( false );

            List<MediaItemResponse> retVal = [];
            await ExecuteCommandAsync( new SQLCmdDef( pagedSql, filterParams ), async ( statement ) =>
            {
                IResultSet row = statement.Current;
                MediaItemResponse? mediaInfoResponse = await MediaItemResponse.CreateFromStatementRowAsync(
                    user,
                    row,
                    false,
                    isoCode,
                    _embyInterfaces,
                    this ).ConfigureAwait( false );

                if( mediaInfoResponse != null )
                {
                    int pos = ( (int)EMediaTableResponseColumns.eValidation ) + 1;
                    int numMovies = row.GetInt( pos++ );
                    int moviesCollected = row.GetInt( pos++ );

                    if( numMovies == 0 && moviesCollected == 0 )
                    {
                        return true;
                    }

                    if( numMovies == 0 )
                        numMovies = moviesCollected;

                    double moviesPercent = ( numMovies == 0 ) ? 100.0 : ( 100.0 * moviesCollected / ( 1.0 * numMovies ) );

                    string collectionStatus = $"{moviesCollected}/{numMovies} ({moviesPercent:F0}%)";
                    mediaInfoResponse.Extra = collectionStatus;

                    retVal.Add( mediaInfoResponse );
                }

                return true;
            } ).ConfigureAwait( false );

            return new QueryResult<MediaItemResponse>
            {
                Items = retVal.ToArray(),
                TotalRecordCount = totalRecordCount
            };
        }

        private static readonly Dictionary<string, string> CollectionListFilterColumnMap = new( StringComparer.OrdinalIgnoreCase )
        {
            [ "DisplayName.SortBy" ] = "Title"
        };

        private static string BuildCollectionOrderByClause( string sortBy, string sortOrder )
        {
            string direction = string.Equals( sortOrder, "Descending", StringComparison.OrdinalIgnoreCase )
                ? "DESC"
                : "ASC";

            if( string.Equals( sortBy, "CollectionProgress", StringComparison.OrdinalIgnoreCase ) )
            {
                return $"(CASE WHEN NumMovies = 0 THEN 100.0 ELSE (100.0 * collectedMovies / CAST(NumMovies AS REAL)) END) {direction}, NumMovies {direction}, SortName COLLATE NOCASE ASC";
            }

            return $"SortName COLLATE NOCASE {direction}";
        }

        public async Task<QueryResult<MediaItemResponse>> GetSeriesTableResponseAsync( TabulatorTableOptions tableOptions )
        {
            if( _embyInterfaces == null )
                return new QueryResult<MediaItemResponse>();

            User? user = GetCurrentUser();
            if( user == null )
                return new QueryResult<MediaItemResponse>();

            string orderByClause = BuildSeriesOrderByClause( tableOptions.SortBy, tableOptions.SortOrder );
            if( tableOptions.Limit <= 0 )
                tableOptions.Limit = 25;

            List<string> whereClauses = BuildWhereClausesFromFilterMap(
                tableOptions.GetFilterMap(),
                SeriesListFilterColumnMap,
                out List<(string name, object? value)> filterParams );

            string whereClause = HelperFuncs.JoinWhereClauses( whereClauses );

            // 1. Get total record count when paging is active
            int totalRecordCount = 0;
            string countSql = $"SELECT COUNT(*) FROM (\n{getSeriesTableResponseCmd( string.Empty )}\n) AS count_subquery{whereClause}";
            await ExecuteCommandAsync( new SQLCmdDef( countSql, filterParams ), ( statement ) =>
            {
                totalRecordCount = statement.Current.GetInt( 0 );
                return Task.FromResult( false );
            } ).ConfigureAwait( false );

            // 2. Build ordered query and apply LIMIT/OFFSET
            string pagedSql = $"SELECT * FROM (\n{getSeriesTableResponseCmd( orderByClause )}\n) AS paged_subquery{whereClause}";
            int safeOffset = Math.Max( 0, tableOptions.StartIndex );
            pagedSql += $"\nLIMIT {tableOptions.Limit} OFFSET {safeOffset}";

            string isoCode = await HelperFuncs.GetCountryCodeAsync( _CurrRequest, _embyInterfaces, _CancellationToken ).ConfigureAwait( false );

            List<MediaItemResponse> retVal = [];
            await ExecuteCommandAsync( new SQLCmdDef( pagedSql, filterParams ), async ( statement ) =>
            {
                IResultSet row = statement.Current;
                MediaItemResponse? mediaInfoResponse = await MediaItemResponse.CreateFromStatementRowAsync(
                    user,
                    row,
                    null,
                    isoCode,
                    _embyInterfaces,
                    this ).ConfigureAwait( false );

                if( mediaInfoResponse != null )
                {
                    int pos = ( (int)EMediaTableResponseColumns.eValidation ) + 1;
                    int numEpisodes = row.GetInt( pos++ );
                    int episodesCollected = row.GetInt( pos++ );
                    int numSpecials = row.GetInt( pos++ );
                    int specialsCollected = row.GetInt( pos++ );

                    double episodesPercent = ( numEpisodes == 0 ) ? 100.0 : ( 100.0 * episodesCollected / ( 1.0 * numEpisodes ) );
                    string episodeStatus = $"{episodesCollected}/{numEpisodes} ({episodesPercent:F0}%)";
                    mediaInfoResponse.Extra = episodeStatus;

                    double specialsPercent = ( numSpecials == 0 ) ? 100.0 : ( 100.0 * specialsCollected / ( 1.0 * numSpecials ) );
                    string specialsStatus = $"{specialsCollected}/{numSpecials} ({specialsPercent:F0}%)";
                    mediaInfoResponse.Extra2 = specialsStatus;

                    retVal.Add( mediaInfoResponse );
                }

                return true;
            } ).ConfigureAwait( false );

            return new QueryResult<MediaItemResponse>
            {
                Items = retVal.ToArray(),
                TotalRecordCount = totalRecordCount
            };
        }

        private static readonly Dictionary<string, string> SeriesListFilterColumnMap = new( StringComparer.OrdinalIgnoreCase )
        {
            [ "Name" ] = "Title",
            [ "ServerLocation" ] = "ServerLocation"
        };

        private static string BuildSeriesOrderByClause( string sortBy, string sortOrder )
        {
            string direction = string.Equals( sortOrder, "Descending", StringComparison.OrdinalIgnoreCase )
                ? "DESC"
                : "ASC";

            string retVal = ( sortBy ?? string.Empty ).ToLowerInvariant() switch
            {
                "premieredate" => $"PremiereDate {direction}",
                "collectedinfoep" => $"(CASE WHEN NumEpisodes = 0 THEN 100.0 ELSE (100.0 * EpisodesCollected / CAST(NumEpisodes AS REAL)) END) {direction}, NumEpisodes {direction}",
                "collectedinfosp" => $"(CASE WHEN NumSpecials = 0 THEN 100.0 ELSE (100.0 * SpecialsCollected / CAST(NumSpecials AS REAL)) END) {direction}, NumSpecials {direction}",
                "serverlocation" => $"ServerLocation COLLATE NOCASE {direction}",
                "streamingproviders" => $"StreamingProviders COLLATE NOCASE {direction}",
                _ => $"SortName COLLATE NOCASE {direction}"
            };

            if( !retVal.ToLowerInvariant().Contains( "sortname" ) )
            {
                retVal += $", SortName COLLATE NOCASE {direction}";
            }

            return retVal;
        }

        private static string BuildMediaListOrderByClause( string sortBy, string sortOrder )
        {
            string direction = string.Equals( sortOrder, "Descending", StringComparison.OrdinalIgnoreCase )
                ? "DESC"
                : "ASC";

            // Map Tabulator's field names to your SQL SELECT column aliases
            string sqlColumn = ( sortBy ?? string.Empty ).ToLowerInvariant() switch
            {
                "displayname.sortby" => "Title",
                "parentname.sortby" => "ParentName",
                "premieredate" => "PremiereDate",
                "resolution" => $"ResolutionWidth {direction}, ResolutionHeight {direction}",
                "codec" => "Codec",
                "dolbyvisionprofile" => "DolbyVisionProfile",
                "subtitlecodec" => "SubtitleCodec",
                "streamingproviders.sortby" => "StreamingProviders.SortBy",
                //"searchlocation.sortby" => "SearchLocation",
                "serverlocation.sortby" => "ServerLocation",
                "validation" => "Validation",
                _ => "Title"
            };

            string retVal = $"ORDER BY {sqlColumn}";
            if( sortBy!.ToLowerInvariant() != "resolution" )
                retVal += $" COLLATE NOCASE {direction}";

            string titleOrder = $"Title COLLATE NOCASE {direction}";
            if( sqlColumn != "Title" )
                retVal += $", {titleOrder}";
            return retVal;
        }

        private static readonly Dictionary<string, string> MediaListFilterColumnMap = new( StringComparer.OrdinalIgnoreCase )
        {
            [ "DisplayName.SortBy" ] = "Title",
            [ "ParentName.SortBy" ] = "ParentInfo",
            [ "ResolutionDetail" ] = "ResolutionDetail",
            [ "Codec" ] = "Codec",
            [ "DolbyVisionProfile" ] = "DolbyVisionProfile",
            [ "SubtitleCodec" ] = "SubtitleCodec",
            [ "Validation" ] = "Validation",
            [ "ServerLocation" ] = "ServerLocation"
        };

        private static List<string> BuildWhereClausesFromFilterMap(
            Dictionary<string, string> filterMap,
            Dictionary<string, string> columnMap,
            out List<(string name, object? value)> paramList )
        {
            List<string> conditions = [];
            paramList = [];
            int paramIndex = 0;

            foreach( KeyValuePair<string, string> kvp in filterMap )
            {
                if( string.IsNullOrWhiteSpace( kvp.Value ) )
                    continue;

                if( columnMap.TryGetValue( kvp.Key, out string? sqlColumn ) )
                {
                    if( kvp.Key == "Validation" )
                    {
                        if( kvp.Value.ToLower() == "true" )
                        {
                            conditions.Add( $"{sqlColumn} IS NOT NULL" );
                        }
                        continue;
                    }
                    string paramName = $"@Filter{paramIndex++}";
                    conditions.Add( $"{sqlColumn} LIKE {paramName} COLLATE NOCASE" );
                    paramList.Add( (paramName, $"%{kvp.Value.Trim()}%") );
                }
            }

            return conditions;
        }

        public User? GetCurrentUser()
        {
            if( _CurrRequest == null || _embyInterfaces == null )
                return null;

            return EmbyHelperFuncs.GetCurrentUser( _CurrRequest, _embyInterfaces );
        }

        public async Task<(List<string> clauses, List<(string name, object? value)> clauseParams)> GetEpisodeFilterClausesAsync( User? userForFilters, EWhichMediaList _ )
        {
            List<string> filterWhereSubClauses = new List<string>() { "sfl.SeriesId = ParentId" };
            filterWhereSubClauses.Add( $"sfl.UserId = @UserId" );

            List<(string name, object? value)> clauseParams = [];
            clauseParams.Add( ("@UserId", userForFilters?.Id.ToString() ?? "<DEFAULT>") );
            filterWhereSubClauses.Add(
                "         ( sfl.TrackSeries = 0 ) " +
                "      OR (SeasonNum = 0 AND sfl.TrackSpecials = 0)" +
                "      OR (sfl.MinSeason > 0 AND SeasonNum < sfl.MinSeason)" +
                "      OR (sfl.MaxSeason > 0 AND SeasonNum > sfl.MaxSeason)" );

            string filterWhereClause = $"NOT EXISTS (SELECT 1 FROM SeriesFilterList sfl{HelperFuncs.JoinWhereClauses( filterWhereSubClauses )})";

            List<string> whereClauses = [];
            whereClauses.Add( filterWhereClause );

            return (whereClauses, clauseParams);
        }

        public async Task<(List<string> clauses, List<(string name, object? value)> clauseParams)> GetMovieCollectionFilterClausesAsync( User? userForFilters, EWhichMediaList whichMedia )
        {
            List<string> whereClauses = [];
            List<(string name, object? value)> clauseParams = [];

            List<Regex> compiledRegexes = await GetCompiledCollectionFilterRegularExpressionsAsync( userForFilters ).ConfigureAwait( false );
            if( compiledRegexes.Count > 0 )
            {
                List<string> excludedCollectionIds = [];
                await ExecuteCommandAsync( new SQLCmdDef( "SELECT ItemId, Name, SortName FROM Collections" ), statement =>
                {
                    IResultSet row = statement.Current;
                    string colId = row.GetString( 0 );
                    string colName = row.GetString( 1 );
                    string colSortName = row.GetString( 2 );

                    if( IsFilteredCollection( colName, colSortName, string.Empty, compiledRegexes ) )
                    {
                        excludedCollectionIds.Add( colId );
                    }
                    return Task.FromResult( true );
                } ).ConfigureAwait( false );

                List<string> excludedMissingTitles = [];
                await ExecuteCommandAsync( new SQLCmdDef( "SELECT DISTINCT Title FROM Missing WHERE NOT IsEpisode" ), statement =>
                {
                    IResultSet row = statement.Current;
                    string title = row.GetString( 0 );

                    if( IsFilteredCollection( string.Empty, string.Empty, title, compiledRegexes ) )
                    {
                        excludedMissingTitles.Add( title );
                    }
                    return Task.FromResult( true );
                } ).ConfigureAwait( false );

                List<string> exclusionParts = [];

                if( excludedCollectionIds.Count > 0 )
                {
                    List<string> colParams = [];
                    for( int ii = 0; ii < excludedCollectionIds.Count; ii++ )
                    {
                        string paramName = $"@ExCol{ii}";
                        colParams.Add( paramName );
                        clauseParams.Add( (paramName, excludedCollectionIds[ ii ]) );
                    }
                    exclusionParts.Add( $"ParentId IN ({string.Join( ", ", colParams )})" );
                }

                if( excludedMissingTitles.Count > 0 )
                {
                    List<string> titleParams = [];
                    for( int ii = 0; ii < excludedMissingTitles.Count; ii++ )
                    {
                        string paramName = $"@ExTitle{ii}";
                        titleParams.Add( paramName );
                        clauseParams.Add( (paramName, excludedMissingTitles[ ii ]) );
                    }
                    exclusionParts.Add( $"Title IN ({string.Join( ", ", titleParams )})" );
                }

                if( exclusionParts.Count > 0 )
                {
                    if( ( whichMedia & EWhichMediaList.eOnServer ) != 0 )
                    {
                        whereClauses.Add( $"((IsMissing==0) OR (NOT ({string.Join( " OR ", exclusionParts )})))" );
                    }
                    else
                        whereClauses.Add( $"IsMissing=1 AND NOT ({string.Join( " OR ", exclusionParts )})" );
                }
            }

            return (whereClauses, clauseParams);
        }

        public async Task<QueryResult<MediaItemResponse>> GetMediaTableResponseAsync( EWhichMediaList whichMedia, bool systemDefaultTable, TabulatorTableOptions tableOptions )
        {
            if( _embyInterfaces == null )
                return new QueryResult<MediaItemResponse>();

            User? user = GetCurrentUser();
            if( ( !systemDefaultTable == false ) && ( user == null ) )
            {
                return new QueryResult<MediaItemResponse>();
            }

            List<string> sqlCmds = [];
            if( ( whichMedia & EWhichMediaList.eMissing ) != 0 )
            {
                sqlCmds.Add( getMediaTableResponseMissingCmd( whichMedia, false ) );
            }

            if( ( whichMedia & EWhichMediaList.eOnServer ) != 0 )
            {
                sqlCmds.Add( getMediaTableResponseCmd( whichMedia ) );
            }

            if( sqlCmds.Count == 0 )
            {
                return new QueryResult<MediaItemResponse>();
            }

            string unionSqlCmd = sqlCmds.Join( "\nUNION\n" );
            List<string> whereClauses = BuildWhereClausesFromFilterMap(
                tableOptions.GetFilterMap(),
                MediaListFilterColumnMap,
                out List<(string name, object? value)> filterParams );


            User? userForFilters = user;
            if( systemDefaultTable || user == null )
                userForFilters = null;
            else
            {
                UserConfig? config = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
                if( config != null && config.reportSettings.useServerSeriesFilterDefaults ) 
                    userForFilters = null;
            }

            if( ( whichMedia & EWhichMediaList.eEpisodes ) != 0 )
            {
                (List<string> currClauses, List<(string name, object? value)> currParams) = await GetEpisodeFilterClausesAsync( userForFilters, whichMedia ).ConfigureAwait( false );
                whereClauses.AddRange( currClauses );
                filterParams.AddRange( currParams );
            }
            else if( ( whichMedia & EWhichMediaList.eMovies ) != 0 && ( whichMedia & EWhichMediaList.eMissing ) != 0 )
            {
                (List<string> currClauses, List<(string name, object? value)> currParams) = await GetMovieCollectionFilterClausesAsync( userForFilters, whichMedia ).ConfigureAwait( false );
                whereClauses.AddRange( currClauses );
                filterParams.AddRange( currParams );
            }

            string whereClause = HelperFuncs.JoinWhereClauses( whereClauses );

            if( tableOptions.Limit <= 0 )
                tableOptions.Limit = 25;

            int totalRecordCount = 0;
            string countSql = $"SELECT COUNT(*) FROM (\n{unionSqlCmd}\n) AS count_subquery{whereClause}";
            await ExecuteCommandAsync( new SQLCmdDef( countSql, filterParams ), ( statement ) =>
            {
                totalRecordCount = statement.Current.GetInt( 0 );
                return Task.FromResult( false );
            } ).ConfigureAwait( false );

            string orderByClause = BuildMediaListOrderByClause( tableOptions.SortBy, tableOptions.SortOrder );
            string pagedSql = $"SELECT * FROM (\n{unionSqlCmd}\n) AS paged_subquery{whereClause}\n{orderByClause}";

            int safeOffset = Math.Max( 0, tableOptions.StartIndex );
            pagedSql += $"\nLIMIT {tableOptions.Limit} OFFSET {safeOffset}";

            bool episodes = ( whichMedia & EWhichMediaList.eEpisodes ) != 0;
            string isoCode = await HelperFuncs.GetCountryCodeAsync( _CurrRequest, _embyInterfaces, _CancellationToken ).ConfigureAwait( false );

            List<MediaItemResponse> retVal = [];
            await ExecuteCommandAsync( new SQLCmdDef( pagedSql, filterParams ), async ( statement ) =>
            {
                IResultSet row = statement.Current;
                MediaItemResponse? mediaInfoResponse = await MediaItemResponse.CreateFromStatementRowAsync(
                    user,
                    row,
                    episodes,
                    isoCode,
                    _embyInterfaces,
                    this ).ConfigureAwait( false );

                if( mediaInfoResponse != null )
                {
                    retVal.Add( mediaInfoResponse );
                }

                return true;
            } ).ConfigureAwait( false );

            return new QueryResult<MediaItemResponse>
            {
                Items = retVal.ToArray(),
                TotalRecordCount = totalRecordCount
            };
        }
    }
}
