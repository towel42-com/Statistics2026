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

            SetProgress( 0 );

            ConcurrentDictionary<string, Person> allActors = [];
            for( int ii = 0; ii < videoList.Count; ++ii )
            {
                if( ( ii % 50 ) == 0 )
                    await YieldIfHighPriorityActiveAsync().ConfigureAwait( false );

                Video video = videoList[ ii ];
                Person[] actors = EmbyHelperFuncs.GetActorsForVideo( video, LibraryManager() );
                foreach( Person actor in actors )
                {
                    if( actor != null )
                    {
                        allActors.TryAdd( actor.Id.ToString(), actor );
                    }
                }
            }


            double count = allActors.Count;
            int completedCount = 0;

            List<SQLCmdDef> sqlCmds = [];
            sqlCmds.Add( GetDeleteAllInvalidCmd( allActors.Keys.ToList(), "People", "ItemId" ) );

            using( var timer = new AutoTimer( $"    Analyze People - Getting Commands", Logger() ) )
            {
                foreach( Person actor in allActors.Values )
                {
                    if( ( completedCount % 200 ) == 0 )
                        await YieldIfHighPriorityActiveAsync().ConfigureAwait( false );

                    if( actor == null )
                        continue;

                    SQLCmdDef? cmd = AddPerson( actor );
                    if( cmd == null )
                        continue;
                    sqlCmds.Add( cmd! );

                    CancellationToken?.ThrowIfCancellationRequested();

                    int currProgress = Interlocked.Increment( ref completedCount );
                    SetProgress( 80.0 * ( 1.0 * currProgress ) / count );
                    Logger().Debug( $"    Processed Person ({currProgress} of {count}) - {actor.Name}" );
                }
            }

            using( var timer = new AutoTimer( $"    Analyze Media - Executing Commands", Logger() ) )
            {
                SetProgress( 80 );
                await ExecuteCommandsAsync( sqlCmds ).ConfigureAwait( false );
                SetProgress( 100 );
                Logger().Debug( $"Finished Media Analysis" );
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
