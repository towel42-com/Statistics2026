using Emby.Media.Common.Extensions;
using MediaBrowser.Controller.Entities;
using SQLitePCL.pretty;
using Statistics2026.Data;

namespace Statistics2026.Utilities
{
    public class StatGen
    {
        public enum EVideoType
        {
            Movie,
            Series,
            Episode
        };

        public enum EStatisticType
        {
            Largest,
            Smallest,
            Longest,
            Shortest,
            OldestPremiereDate,
            LatestPremiereDate,
            HighestRated,
            LowestRated,
            FirstAdditionToServer,
            LatestAdditionToServer,
            HighestBitrate,
            LowestBitrate
        }

        private EStatisticType WhichStatistic { get; set; }
        private EVideoType VideoType { get; set; }

        private Statistics2026DB _Database { get; set; }
        private User? _User { get; set; } = null;
        public StatGen( EStatisticType statType, User? user, EVideoType videoType, Statistics2026DB db )
        {
            WhichStatistic = statType;
            VideoType = videoType;
            _User = user;
            _Database = db;
        }

        public class StatCardValues
        {
            public string Value = string.Empty;
            public string SecondValue = string.Empty;
            public string Name = string.Empty;
            public string ItemId = string.Empty;
            public string ImageUrl = string.Empty;
        };

        public async Task<StatCardValues> GetStatCardValuesAsync()
        {
            string sql = SQL();

            var retVal = new StatCardValues();

            var sqlCmd = new SQLCmdDef( sql );

            var cmd = new SQLCmdDef( sql );
            await _Database.ExecuteCommandAsync( new SQLCmdDef( sql ), statement =>
            {
                IResultSet row = statement.Current;
                retVal.ItemId = row.GetString( 0 );
                retVal.Name = row.GetString( 1 );
                retVal.ImageUrl = row.GetString( 2 );
                retVal.Value = Value( row, 3 );
                retVal.SecondValue = SecondValue( row, 3 );
                return Task.FromResult(false);
            } ).ConfigureAwait( false );
            return retVal;
        }

        public async Task<StatCard> GetStatCardAsync()
        {
            string title = Title();
            string help = Help();
            var retVal = new TextBasedStatCard( title, help, EStatCardStyle.eDetailed );

            StatCardValues statCardValues = await GetStatCardValuesAsync().ConfigureAwait( false );

            retVal.AddLine( statCardValues.Value, false );
            if( statCardValues.SecondValue.IsNullOrEmpty() )
            {
                retVal.AddLine( statCardValues.Name, false );
            }
            else
            {
                retVal.AddLine( statCardValues.SecondValue, false );
                retVal.AddLine( statCardValues.Name, false );
            }

            retVal.ImageUrl = statCardValues.ImageUrl;
            retVal.MediaItemId = statCardValues.ItemId;
            return retVal;
        }

        private string SQL()
        {
            string nameField = NameField();
            string fieldName = FieldFor();
            string orderClause = OrderClause();
            string tableName = TableName();
            string whereClause = WhereClause();
            string retVal = "SELECT "
                + $"  ItemId"
                + $", {nameField}"
                + $", ImageUrl"
                + $", {fieldName}"
                + $" FROM {tableName} "
                + $" {whereClause} "
                + $" ORDER BY {orderClause} LIMIT 1"
                ;
            return retVal;
        }
        private string NameField()
        {
            return VideoType == EVideoType.Movie ? "PrimaryName" : VideoType == EVideoType.Episode ? "PrimaryName" : "Name";
        }

        private string TableName()
        {
            return VideoType == EVideoType.Movie ? "Media" : VideoType == EVideoType.Episode ? "Media" : "Series";
        }

