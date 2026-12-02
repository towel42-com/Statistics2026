using MediaBrowser.Controller.Entities;
using Statistics2026.Utilities;
using System.Collections.Concurrent;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task AddAllPeopleTaskImplAsync()
        {
            CheckIsValid( ECheckLevel.eUpdate );

            Logger().Debug( $"Starting People Analysis" );

            SetProgress( 0 );
            List<Video> videoList = EmbyHelperFuncs.GetAllEpisodesAndMovies( null, LibraryManager() );
            SetProgress( 100 );

            if( videoList == null )
            {
                return;
            }

            CancellationToken token = _CancellationToken.GetValueOrDefault();
            token.ThrowIfCancellationRequested();

            SetProgress( 0 );

            Dictionary<string, Person> allActors = [];
            for( int ii = 0; ii < videoList.Count; ++ii )
            {
                if( ( ii % 50 ) == 0 )
                {
                    await YieldIfHighPriorityActiveAsync( token ).ConfigureAwait( false );
                    token.ThrowIfCancellationRequested();
                }

                Video video = videoList[ ii ];
                if( video == null )
                    continue;

                Person[] actors = EmbyHelperFuncs.GetActorsForVideo( video, LibraryManager() );
                if( actors == null )
                    continue;

                foreach( Person actor in actors )
                {
                    if( actor != null )
                    {
                        string actorId = actor.Id.ToString();
                        if( !allActors.ContainsKey( actorId ) )
                        {
                            allActors.Add( actorId, actor );
                        }
                    }
                }
            }

            token.ThrowIfCancellationRequested();

            double count = allActors.Count;
            int completedCount = 0;

            List<SQLCmdDef> sqlCmds = [];
            sqlCmds.Add( GetDeleteAllInvalidCmd( allActors.Keys.ToList(), "People", "ItemId" ) );

            if( allActors.Count != 0 )
            {
                using( _ = new AutoTimer( $"    Analyze People - Getting Commands", Logger() ) )
                {
                    foreach( Person actor in allActors.Values )
                    {
                        if( ( completedCount % 200 ) == 0 )
                        {
                            await YieldIfHighPriorityActiveAsync( token ).ConfigureAwait( false );
                            token.ThrowIfCancellationRequested();
                        }

                        if( actor == null )
                            continue;

                        SQLCmdDef? cmd = AddPerson( actor );
                        if( cmd == null )
                            continue;
                        sqlCmds.Add( cmd! );

                        token.ThrowIfCancellationRequested();

                        int currProgress = Interlocked.Increment( ref completedCount );
                        SetProgress( 80.0 * currProgress / count );
                        Logger().Debug( $"    Processed Person ({currProgress} of {count}) - {actor.Name}" );
                    }
                }
            }

            token.ThrowIfCancellationRequested();

            using( _ = new AutoTimer( $"    Analyze People - Executing Commands", Logger() ) )
            {
                SetProgress( 80 );
                await ExecuteCommandsAsync( sqlCmds ).ConfigureAwait( false );
                SetProgress( 100 );
                Logger().Debug( $"Finished People Analysis" );
            }
        }


        public SQLCmdDef? AddPerson( Person person )
        {
            CheckIsValid( ECheckLevel.eUpdate );

            if( person == null )
            {
                return null;
            }

            string sql =
                "INSERT INTO People \n" +
                "(\n" +
                    "  ItemId\n" +
                    ", Name\n" +
                ")\n" +
                " VALUES \n" +
                "(\n" +
                    "  @ItemId\n" +
                    ", @Name\n" +
               ")\n" +
                " ON CONFLICT(ItemId) \n" +
                " DO UPDATE \n" +
                " SET \n" +
                    "  Name=@Name\n"
                    ;

            var retVal = new SQLCmdDef( sql,
            [
                ("@ItemId", person.Id.ToString()),
                ("@Name", person.Name)
            ] );

            return retVal;
        }
    }
}
