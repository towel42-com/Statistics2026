using MediaBrowser.Controller.Entities;
using ServiceStack;
using SQLitePCL.pretty;
using Statistics2026.Utilities;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        private async Task<long> NumUsersAsync( bool hasConnectUserId, bool excludeAdmin )
        {
            CheckIsValid( ECheckLevel.eReport );

            string sql = "SELECT COUNT(UserName) FROM Users ";

            List<string> conditions = [];

            if( hasConnectUserId )
                conditions.Add( "ConnectUserId <> '' AND ConnectUserId IS NOT NULL" );

            if( excludeAdmin )
                conditions.Add( "NOT IsAdministrator" );

            sql += HelperFuncs.JoinWhereClauses( conditions );

            return ( await GetSingleValueFromSQLAsync( sql ).ConfigureAwait( false ) ).ToInt64();
        }

        private Task<long> NumUsersAsync()
        {
            CheckIsValid( ECheckLevel.eReport );

            return NumUsersAsync( Statistics2026.Plugin.Instance!.Configuration.userReportSettings.hasConnectUserID, Statistics2026.Plugin.Instance!.Configuration.userReportSettings.excludeAdmin );
        }

        public async Task<StatCard> UserCountAsync()
        {
            long numUsers = await NumUsersAsync().ConfigureAwait( false );
            return ValueGroupForSingleValue( Constants.TotalUsers, null, numUsers );
        }

        public async Task<StatCard> MostActiveUsersAsync()
        {
            CheckIsValid( ECheckLevel.eReport );

            List<string> tables = await TableDefs().AllUserMediaTablesAsync().ConfigureAwait( false );

            string sqlBase =
                $"SELECT " +
                $"  Users.UserId" +
                $", Users.UserName" +
                $", SUM(<TABLE_NAME>.TotalTicksPlayed)" +
                $" FROM <TABLE_NAME>" +
                $" LEFT JOIN Users ON <TABLE_NAME>.UserId=Users.UserId"
                ;
            List<string> conditions = [];

            if( Statistics2026.Plugin.Instance!.Configuration.userReportSettings.hasConnectUserID )
                conditions.Add( "Users.ConnectUserId <> '' AND Users.ConnectUserId IS NOT NULL" );

            if( Statistics2026.Plugin.Instance!.Configuration.userReportSettings.excludeAdmin )
                conditions.Add( "NOT IsAdministrator" );

            sqlBase += HelperFuncs.JoinWhereClauses( conditions );

            var playTimeMap = new SortedDictionary<long, List<(string userId, string userName, long ticksPlayed)>>();
            foreach( string tableName in tables )
            {
                string sql = sqlBase;
                sql = sql.Replace( "<TABLE_NAME>", tableName );

                await ExecuteCommandAsync( new SQLCmdDef( sql ), statement =>
                {
                    IResultSet row = statement.Current;

                    int col = 0;
                    string userId = row.GetString( col++ );
                    string userName = row.GetString( col++ );
                    if( userId == null || userName == null )
                        return Task.FromResult( true );
                    long ticksPlayed = row.GetInt64( col++ );
                    if( !playTimeMap.TryGetValue( ticksPlayed, out List<(string userId, string userName, long ticksPlayed)>? currItem ) )
                    {
                        playTimeMap[ ticksPlayed ] = [];
                    }

                    playTimeMap[ ticksPlayed ].Add( (userId, userName, ticksPlayed) );
                    return Task.FromResult( true );
                } ).ConfigureAwait( false );
            }

            int numUsers = Plugin.Instance!.Configuration.systemSettings.numMostActiveUsers;
            string help = Constants.HelpMostActiveUsers;
            help = help.Replace( "<numUsers>", numUsers.ToString() );
            var groupData = new TableBasedStatCard( Constants.MostActiveUsers, help, [ "Days", "Hours", "Minutes" ] )
            {
                SubTitle = "By Play Time"
            };

            int cnt = 0;
            foreach( KeyValuePair<long, List<(string userId, string userName, long ticksPlayed)>> currKVP in playTimeMap.Reverse() )
            {
                foreach( (string userId, string userName, long ticksPlayed) curr in currKVP.Value )
                {
                    string userName = curr.userName;
                    string userId = curr.userId;
                    long ticks = curr.ticksPlayed;
                    var runtime = new RunTime( ticks );
                    groupData.addRow( userName, [ runtime.Days, runtime.Hours, runtime.Minutes ] );
                }

                if( cnt >= numUsers )
                    break;
                cnt++;
            }

            return groupData;
        }
    }
}