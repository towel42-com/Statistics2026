using MediaBrowser.Common.Net;
using MediaBrowser.Model.Serialization;
using ServiceStack;
using Statistics2026.Utilities;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;

public class JustWatchInterface
{
    private static readonly ConcurrentDictionary<string, Dictionary<int, string>> _Cache = new ConcurrentDictionary<string, Dictionary<int, string>>();
    public static void ClearCache()
    {
        _Cache.Clear();
    }

    private static readonly Dictionary<string, string> LocalizedJustWatchSearchPaths =
        new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase )
        {
            { "de", "Suche" }, { "at", "Suche" }, { "ch", "Suche" },
            { "it", "cerca" },
            { "fr", "recherche" }, { "be", "recherche" },
            { "es", "busqueda" }, { "mx", "busqueda" }, { "ar", "busqueda" },
            { "co", "busqueda" }, { "cl", "busqueda" }, { "pe", "busqueda" },
            { "br", "busca" }, { "pt", "busca" },
            { "nl", "zoeken" },
            { "pl", "szukaj" },
            { "se", "sok" }, { "no", "sok" }, { "dk", "soeg" }, { "fi", "haku" },
            { "tr", "arama" }, { "ru", "poisk" },
            { "jp", "検索" }, { "kr", "검색" }, { "tw", "搜尋" }, { "hk", "搜尋" },
            { "id", "cari" }, { "my", "cari" }, { "th", "ค้นหา" }
        };

    private static string BuildUrl( string host, string path, string rawQuery )
    {
        var builder = new UriBuilder( "https", host )
        {
            Path = path,
            Query = rawQuery
        };
        return builder.Uri.AbsoluteUri;
    }

    public static string? BuildSearchUrl(
        int providerId,
        string countryCode,
        string primName,
        string? secName = null )
    {
        if( string.IsNullOrWhiteSpace( primName ) || string.IsNullOrWhiteSpace( countryCode ) )
        {
            return null;
        }

        string country = countryCode.Trim().ToUpperInvariant();

        string searchTerm = !string.IsNullOrWhiteSpace( secName )
            ? $"{primName.Trim()} {secName!.Trim()}"
            : primName.Trim();

        string encoded = Uri.EscapeDataString( searchTerm );

        switch( providerId )
        {
            // just watch
            case 0:
                return BuildJustWatchFallbackUrl( country, Uri.EscapeDataString( searchTerm.Replace( ' ', '+' ) ) );

            // Netflix (8 = Netflix, 1796 = Netflix basic with Ads)
            case 8:
            case 1796:
                return BuildUrl( "netflix.com", "/search", "q=" + encoded );

            // Amazon Prime Video & Amazon Video (9, 10, 119, 2100)
            case 9:
            case 10:
            case 119:
            case 2100:
                if( country == "DE" || country == "AT" )
                {
                    return BuildUrl( "www.amazon.de", "/s", "k=" + encoded + "&i=instant-video" );
                }
                if( country == "UK" || country == "GB" )
                {
                    return BuildUrl( "www.amazon.co.uk", "/s", "k=" + encoded + "&i=instant-video" );
                }
                if( country == "US" )
                {
                    return BuildUrl( "amazon.com", "/s", "k=" + encoded + "&i=instant-video" );
                }
                if( country == "JP" )
                {
                    return BuildUrl( "www.amazon.co.jp", "/s", "k=" + encoded + "&i=instant-video" );
                }
                return BuildUrl( "primevideo.com", "/search/ref=atv_nb_sr", "phrase=" + encoded );

            // Disney+ (337)
            case 337:
                return BuildUrl( "disneyplus.com", "/search", "q=" + encoded );

            // Apple TV / Apple TV+ (2, 350)
            case 2:
            case 350:
                string appleRegion = ( country == "UK" || country == "GB" ) ? "gb" : country.ToLowerInvariant();
                return BuildUrl( "apple.com", "/" + appleRegion + "/search", "term=" + encoded );

            // Max / HBO Max (1899, 384)
            case 1899:
            case 384:
                return BuildUrl( "max.com", "/search", "q=" + encoded );

            // Paramount+ (531, 1853)
            case 531:
            case 1853:
                return BuildUrl( "paramountplus.com", "/search/", "q=" + encoded );

            // Hulu (15)
            case 15:
                return BuildUrl( "hulu.com", "/search", "q=" + encoded );

            // Google Play Movies / YouTube Movies (3, 192)
            case 3:
                return BuildUrl( "google.com", "/store/search", "q=" + encoded + "&c=movies" );
            case 192:
                return BuildUrl( "youtube.com", "/results", "search_query=" + encoded );

            // MUBI (11)
            case 11:
                return BuildUrl( "mubi.com", "/en/search/films", "query=" + encoded );

            // RTL+ (Germany - 298)
            case 298:
                return BuildUrl( "plus.rtl.de", "/suche", "term=" + encoded );

            // Joyn / Joyn Plus (Germany - 304, 421)
            case 304:
            case 421:
                return BuildUrl( "www.joyn.de", "/suche", "q=" + encoded );

            // WOW (Germany - 30)
            case 30:
                return BuildUrl( "www.wowtv.de", "/suche", "q=" + encoded );

            // RAIPlay (Italy - 222)
            case 222:
                return BuildUrl( "www.raiplay.it", "/ricerca.html", "q=" + encoded );

            // Mediaset Infinity (Italy - 359)
            case 359:
                return BuildUrl( "mediasetinfinity.mediaset.it", "/ricerca", "q=" + encoded );

            default:
                return null;
        }
    }

    private static string BuildJustWatchFallbackUrl( string countryCode, string title )
    {
        string jwCountry = countryCode.ToLowerInvariant();
        if( jwCountry == "gb" )
        {
            jwCountry = "uk";
        }

        if( !LocalizedJustWatchSearchPaths.TryGetValue( jwCountry, out string searchSlug ) )
        {
            searchSlug = "search";
        }

        string encodedTitle = Uri.EscapeDataString( title );
        return BuildUrl( "justwatch.com", "/" + jwCountry + "/" + searchSlug, "q=" + encodedTitle );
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
