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

            if( collections == null )
            {
                return;
            }

            CancellationToken token = _CancellationToken.GetValueOrDefault();
            token.ThrowIfCancellationRequested();

            double count = collections.Count;
            int completedCount = 0;

            SetProgress( 0 );

            TmdbInterface reader = await TmdbInterface.CreateAsync( _embyInterfaces, token ).ConfigureAwait( false );
            token.ThrowIfCancellationRequested();

            List<BaseItem> baseItems = collections.ConvertAll( item => (BaseItem)item );
            var sqlCmds = new List<SQLCmdDef>
            {
                GetDeleteAllInvalidCmd( baseItems, "Collections", "ItemId" ),
                GetDeleteAllInvalidCmd( baseItems, "CollectionMembership", "CollectionId" )
            };

            var emptyCollections = new ConcurrentBag<string>();

            if( collections.Count != 0 )
            {
                using( _ = new AutoTimer( $"    Analyze Collection - Getting Commands", Logger() ) )
                {
                    var results = new ConcurrentBag<(int index, List<SQLCmdDef> cmds)>();

                    await HelperFuncs.ForEachAsync( Enumerable.Range( 0, collections.Count ), HelperFuncs.maxWorkers( true ), token, async ( index, ct ) =>
                    {
                        await YieldIfHighPriorityActiveAsync( ct ).ConfigureAwait( false );
                        ct.ThrowIfCancellationRequested();

                        BoxSet collection = collections[ index ];
                        if( collection == null )
                            return;

                        List<SQLCmdDef> currCmds = [];
                        long runTimeMS = 0;

                        using( var currTimer = new AutoTimer( $"    Processed Collection {collection.Name}", Logger() ) )
                        {
                            currTimer.Restart();
                            bool isEmptyCollection = false;
                            (currCmds, isEmptyCollection) = await AddCollectionAsync( collection, reader ).ConfigureAwait( false );
                            if( isEmptyCollection )
                                emptyCollections.Add( collection.Id.ToString() );
                            runTimeMS = currTimer.ElapsedMilliseconds();
                        }

                        ct.ThrowIfCancellationRequested();
                        results.Add( (index, currCmds) );

                        int currProgress = Interlocked.Increment( ref completedCount );
                        SetProgress( 80.0 * currProgress / count );
                        Logger().Info( $"Processed Collection {collection.Name} - {runTimeMS} ms" );
                    } ).ConfigureAwait( false );

                    sqlCmds.AddRange( results
                        .OrderBy( item => item.index )
                        .Where( item => item.cmds != null )
                        .SelectMany( item => item.cmds )
                        .Where( subItem => subItem != null ) );
                }
            }

            token.ThrowIfCancellationRequested();

            if( emptyCollections.Count != 0 )
            {
                var idList = emptyCollections.ToList<object>();
                sqlCmds.Insert( 0, SQLCmdDef.CreateSQLCmdDef( $"DELETE FROM Collections WHERE ItemId IN (<KEYLIST>)", "<KEYLIST>", idList ) );
                sqlCmds.Insert( 1, SQLCmdDef.CreateSQLCmdDef( $"DELETE FROM CollectionMembership WHERE CollectionId IN (<KEYLIST>)", "<KEYLIST>", idList ) );
            }

            using( _ = new AutoTimer( $"    Analyze Collection - Executing Commands", Logger() ) )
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
                _CancellationToken?.ThrowIfCancellationRequested();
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
    }
}
