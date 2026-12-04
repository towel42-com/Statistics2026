using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Logging;
using Statistics2026.Utilities;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        private static readonly SemaphoreSlim _dbStateSemaphore = new SemaphoreSlim( 1, 1 );
        private static readonly AsyncLocal<bool> _inComputeDBState = new AsyncLocal<bool>();
        private static bool _hasRunOnce = false;

        private async Task<bool?> ComputeDBStateAsync()
        {
            using( PauseHighPriorityScope() )
            {
                if( _inComputeDBState.Value )
                {
                    throw new InvalidOperationException(
                        $"Re-entrant deadlock in ComputeDBStateAsync!\nCall stack:\n{( HelperFuncs.getStackTrace().ToString() )}" );
                }

                CheckIsValid( ECheckLevel.eInit );

                if( !Plugin.Instance!.Configuration.systemSettings.resetDBState && Plugin.Instance!.DBStateInitialized() )
                    return null;

                await _dbStateSemaphore.WaitAsync().ConfigureAwait( false );
                _inComputeDBState.Value = true;

                try
                {
                    if( !Plugin.Instance!.Configuration.systemSettings.resetDBState && Plugin.Instance!.DBStateInitialized() )
                        return null;

                    Plugin.Instance.ResetDBState();
                    bool isFirstTime = !_hasRunOnce;
                    _hasRunOnce = true;

                    List<string> tableNames = TableDefs().tableNames();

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
                        ( createOrAlterTableNeeded, initDataNeeded ) =>
                        {
                            Plugin.Instance.SetDBState( EDBState.eSystemTablesCreated, !createOrAlterTableNeeded );
                            Plugin.Instance.SetDBState( EDBState.eSystemDataInitialized, !initDataNeeded );
                        },
                        isFirstTime
                    ).ConfigureAwait( false );

                    if( Plugin.Instance!.DBStateInitialized() )
                    {
                        await ComputeUserDataDBStateAsync( isFirstTime ).ConfigureAwait( false );
                    }

                    Plugin.Instance!.Configuration.systemSettings.resetDBState = false;
                    Statistics2026.Plugin.Instance.UpdateConfiguration( Plugin.Instance!.Configuration );
                    return true;
                }
                catch( Exception ex )
                {
                    Plugin.Instance.ResetDBState();
                    _embyInterfaces.Logger().LogMultiline( "Exception during Table Analysis", LogSeverity.Error, HelperFuncs.getStackTrace() );
                    _embyInterfaces.Logger().ErrorException( "Exception during Table Analysis", ex );
                    return false;
                }
                finally
                {
                    _inComputeDBState.Value = false;
                    _dbStateSemaphore.Release();
                }
            }
        }

        private async Task ComputeUserDataDBStateAsync( bool firstTimeThrough )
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
                },
                !firstTimeThrough
            ).ConfigureAwait( false );

            if( missing != null && missing.Count > 0 )
                DumpTable.dumpTable( [ "User", "Item ID", "Name", "Runtime Ticks", "Is Played?", "Play Count", "Total Ticks Played", "Series Name", "Season#", "Episode#" ], missing, text => Logger().Warn( text ) );
        }
    }
}
