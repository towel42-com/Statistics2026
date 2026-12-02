using MediaBrowser.Controller.Entities;
using ServiceStack;
using Statistics2026.Utilities;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task AddAllUsersTaskImplAsync()
        {
            CheckIsValid( ECheckLevel.eUpdate );

            Logger().Debug( $"Starting User Analysis" );
            SetProgress( 0 );
            List<User> userList = EmbyHelperFuncs.GetAllUsers( _embyInterfaces );
            if( userList == null )
                return;

            CancellationToken token = _CancellationToken.GetValueOrDefault();
            token.ThrowIfCancellationRequested();

            double count = userList.Count;
            int completedCount = 0;

            SetProgress( 0 );
            var sqlCmds = new List<SQLCmdDef>();
            sqlCmds.Add( GetDeleteAllInvalidCmd( userList.ConvertAll( item => (BaseItem)item ), "Users", "UserId" ) );

            if( userList.Count != 0 )
            {
                using( _ = new AutoTimer( $"    Analyze Users - Getting Commands", Logger() ) )
                {
                    for( int ii = 0; ii < userList.Count; ++ii )
                    {
                        if( ( ii % 25 ) == 0 )
                        {
                            await YieldIfHighPriorityActiveAsync( token ).ConfigureAwait( false );
                            token.ThrowIfCancellationRequested();
                        }

                        User user = userList[ ii ];
                        if( user == null )
                            continue;

                        SQLCmdDef? cmd = AddUser( user );
                        if( cmd != null )
                            sqlCmds.Add( cmd );

                        token.ThrowIfCancellationRequested();
                        int currProgress = ++completedCount;
                        SetProgress( 80.0 * currProgress / count );
                        Logger().Debug( $"    Processed User ({currProgress} of {count}) - {user.Name}" );
                    }
                }
            }

            token.ThrowIfCancellationRequested();

            using( _ = new AutoTimer( $"    Analyze Users - Executing Commands", Logger() ) )
            {
                SetProgress( 80 );
                await ExecuteCommandsAsync( sqlCmds ).ConfigureAwait( false );
                SetProgress( 100 );
            }

            Logger().Debug( $"Finished User Analysis" );
        }

        private SQLCmdDef? AddUser( User user )
        {
            CheckIsValid( ECheckLevel.eUpdate );

            if( user == null )
                return null;

            if( user.Id == null )
            {
                Logger().Error( $"AddUser {user.Name}: is missing Id" );
            }

            if( user.Name == null )
            {
                Logger().Error( $"AddUser {user.Id}: is missing Name" );
                return null;
            }

            bool isAdmin = user.Policy.IsAdministrator;
            string sql =
                "INSERT INTO Users " +
                "(" +
                    "  UserId" +
                    ", UserName" +
                    ", ConnectUserId" +
                    ", IsAdministrator" +
                    ", MediaTableName" +
                ")" +
                " VALUES " +
                "(" +
                "  @UserId" +
                ", @UserName" +
                ", @ConnectUserId" +
                ", @IsAdministrator" +
                ", @MediaTableName" +
                ") " +
                " ON CONFLICT(UserId) " +
                " DO UPDATE " +
                " SET " +
                "  UserName=@UserName" +
                " ,ConnectUserId=@ConnectUserId" +
                " ,IsAdministrator=@IsAdministrator" +
                " ,MediaTableName=@MediaTableName"
                ;
            return new SQLCmdDef( sql,
            [
                ( "@UserId", user.Id.ToString()),
                ( "@UserName", user.Name),
                ( "@ConnectUserId", user.ConnectUserId),
                ( "@IsAdministrator", isAdmin),
                ( "@MediaTableName", TableDefs().getUserTableName( user ) )
            ] );
        }
    }
}