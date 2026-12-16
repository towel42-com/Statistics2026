using MediaBrowser.Common.Net;
using MediaBrowser.Model.Serialization;
using Statistics2026.Utilities;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;

public class JustWatchProviderHelper
{
    private static readonly ConcurrentDictionary<string, Dictionary<int, string>> _Cache = new ConcurrentDictionary<string, Dictionary<int, string>>();
    public static void ClearCache()
    {
        _Cache.Clear();
    }

    public static async Task<Dictionary<int, string>> GetProviderShortNamesAsync( EmbyInterfaces embyInterfaces, string countryCode, CancellationToken cancellationToken = default )
    {
        if( string.IsNullOrWhiteSpace( countryCode ) )
        {
            throw new ArgumentException( "Country code must be a valid 2-letter ISO code.", nameof( countryCode ) );
        }

        string normalizedCountry = countryCode.Trim().ToUpperInvariant();

        if( !_Cache.TryGetValue( normalizedCountry, out Dictionary<int, string>? providerMap ) )
        {
            var requestPayload = new GraphQlRequest
            {
                OperationName = "GetPackages",
                Variables = new GraphQlVariables
                {
                    Country = normalizedCountry
                },
                Query = @"
                query GetPackages($country: Country!) {
                  packages(country: $country, platform: WEB) {
                    packageId
                    shortName
                    clearName
                  }
                }"
            };

            string jsonBody = embyInterfaces.JsonSerializer().SerializeToString( requestPayload );

            HttpRequestOptions options = HelperFuncs.getRequestOptions( "https://apis.justwatch.com/graphql", cancellationToken );
            options.RequestContent = jsonBody.ToCharArray();
            options.RequestContentType = "application/json";
            options.AcceptHeader = "application/json";

            providerMap = new Dictionary<int, string>();

            using( HttpResponseInfo response = await embyInterfaces.HttpClient().Post( options ).ConfigureAwait( false ) )
            {
                if( response.Content != null && response.StatusCode == HttpStatusCode.OK )
                {
                    string text = HelperFuncs.StreamToString( response.Content );
                    GraphQlResponse parsedResponse = embyInterfaces.JsonSerializer().DeserializeFromString<GraphQlResponse>( text );

                    if( parsedResponse?.Data?.Packages != null )
                    {
                        for( int ii = 0; ii < parsedResponse.Data.Packages.Count; ii++ )
                        {
                            JustWatchPackage package = parsedResponse.Data.Packages[ ii ];
                            if( package != null &&
                                package.PackageId > 0 &&
                                !string.IsNullOrEmpty( package.ShortName ) &&
                                !providerMap.ContainsKey( package.PackageId ) )
                            {
                                providerMap.Add( package.PackageId, package.ShortName );
                            }
                        }
                    }
                }
            }
            _Cache[ normalizedCountry ] = providerMap;
        }

        return providerMap!;
    }

    [DataContract]
    private class GraphQlRequest
    {
        [DataMember( Name = "operationName" )]
        public string OperationName { get; set; } = string.Empty;

        [DataMember( Name = "variables" )]
        public GraphQlVariables Variables { get; set; } = new();

        [DataMember( Name = "query" )]
        public string Query { get; set; } = string.Empty;
    }

    [DataContract]
    private class GraphQlVariables
    {
        [DataMember( Name = "country" )]
        public string Country { get; set; } = string.Empty;
    }

    [DataContract]
    private class GraphQlResponse
    {
        [DataMember( Name = "data" )]
        public GraphQlData Data { get; set; } = new();
    }

    [DataContract]
    private class GraphQlData
    {
        [DataMember( Name = "packages" )]
        public List<JustWatchPackage> Packages { get; set; } = [];
    }

    [DataContract]
    private class JustWatchPackage
    {
        [DataMember( Name = "packageId" )]
        public int PackageId { get; set; }

        [DataMember( Name = "shortName" )]
        public string ShortName { get; set; } = string.Empty;

        [DataMember( Name = "clearName" )]
        public string ClearName { get; set; } = string.Empty;
    }
}
