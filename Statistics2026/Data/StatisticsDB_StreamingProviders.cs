using ServiceStack;
using SQLitePCL.pretty;
using Statistics2026.Utilities;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task<List<StreamingProvider>> GetStreamingProvidersAsync( List<(int, string)> ids, bool forceIncludeJustWatch, string isoCode, string primName, string secName, bool locked )
        {
            CheckIsValid( ECheckLevel.eReport );

            if( forceIncludeJustWatch )
            {
                ids.Insert( 0, (0, string.Empty) );
            }

            ids = ids.Distinct().ToList();

            List<object> paramList = ids.Select( x => (object)x.Item1 ).ToList();

            var cmd = SQLCmdDef.CreateSQLCmdDef( "SELECT ProviderId, Name, LogoPath, DisplayPriority FROM StreamingProviders WHERE ProviderId IN (<KEYLIST>) ORDER BY DisplayPriority ASC", "<KEYLIST>", paramList );
            List<StreamingProvider> retVal = [];
            await ExecuteCommandAsync( cmd, statement =>
            {
                IResultSet row = statement.Current;
                int curr = 0;
                int id = row.GetInt( curr++ );
                string name = row.GetString( curr++ );
                string logoPath = row.GetString( curr++ );
                int displayPriority = row.GetInt( curr++ );

                string? url = JustWatchInterface.BuildSearchUrl( id, isoCode, primName, secName );

                var currProvider = new StreamingProvider()
                {
                    ProviderId = id,
                    ProviderName = name,
                    LogoPath = logoPath,
                    DisplayPriority = displayPriority,
                    ProviderType = string.Empty,
                    UrlTemplate = url ?? string.Empty
                };
                retVal.Add( currProvider );
                return Task.FromResult( true );
            }, locked: locked ).ConfigureAwait( false );

            retVal = retVal.OrderBy( provider => provider.DisplayPriority ).ToList();
            return retVal;
        }
    }
}
