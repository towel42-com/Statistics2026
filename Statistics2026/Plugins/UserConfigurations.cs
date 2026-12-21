#if DEBUG
#define DEBUG_OPTIONS
#endif

using MediaBrowser.Controller.Entities;
using ServiceStack.Text;
using Statistics2026.Configuration;
using Statistics2026.Utilities;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Statistics2026
{
    public partial class Plugin
    {
        class UserConfigStore
        {
            private ConcurrentDictionary<string, UserConfig> UserConfigs { get; } = [];
            private readonly EmbyInterfaces? _embyInterfaces = null;
            private readonly SemaphoreSlim _fileLock = new( 1, 1 );

            [MemberNotNullAttribute( nameof( _embyInterfaces ), nameof( UserConfigs ) )]
            private void CheckIsValid()
            {
                if( _embyInterfaces is null )
                {
                    throw new ArgumentNullException( "EmbyInterfaces is null." );
                }
                if( UserConfigs is null )
                {
                    throw new ArgumentNullException( "UserConfigs is null." );
                }
            }

            [MemberNotNullAttribute( nameof( _embyInterfaces ), nameof( UserConfigs ) )]
            private void CheckIsValid( User? user )
            {
                CheckIsValid();

                if( user == null )
                {
                    throw new UnauthorizedAccessException( "User likely is not authenticated." );
                }

                if( ( user.Id == Guid.Empty ) || string.IsNullOrWhiteSpace( user.Id.ToString( "N" ) ) )
                {
                    throw new UnauthorizedAccessException( "User Id is invalid." );
                }
            }


            public string userId( User user )
            {
                CheckIsValid( user );
                return user.Id.ToString( "N" );
            }

            public UserConfigStore( EmbyInterfaces? embyInterfaces )
            {
                _embyInterfaces = embyInterfaces ?? throw new ArgumentNullException( "embyInterfaces is null." );
            }

            private string userConfigDir()
            {
                CheckIsValid();

                string userConfigDir = Path.Combine( _embyInterfaces.ConfigManager().ApplicationPaths.PluginConfigurationsPath, "Statistics2026" );
                if( string.IsNullOrWhiteSpace( userConfigDir ) )
                {
                    throw new InvalidOperationException( "User configuration directory path is invalid." );
                }

                Directory.CreateDirectory( userConfigDir );
                return userConfigDir;
            }

            public string filePathForUser( User user )
            {
                CheckIsValid( user );

                string userPath = Path.Combine( userConfigDir(), $"userconfig_{userId( user )}.json" );
                return userPath;
            }

            public async Task<UserConfig?> LoadUserConfigAsync( User user )
            {
                CheckIsValid( user );
                string fileName = filePathForUser( user );
                if( !File.Exists( fileName ) )
                {
                    return null;
                }

                await _fileLock.WaitAsync().ConfigureAwait( false );
                try
                {
                    UserConfig? options = _embyInterfaces.JsonSerializer().DeserializeFromFile<UserConfig>( fileName );
                    return options;
                }
                finally
                {
                    _fileLock.Release();
                }
            }

            public async Task<bool> SaveUserConfigAsync( User user, UserConfig config )
            {
                CheckIsValid( user );
                string fileName = filePathForUser( user );

                await _fileLock.WaitAsync().ConfigureAwait( false );
                try
                {
                    string json = _embyInterfaces.JsonSerializer().SerializeToString( config );
#if DEBUG_OPTIONS
                    json = json.IndentJson();
#endif
                    using( StreamWriter writer = new( fileName, false, new UTF8Encoding( false ) ) )
                    {
                        await writer.WriteAsync( json ).ConfigureAwait( false );
                    }
                    return true;
                }
                finally
                {
                    _fileLock.Release();
                }
            }

            public async Task<UserConfig> ConfigForUserAsync( User user )
            {
                CheckIsValid( user );
                if( !UserConfigs.TryGetValue( userId( user ), out UserConfig? config ) )
                {
                    config = await LoadUserConfigAsync( user ).ConfigureAwait( false );
                    bool writeData = false;
                    if( config == null )
                    {
                        config = new UserConfig
                        {
                            UserId = user.Id.ToString(),
                            UserName = user.Name,
                        };
                        ( (IDataForConfig)config ).CopyData( Plugin.Instance!.Configuration );
                    }
                    else if( config.UserName != user.Name )
                    {
                        config.UserName = user.Name;
                        writeData = true;
                    }

                    await SetConfigForUserAsync( user, config, writeData ).ConfigureAwait( false );
                }
                return config;
            }

            public async Task<bool> SetConfigForUserAsync( User user, UserConfig config, bool andWrite = true )
            {
                CheckIsValid( user );

                if( config == null )
                {
                    throw new ArgumentNullException( nameof( config ) );
                }

                if( config.UserId != user.Id.ToString() )
                {
                    throw new UnauthorizedAccessException( "User ID does not match the provided configuration." );
                }

                if( andWrite )
                {
                    await SaveUserConfigAsync( user, config ).ConfigureAwait( false );
                    UserConfigs[ userId( user ) ] = config;
                }
                else
                {
                    UserConfigs.TryAdd( userId( user ), config );
                }
                return true;
            }

            public async Task<bool> DeleteUserConfigAsync( User user )
            {
                CheckIsValid( user );

                UserConfigs.TryRemove( userId( user ), out _ );

                string fileName = filePathForUser( user );
                await _fileLock.WaitAsync().ConfigureAwait( false );
                try
                {
                    if( File.Exists( fileName ) )
                    {
                        File.Delete( fileName );
                    }
                }
                catch( Exception ex )
                {
                    _embyInterfaces.Logger().Error( $"Error deleting user configuration file for user {user.Name} ({user.Id} - '{fileName}'): {ex.Message}" );
                    return false;
                }
                finally
                {
                    _fileLock.Release();
                }
                return true;
            }
        }

        private readonly UserConfigStore? _UserStore;

        public Task<UserConfig> ConfigForUserAsync( User user )
        {
            if( _UserStore is null )
            {
                throw new InvalidOperationException( "UserConfigStore is not initialized." );
            }
            return _UserStore.ConfigForUserAsync( user );
        }

        public Task<bool> SetConfigForUserAsync( User user, UserConfig config )
        {
            if( _UserStore is null )
            {
                throw new InvalidOperationException( "UserConfigStore is not initialized." );
            }

            return _UserStore.SetConfigForUserAsync( user, config );
        }

        public Task<bool> DeleteConfigForUserAsync( User user )
        {
            if( _UserStore is null )
            {
                throw new InvalidOperationException( "UserConfigStore is not initialized." );
            }

            return _UserStore.DeleteUserConfigAsync( user );
        }
    }
}
