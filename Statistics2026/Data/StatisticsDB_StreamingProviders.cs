using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using ServiceStack;
using SQLitePCL.pretty;
using Statistics2026.Utilities;
using System.Collections.Concurrent;
using System.Text.Json;

namespace Statistics2026.Data
{
    public sealed partial class Statistics2026DB
    {
        public async Task<List<StreamingProvider>> GetStreamingProvidersAsync( List<int> ids, bool forceIncludeJustWatch, bool locked )
        {
            CheckIsValid( ECheckLevel.eReport );

            if( forceIncludeJustWatch )
            {
                ids.Insert( 0, 0 );
            }

            ids = ids.Distinct().ToList();

            var cmd = SQLCmdDef.CreateSQLCmdDef( "SELECT ProviderId, Name, LogoPath, DisplayPriority, UrlTemplate FROM StreamingProviders WHERE ProviderId IN (<KEYLIST>) ORDER BY DisplayPriority ASC", "<KEYLIST>", ids.ConvertAll( x => (object)x ) );
            List<StreamingProvider> retVal = [];
            await ExecuteCommandAsync( cmd, statement =>
            {
                IResultSet row = statement.Current;
                int curr = 0;
                int id = row.GetInt( curr++ );
                string name = row.GetString( curr++ );
                string logoPath = row.GetString( curr++ );
                int displayPriority = row.GetInt( curr++ );
                string urlTemplate = row.GetString( curr++ );

                var currProvider = new StreamingProvider()
                {
                    ProviderId = id,
                    ProviderName = name,
                    LogoPath = logoPath,
                    DisplayPriority = displayPriority,
                    ProviderType = string.Empty,
                    UrlTemplate = urlTemplate
                };
                retVal.Add( currProvider );
                return Task.FromResult( true );
            }, locked: locked ).ConfigureAwait( false );

            retVal = retVal.OrderBy( provider => provider.DisplayPriority ).ToList();
            return retVal;
        }
    }
}
