using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using ServiceStack;
using SQLitePCL.pretty;
using Statistics2026.Configuration;
using Statistics2026.Utilities;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task AddAllCollectionsTaskImplAsync()
        {
            CheckIsValid( ECheckLevel.eUpdate );

            Logger().Debug( $"Starting Collection Analysis" );
            SetProgress( 0 );
            List<BoxSet> collections = EmbyHelperFuncs.GetAllBoxSets( null, LibraryManager() );
            SetProgress( 100 );

            double count = collections.Count();
            int completedCount = 0;


            SetProgress( 0 );

            await DeleteAllInvalidAsync( collections.ConvertAll( item => (BaseItem)item ), "Collections", "ItemId" ).ConfigureAwait( false );
            await DeleteAllInvalidAsync( collections.ConvertAll( item => (BaseItem)item ), "CollectionMembership", "CollectionId" ).ConfigureAwait( false );

            TmdbInterface reader = await TmdbInterface.CreateAsync( _embyInterfaces, CancellationToken ).ConfigureAwait( false );

            var sqlCmds = new List<SQLCmdDef>();
            var emptyCollections = new ConcurrentBag<string>();
            using( var listTimer = new AutoTimer( $"    Analyze Collection - Getting Commands", Logger() ) )
            {
                using SemaphoreSlim gatekeeper = HelperFuncs.CreateSemaphoreSlim( true );
                var pool = collections.Select( ( collection, index ) => Task.Run( async () =>
                {
                    await gatekeeper.WaitAsync().ConfigureAwait( false );
                    await YieldIfHighPriorityActiveAsync().ConfigureAwait( false );

                    try
                    {
                        List<SQLCmdDef> currCmds = [];
                        long runTimeMS = 0;

                        await Task.Yield();
                        using( var currTimer = new AutoTimer( $"    Processed Collection {collection.Name}", Logger() ) )
                        {
                            currTimer.Restart();
                            bool isEmptyCollection = false;
                            ( currCmds, isEmptyCollection ) = await AddCollectionAsync( collection, reader).ConfigureAwait( false );
                            if( isEmptyCollection )
                                emptyCollections.Add( collection.Id.ToString() );
                            runTimeMS = currTimer.ElapsedMilliseconds();
                        }

                        CancellationToken?.ThrowIfCancellationRequested();
                        int currProgress = Interlocked.Increment( ref completedCount );
                        SetProgress( 80.0 * ( 1.0 * currProgress ) / count );
                        Logger().Info( $"Processed Collection {collection.Name} - {runTimeMS} ms" );

                        return (index: index, item: collection, cmds: currCmds);
                    }
                    finally
                    {
                        gatekeeper.Release();
                    }
                } ) ).ToList();

                (int index, BoxSet item, List<SQLCmdDef> cmds)[] unsortedResults = await Task.WhenAll( pool ).ConfigureAwait( false );
                sqlCmds = unsortedResults
                            .Where( item => item.cmds != null )
                            .OrderBy( item => item.index )
                            .SelectMany( item => item.cmds! )
                            .Where( subItem => subItem != null )
                            .Select( subItem => subItem! )
                            .ToList();
            }

            CancellationToken?.ThrowIfCancellationRequested();

            if( emptyCollections.Count != 0 )
            {
                var idList = emptyCollections.ToList<object>();
                sqlCmds.Insert( 0, SQLCmdDef.CreateSQLCmdDef( $"DELETE FROM Collections WHERE ItemId IN (<KEYLIST>)", "<KEYLIST>", idList ) );
                sqlCmds.Insert( 1, SQLCmdDef.CreateSQLCmdDef( $"DELETE FROM CollectionMembership WHERE CollectionId IN (<KEYLIST>)", "<KEYLIST>", idList ) );
            }

            using( var timer = new AutoTimer( $"    Analyze Collection - Executing Commands", Logger() ) )
            {
                SetProgress( 80 );
                await ExecuteCommandsAsync( sqlCmds ).ConfigureAwait( false );
                SetProgress( 100 );
            }

            Logger().Debug( $"Finished Collection Analysis" );
        }

        private List<SQLCmdDef> AddChildToCollection( Video video, BoxSet collection )
        {
            CheckIsValid( ECheckLevel.eUpdate );

            var sqlCmds = new List<SQLCmdDef>();

            if( video == null || collection == null )
            {
                Logger().Error( $"AddChildToCollection video, collection must be set" );
                return sqlCmds;
            }

            string sql =
                "INSERT INTO CollectionMembership " +
                "(" +
                    "  CollectionId" +
                    ", ItemId" +
                ")" +
                " VALUES " +
                "(" +
                "  @CollectionId" +
                ", @ItemId" +
                ")" +
                " ON CONFLICT(CollectionId,ItemId) " +
                " DO NOTHING "
                ;


            sqlCmds.Add( new SQLCmdDef( sql,
            [
                ("@CollectionId", collection.Id.ToString()),
                ("@ItemId", video.Id.ToString()),
            ] ) );
            return sqlCmds;
        }

        private async Task<List<SQLCmdDef>> AddCollectionMembersAsync( BoxSet collection, List<Movie> collectionMembers )
        {
            CheckIsValid( ECheckLevel.eUpdate );

            Logger().Debug( $"AddCollectionMembers -     Adding members of Collection - {collection.Name}" );

            SQLCmdDef deleteAllCmd = GetDeleteAllInvalidCmd( collectionMembers.ConvertAll( item => (BaseItem)item ), "CollectionMembership", "ItemId",
                whereClauses: [ "CollectionId=@CollectionId" ],
                parameters: new List<(string, object?)>() { ("@CollectionId", collection.Id.ToString()) }
            );

            var sqlCmds = new List<SQLCmdDef>() { deleteAllCmd };

            foreach( Video video in collectionMembers )
            {
                List<SQLCmdDef> childCmds = AddChildToCollection( video, collection );
                sqlCmds.AddRange( childCmds );
                CancellationToken?.ThrowIfCancellationRequested();
            }
            Logger().Debug( $"AddCollectionMembers -     Finished Adding {collectionMembers.Count} members of Collection {collection.Name} " );
            return sqlCmds;
        }

        public async Task<(List<SQLCmdDef> cmds, bool emptyCollection)> AddCollectionAsync( BoxSet collection, TmdbInterface reader )
        {
            CheckIsValid( ECheckLevel.eUpdate );

            if( collection.Id == null )
            {
                Logger().Error( $"AddCollection {collection.SortName}: is missing ItemId" );
                return ([], true);
            }

            Logger().Debug( $"AddCollection - Adding Collection {collection.Name}" );

            string sql =
                "INSERT INTO Collections " +
                "(" +
                    "  ItemId" +
                    ", TmdbId" +
                    ", Name" +
                    ", SortName" +
                    ", ImageUrl" +
                    ", NumMovies" +
                ")" +
                " VALUES " +
                "(" +
                "  @ItemId" +
                ", @TmdbId" +
                ", @Name" +
                ", @SortName" +
                ", @ImageUrl" +
                ", @NumMovies" +
                ")" +
                " ON CONFLICT(ItemId) " +
                " DO UPDATE " +
                " SET " +
                    "  Name=@Name" +
                    ", SortName=@SortName" +
                    ", TmdbId=@TmdbId" +
                    ", ImageUrl=@ImageUrl" +
                    ", NumMovies=@NumMovies"
                    ;

            string? tmdbId = collection.GetProviderId( MetadataProviders.Tmdb );
            if( ( tmdbId != null ) && !long.TryParse( tmdbId, out _ ) )
            {
                tmdbId = null;
            }

            List<Movie> libMembers = EmbyHelperFuncs.GetMoviesInCollection( collection, LibraryManager() ).ToList();

            int? numMovies = null;
            if( tmdbId != null )
            {
                try
                {
                    TmdbCollection? tmdbCollection = await reader.GetRemoteCollectionMembersAsync( tmdbId, Plugin.Instance!.Configuration.movieSettings.numDaysForMovieStreaming ).ConfigureAwait( false );
                    numMovies = Math.Max( tmdbCollection?.Movies.Count() ?? 0, libMembers.Count() );
                }
                catch( Exception )
                {
                    return ([], true);
                }
            }

            if( numMovies == 0 )
            {
                return ([], true);
            }

            var sqlCmds = new List<SQLCmdDef>();
            sqlCmds.Add( new SQLCmdDef( sql,
                [
                    ("@ItemId", collection.Id.ToString()),
                    ("@TmdbId", tmdbId),
                    ("@Name", collection.Name),
                    ("@SortName", collection.SortName),
                    ("@ImageUrl", GetItemImageUrl.ItemImageUrlFromItem(collection)),
                    ("@NumMovies", numMovies),
                ] ) );
            Logger().Debug( $"    AddCollection - Successfully Added Collection" );

            sqlCmds.AddRange( await AddCollectionMembersAsync( collection, libMembers ).ConfigureAwait( false ) );
            return (sqlCmds, false);
        }

        public async Task<StatCard> TotalCollectionCountAsync()
        {
            CheckIsValid( ECheckLevel.eReport );

            string sql = "SELECT COUNT( ItemId ) FROM Collections";

            return await ValueGroupForSingleItemAsync( Constants.TotalCollections, Constants.HelpTotalCollections, sql ).ConfigureAwait( false );
        }

        public async Task<StatCard> MultiCollectionMoviesAsync()
        {
            CheckIsValid( ECheckLevel.eReport );
            string sql = "SELECT  "
                + "  Media.SortName "
                + ", Media.ItemId "
                + ", Media.ImageUrl "
                + ", Collections.Name "
                + ", Collections.SortName "
                + ", Collections.ImageUrl "
                + ", CollectionMembership.CollectionId  "
                + "FROM "
                + " CollectionMembership "
                + " INNER JOIN Media ON Media.ItemId=CollectionMembership.ItemId"
                + " INNER JOIN Collections ON Collections.ItemId=CollectionMembership.CollectionId "
                + "WHERE NOT Media.IsEpisode"
                + "  AND CollectionMembership.ItemId IN ("
                + "      SELECT ItemId "
                + "      FROM CollectionMembership "
                + "      GROUP BY ItemId "
                + "      HAVING COUNT(*) > 1"
                + "  )"
                + "ORDER BY Media.SortName ASC, Collections.SortName ASC"
                ;

            var retVal = new GroupedTextBasedStatCard( Constants.MoviesInMultipleCollections, null, EStatCardStyle.eDetailed )
            {
                ListType = EListType.eUnordered
            };

            var sqlCmd = new SQLCmdDef( sql );
            await ExecuteCommandAsync( sqlCmd, statement =>
            {
                IResultSet row = statement.Current;
                int col = 0;

                string itemSortName = row.GetString( col++ );
                string itemId = row.GetString( col++ );
                string itemImageUrl = row.GetString( col++ );
                string collectionName = row.GetString( col++ );
                string collectionSortName = row.GetString( col++ );
                string collectionImageUrl = row.GetString( col++ );
                ;
                string collectionId = row.GetString( col++ );

                retVal.AddLine( (itemSortName, itemId, itemImageUrl, false), (collectionSortName, collectionId, collectionImageUrl, false) );

                return Task.FromResult( true );
            } ).ConfigureAwait( false );

            return retVal;
        }

        private async Task<SortByText?> GetCollectionNameAsync( string collectionId )
        {
            string sql = "SELECT " +
                "  Collections.Name" +
                ", Collections.SortName" +
                " FROM Collections" +
                " WHERE " +
                " Collections.ItemId=@ItemId"
                ;

            var sqlCmd = new SQLCmdDef( sql,
            [
                ("@ItemId", collectionId)
            ] );

            List<string> names = [];
            List<string> sortByNames = [];

            await ExecuteCommandAsync( sqlCmd, statement =>
            {
                IResultSet row = statement.Current;
                names.Add( row.GetString( 0 ) );
                sortByNames.Add( row.GetString( 1 ) );
                return Task.FromResult( true );
            }, false ).ConfigureAwait( false );

            if( names.Count == 0 || sortByNames.Count == 0 )
                return null;

            var retVal = new SortByText( string.Join( ", ", names ), string.Join( ", ", sortByNames ) );
            return retVal;
        }

        private async Task<SortByText?> GetCollectionsForMovieAsync( User? user, string movieId, bool includeImage )
        {
            CheckIsValid( ECheckLevel.eReport );
            string sql = "SELECT " +
                "  Collections.Name" +
                ", Collections.SortName" +
                ", Collections.ItemId" +
                ", Collections.ImageUrl" +
                " FROM CollectionMembership" +
                " LEFT JOIN Collections" +
                "    ON Collections.Itemid=CollectionMembership.CollectionId" +
                " WHERE " +
                " CollectionMembership.ItemId=@ItemId" +
                " ORDER BY Collections.SortName ASC"
                ;

            var sqlCmd = new SQLCmdDef( sql,
            [
                ("@ItemId", movieId)
            ] );

            List<string> names = [];
            List<string> sortByNames = [];
            List<string> images = [];

            await ExecuteCommandAsync( sqlCmd, statement =>
            {
                IResultSet row = statement.Current;
                int col = 0;
                string name = row.GetString( col++ );
                string sortBy = row.GetString( col++ );
                names.Add( name );
                sortByNames.Add( sortBy );
                if( includeImage )
                {
                    string collectionId = row.GetString( col++ );
                    string collectionUrl = row.GetString( col++ );
                    images.Add( GetItemImageUrl.ItemHtmlFromItemId( collectionId, collectionUrl, text: name, Plugin.Instance!.Configuration.ShowImages( user, EReportType.eMovieReport ) ) );
                }
                return Task.FromResult( true );
            }, false ).ConfigureAwait( false );

            if( names.Count == 0 || sortByNames.Count == 0 )
                return null;

            if( includeImage )
            {
                if( images.Count != names.Count )
                    return null;
                for( int ii = 0; ii < names.Count; ++ii )
                {
                    if( images[ ii ] != null && images[ ii ] != String.Empty )
                    {
                        names[ ii ] = images[ ii ];
                    }
                }
            }

            var retVal = new SortByText( string.Join( ", ", names ), string.Join( ", ", sortByNames ) );
            return retVal;
        }
    }
}