        private string FieldFor()
        {
            string fieldName = string.Empty;
            switch( WhichStatistic )
            {
                case EStatisticType.Largest:
                case EStatisticType.Smallest:
                    fieldName = "FileSize";
                    break;
                case EStatisticType.Longest:
                case EStatisticType.Shortest:
                    fieldName = "RunTimeTicks";
                    break;
                case EStatisticType.HighestRated:
                case EStatisticType.LowestRated:
                    fieldName = "Rating";
                    break;
                case EStatisticType.HighestBitrate:
                case EStatisticType.LowestBitrate:
                {
                    fieldName = VideoType == EVideoType.Movie
                        ? "TotalBitrate"
                        : VideoType == EVideoType.Series ? "AverageBitrate AS TotalBitrate" : "TotalBitrate";
                }

                break;
                case EStatisticType.LatestPremiereDate:
                case EStatisticType.OldestPremiereDate:
                    fieldName = "PremiereDate";
                    break;
                case EStatisticType.LatestAdditionToServer:
                case EStatisticType.FirstAdditionToServer:
                    fieldName = "DateAdded";
                    break;
                default:
                    break;
            }

            return fieldName;
        }

        private string OrderClause()
        {
            string orderClause = string.Empty;
            switch( WhichStatistic )
            {
                case EStatisticType.Largest:
                    orderClause = "FileSize DESC";
                    break;
                case EStatisticType.Smallest:
                    orderClause = "FileSize ASC";
                    break;
                case EStatisticType.Longest:
                    orderClause = "RunTimeTicks DESC";
                    break;
                case EStatisticType.Shortest:
                    orderClause = "RunTimeTicks ASC";
                    break;
                case EStatisticType.HighestRated:
                    orderClause = "Rating DESC";
                    break;
                case EStatisticType.LowestRated:
                    orderClause = "Rating ASC";
                    break;
                case EStatisticType.HighestBitrate:
                    orderClause = "TotalBitrate DESC";
                    break;
                case EStatisticType.LowestBitrate:
                    orderClause = "TotalBitrate ASC";
                    break;
                case EStatisticType.LatestPremiereDate:
                    orderClause = "PremiereDate DESC";
                    break;
                case EStatisticType.OldestPremiereDate:
                    orderClause = "PremiereDate ASC";
                    break;
                case EStatisticType.LatestAdditionToServer:
                    orderClause = "DateAdded DESC";
                    break;
                case EStatisticType.FirstAdditionToServer:
                    orderClause = "DateAdded ASC";
                    break;
                default:
                    break;
            }

            return orderClause;
        }

        private void throwHandleEpisode()
        {
            throwHandleEpisode();
        }

        public static string validDateClause( string columnName )
        {
            return $"{columnName} IS NOT NULL AND {columnName} != '' AND {columnName} != '0001-01-01T00:00:00.0000000'";
        }

        private string WhereClause()
        {
            var whereClauseList = new List<string>();
            switch( WhichStatistic )
            {
                case EStatisticType.Largest:
                case EStatisticType.Smallest:
                    whereClauseList.Add( "FileSize > 0" );
                    break;

                case EStatisticType.Longest:
                case EStatisticType.Shortest:
                    whereClauseList.Add( "RunTimeTicks > 0" );
                    break;

                case EStatisticType.HighestBitrate:
                case EStatisticType.LowestBitrate:
                    whereClauseList.Add( "TotalBitrate > 0" );
                    break;
                case EStatisticType.HighestRated:
                case EStatisticType.LowestRated:
                    whereClauseList.Add( "Rating > 0" );
                    break;
                case EStatisticType.OldestPremiereDate:
                case EStatisticType.LatestPremiereDate:
                    whereClauseList.Add( validDateClause( "PremiereDate" ) );
                    break;
                case EStatisticType.LatestAdditionToServer:
                case EStatisticType.FirstAdditionToServer:
                    whereClauseList.Add( validDateClause( "DateAdded" ) );
                    break;
                default:
                    break;
            }

            if( VideoType == EVideoType.Movie )
                whereClauseList.Add( "NOT IsEpisode" );
            else if( VideoType == EVideoType.Episode )
                whereClauseList.Add( "IsEpisode" );

            return whereClauseList.Count > 0 ? HelperFuncs.JoinWhereClauses( whereClauseList ) + " " : string.Empty;
        }

