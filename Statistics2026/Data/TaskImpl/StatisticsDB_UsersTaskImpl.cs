using MediaBrowser.Controller.Entities;
using ServiceStack;
using SQLitePCL.pretty;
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

            double count = userList.Count;
            int completedCount = 0;

            SetProgress( 0 );
            var sqlCmds = new List<SQLCmdDef>();
            await DeleteAllInvalidAsync( userList.ConvertAll( item => (BaseItem)item ), "Users", "UserId" ).ConfigureAwait( false );

            using( var timer = new AutoTimer( $"    Analyze Users - Getting Commands", Logger() ) )
            {
                IEnumerable<Task<(int index, User item, List<SQLCmdDef?> cmds)>> pool = userList.Select( ( user, index ) => Task.Run( async () =>
                {
                    (int index, User item, List<SQLCmdDef?> cmds) retVal = (index: index, item: user, cmds: new List<SQLCmdDef?>());
                    if( user == null )
                        return retVal;

                    retVal.cmds.Add( AddUser( user ) );
                    CancellationToken?.ThrowIfCancellationRequested();
                    int currProgress = Interlocked.Increment( ref completedCount );
                    SetProgress( 80.0 * ( 1.0 * currProgress ) / count );
                    Logger().Debug( $"    Processed User ({currProgress} of {count}) - {user.Name}" );
                    return retVal;
                } ) );

                CancellationToken?.ThrowIfCancellationRequested();
                (int index, User item, List<SQLCmdDef?> cmds)[] unsortedResults = await Task.WhenAll( pool ).ConfigureAwait( false );
                sqlCmds = unsortedResults
                            .Where( item => item.cmds != null )
                            .OrderBy( item => item.index )
                            .SelectMany( item => item.cmds! )
                            .Where( cmd => cmd != null )
                            .Select( cmd => cmd! )
                            .ToList();

                CancellationToken?.ThrowIfCancellationRequested();
            }

            using( var timer = new AutoTimer( $"    Analyze Users - Executing Commands", Logger() ) )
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