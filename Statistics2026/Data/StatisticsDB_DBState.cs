using MediaBrowser.Controller.Entities;
using Statistics2026.Utilities;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        private static readonly object _padlock = new();
        private bool _IsComputingDBState { get; set; } = false;
        public bool StartComputingDBState()
        {
            bool lockTaken = false;
            try
            {
                Monitor.TryEnter( _padlock, ref lockTaken );
                if( lockTaken )
                {
                    if( _IsComputingDBState )
                        return false;
                    _IsComputingDBState = true;
                    return true;
                }
                else
                {
                    return false;
                }
            }
            finally
            {
                if( lockTaken )
                {
                    Monitor.Exit( _padlock );
                }
            }
        }

        public void EndComputingDBState()
        {
            lock( _padlock )
            {
                _IsComputingDBState = false;
            }
        }

        private async Task<bool?> ComputeDBStateAsync()
        {
            if( !StartComputingDBState() )
                return false;

            try
            {
                CheckIsValid( ECheckLevel.eInit );

                if( !Plugin.Instance!.Configuration.systemSettings.resetDBState && Plugin.Instance!.DBStateInitialized() )
                    return null;

                Plugin.Instance.ResetDBState();

                List<string> tableNames = TableDefs().tableNames();

                try
                {
                    await ValidateTablesAsync( tableNames,
                        tableName =>
                        {
                            return TableDefs().getTableDef( tableName )?.Columns ?? [];
                        },
                        tableName =>
                        {
                            return TableDefs().getTableDef( tableName )?.ValidationRequiresData ?? false;
                        },
                        null,
                        ( createTableNeeded, initDataNeeded ) =>
                        {
                            Plugin.Instance.SetDBState( EDBState.eSystemTablesCreated, !createTableNeeded );
                            Plugin.Instance.SetDBState( EDBState.eSystemDataInitialized, !initDataNeeded );
                        }
                    ).ConfigureAwait( false );

                    await ComputeUserDataDBStateAsync().ConfigureAwait( false );

                    Plugin.Instance!.Configuration.systemSettings.resetDBState = false;
                    Statistics2026.Plugin.Instance.UpdateConfiguration( Plugin.Instance!.Configuration );
                    return true;
                }
                catch
                {
                    throw;
                }
            }
            finally
            {
                EndComputingDBState();
            }
        }

        private async Task ComputeUserDataDBStateAsync()
        {
            CheckIsValid( ECheckLevel.eInit );

            if( !Plugin.Instance!.DBStateInitialized() )
            {
                throw new ArgumentNullException( "Plugin.Instance is null or Plugin.Instance.DBState is null" );
            }

            List<User> users = EmbyHelperFuncs.GetAllUsers( _embyInterfaces );
            Plugin.Instance.RemoveDBState( EDBState.eUserTablesCreated );
            if( users == null )
            {
                return;
            }

            List<string> tableNames = await TableDefs().AllUserMediaTablesAsync( false ).ConfigureAwait( false );
            var missing = new List<List<object>>();
            await ValidateTablesAsync( tableNames,
                tableName =>
                {
                    return TableDefs().UserMediaUsageColumnDefs();
                },
                tableName =>
                {
                    return true;
                },
                tableName =>
                {
                    User? user = TableDefs().getUserForTableName( tableName );
                    if( ( user != null ) && ( user.Policy.IsAdministrator ) )
                        return false;

                    List<List<object>>? missingRows = CheckUserMediaTableHasDataAsync( tableName ).GetAwaiter().GetResult();
                    if( missingRows != null )
                        missing.AddRange( missingRows );
                    return missingRows != null;
                },
                ( createTableNeeded, initDataNeeded ) =>
                {
                    Plugin.Instance.SetDBState( EDBState.eUserTablesCreated, !createTableNeeded );
                    Plugin.Instance.SetDBState( EDBState.eUserDataInitialized, !initDataNeeded );
                }
            ).ConfigureAwait( false );

            if( missing != null && missing.Count > 0 )
                DumpTable.dumpTable( [ "User", "Item ID", "Name", "Runtime Ticks", "Is Played?", "Play Count", "Total Ticks Played", "Series Name", "Season#", "Episode#" ], missing, text => Logger().Warn( text ) );
        }
    }
}