        private string Title()
        {
            string title = string.Empty;
            switch( WhichStatistic )
            {
                case EStatisticType.Largest:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.LargestMovie;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.BiggestSeries;
                    else
                        throwHandleEpisode();
                }

                break;
                case EStatisticType.Smallest:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.SmallestMovie;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.SmallestSeries;
                    else
                        throwHandleEpisode();
                }

                break;
                case EStatisticType.Longest:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.LongestMovie;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.LongestSeries;
                    else
                        throwHandleEpisode();
                }

                break;
                case EStatisticType.Shortest:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.ShortestMovie;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.ShortestSeries;
                    else
                        throwHandleEpisode();
                }

                break;
                case EStatisticType.HighestRated:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.HighestRatedMovie;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.HighestRatedSeries;
                    else
                        throwHandleEpisode();
                }

                break;
                case EStatisticType.LowestRated:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.LowestRatedMovie;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.LowestRatedSeries;
                    else
                        throwHandleEpisode();
                }

                break;
                case EStatisticType.HighestBitrate:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.HighestBitrateMovie;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.HighestBitrateSeries;
                    else
                        throwHandleEpisode();
                }

                break;
                case EStatisticType.LowestBitrate:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.LowestBitrateMovie;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.LowestBitrateSeries;
                    else
                        throwHandleEpisode();
                }

                break;
                case EStatisticType.LatestPremiereDate:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.LatestMoviePremiere;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.LatestSeriesPremiere;
                    else
                        title = Constants.LatestEpisodePremiere;
                }

                break;
                case EStatisticType.OldestPremiereDate:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.OldestMoviePremiere;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.OldestSeriesPremiere;
                    else
                        title = Constants.OldestEpisodePremiere;
                }

                break;
                case EStatisticType.LatestAdditionToServer:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.LatestMovieAddition;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.LatestSeriesAddition;
                    else
                        title = Constants.LatestEpisodeAddition;
                }

                break;
                case EStatisticType.FirstAdditionToServer:
                {
                    if( VideoType == EVideoType.Movie )
                        title = Constants.FirstMovieAddition;
                    else if( VideoType == EVideoType.Series )
                        title = Constants.FirstSeriesAddition;
                    else
                        title = Constants.FirstEpisodeAddition;
                }

                break;
                default:
                    break;
            }

            return title;
        }

        private string Help()
        {
            string help = string.Empty;
            switch( WhichStatistic )
            {
                case EStatisticType.Largest:
                    break;
                case EStatisticType.Smallest:
                    break;
                case EStatisticType.Longest:
                    break;
                case EStatisticType.Shortest:
                    break;
                case EStatisticType.HighestRated:
                    break;
                case EStatisticType.LowestRated:
                    break;
                case EStatisticType.HighestBitrate:
                    break;
                case EStatisticType.LowestBitrate:
                    break;
                case EStatisticType.LatestPremiereDate:
                    break;
                case EStatisticType.OldestPremiereDate:
                    break;
                case EStatisticType.LatestAdditionToServer:
                    break;
                case EStatisticType.FirstAdditionToServer:
                    break;
                default:
                    break;
            }

            return help;
        }

        private string Value( IResultSet sqlResultValue, int index )
        {
            string? value;
            switch( WhichStatistic )
            {
                case EStatisticType.Smallest:
                case EStatisticType.Largest:
                {
                    long size = sqlResultValue.GetInt64( index );
                    value = HelperFuncs.PrettyPrintSize( size );
                }

                break;
                case EStatisticType.Longest:
                case EStatisticType.Shortest:
                {
                    long runTimeTicks = sqlResultValue.GetInt64( index );
                    value = new TimeSpan( runTimeTicks ).ToString( @"hh\:mm\:ss" );
                }

                break;
                case EStatisticType.HighestRated:
                case EStatisticType.LowestRated:
                {
                    string rating = sqlResultValue.GetFloat( index ).ToString( "F1" );
                    value = $"{rating} / 10";
                }

                break;
                case EStatisticType.HighestBitrate:
                case EStatisticType.LowestBitrate:
                {
                    decimal bitrate = Math.Round( (decimal)sqlResultValue.GetInt64( index ) / 1000 );
                    value = $"{bitrate:N0} Kbps";
                }

                break;
                case EStatisticType.OldestPremiereDate:
                case EStatisticType.LatestPremiereDate:
                {
                    DateTimeOffset? premiereDate = HelperFuncs.ReadDateTime( sqlResultValue.GetString( index ) );
                    value = premiereDate?.ToTZShortString( true, true ) ?? string.Empty;
                }

                break;
                case EStatisticType.FirstAdditionToServer:
                case EStatisticType.LatestAdditionToServer:
                {
                    DateTimeOffset? premiereDate = HelperFuncs.ReadDateTime( sqlResultValue.GetString( index ) );
                    value = premiereDate?.ToTZShortString( true ) ?? string.Empty;
                }

                break;

                default:
                    value = string.Empty;
                    break;
            }

            return value;
        }

        private string SecondValue( IResultSet sqlResultValue, int index )
        {
            string secondValue = string.Empty;
            switch( WhichStatistic )
            {
                case EStatisticType.Smallest:
                case EStatisticType.Largest:
                case EStatisticType.Longest:
                case EStatisticType.Shortest:
                case EStatisticType.HighestRated:
                case EStatisticType.LowestRated:
                case EStatisticType.HighestBitrate:
                case EStatisticType.LowestBitrate:
                    break;
                case EStatisticType.OldestPremiereDate:
                case EStatisticType.LatestPremiereDate:
                {
                    DateTimeOffset? premiereDate = HelperFuncs.ReadDateTime( sqlResultValue.GetString( index ) );
                    if( premiereDate == null )
                        secondValue = string.Empty;
                    else
                        secondValue = TimeSince( premiereDate.Value );
                }

                break;
                case EStatisticType.FirstAdditionToServer:
                case EStatisticType.LatestAdditionToServer:
                {
                    DateTimeOffset? premiereDate = HelperFuncs.ReadDateTime( sqlResultValue.GetString( index ) );
                    if( premiereDate == null )
                        secondValue = string.Empty;
                    else
                        secondValue = TimeSince( premiereDate.Value );
                }

                break;

                default:
                    break;
            }

            return secondValue;
        }
        private string CheckForPlural( string value, decimal number, string starting = "", string ending = "", bool removeZero = true )
        {
            if( number == 1 )
                return $" {starting} {number} {value} {ending}";
            if( number == 0 && removeZero )
                return string.Empty;
            return $" {starting} {number} {value}s {ending}";
        }

        private string TimeSince( System.DateTimeOffset? date )
        {
            if( date == null )
                return string.Empty;

            int yearDiff = DateTimeOffset.UtcNow.Year - date.Value.UtcDateTime.Year;
            int monthDiff = DateTimeOffset.UtcNow.Month - date.Value.UtcDateTime.Month;

            int numberOfTotalMonths = ( yearDiff * 12 ) + monthDiff;
            if( numberOfTotalMonths > 3 )
            {
                decimal numberOfYears = Math.Floor( numberOfTotalMonths / (decimal)12 );
                decimal numberOfMonth = Math.Floor( ( ( numberOfTotalMonths / (decimal)12 ) - numberOfYears ) * 12 );
                return $"{CheckForPlural( "year", numberOfYears, string.Empty, string.Empty, false )} {CheckForPlural( "month", numberOfMonth, "and" )} ago";
            }
            else
            {
                int numberOfDays = DateTimeOffset.Now.DayOfYear - date.Value.DayOfYear;
                if( numberOfDays < 0 )
                    numberOfDays *= -1;
                if( numberOfDays == 0 )
                {
                    return $"Today";
                }
                else if( numberOfDays == 1 )
                {
                    return $"Yesterday";
                }
                else
                    return $"{CheckForPlural( "day", numberOfDays, string.Empty, string.Empty, false )} ago";
            }
        }
    };
}
