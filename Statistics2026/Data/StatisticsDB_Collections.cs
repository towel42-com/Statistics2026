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

            await ExecuteCommandAsync( sqlCmd, async statement =>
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
                    images.Add( GetItemImageUrl.ItemHtmlFromItemId( collectionId, collectionUrl, text: name, await Plugin.Instance!.Configuration.ShowImagesAsync( user, EReportType.eMovieReport ).ConfigureAwait( false ) ) );
                }
                return true;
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
