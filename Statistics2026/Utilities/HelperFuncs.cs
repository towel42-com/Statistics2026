#if DEBUG
#define DEBUG_PLUGIN
//#define DEBUG_PLUGIN_ASYNC
//#define DEBUG_DB
#endif

using MediaBrowser.Common.Extensions;
using MediaBrowser.Common.Net;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Services;
using ServiceStack;
using SQLitePCL.pretty;
using Statistics2026.Data;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.Json.Nodes;
using TimeZoneNames;

namespace Statistics2026.Utilities
{
    public static class HelperFuncs
    {
        [DllImport( "ole32.dll" )]
        private static extern int GetRunningObjectTable( int reserved, out IRunningObjectTable prot );

        [DllImport( "ole32.dll" )]
        private static extern int CreateBindCtx( int reserved, out IBindCtx ppbc );

        private static object? GetActiveVisualStudioInstance()
        {
            GetRunningObjectTable( 0, out IRunningObjectTable rot );
            rot.EnumRunning( out IEnumMoniker enumMoniker );

            IMoniker[] monikers = new IMoniker[ 1 ];
            while( enumMoniker.Next( 1, monikers, IntPtr.Zero ) == 0 )
            {
                CreateBindCtx( 0, out IBindCtx bindCtx );
                monikers[ 0 ].GetDisplayName( bindCtx, null, out string displayName );

                // Matches Visual Studio DTE monikers (e.g., !VisualStudio.DTE.17.0:12345)
                if( displayName.StartsWith( "!VisualStudio.DTE" ) )
                {
                    rot.GetObject( monikers[ 0 ], out object dte );
                    return dte;
                }
            }
            return null;
        }

        public static void AttachDebugger()
        {
#if DEBUG_PLUGIN
            if( !Debugger.IsAttached )
            {
                // This forces the server startup thread to halt and pop up a
                // "Choose Just-In-Time Debugger" window or wait for an attachment
                Debugger.Launch();
            }
            else
            {
                // If already attached, instantly trigger a breakpoint break
                Debugger.Break();
            }

            // Check if a debugger is already attached
            if( !Debugger.IsAttached )
            {
                int currentProcessId = Process.GetCurrentProcess().Id;

                // Note: Requires reference to EnvDTE / EnvDTE80 (or dynamic COM interop)
                dynamic? dte = GetActiveVisualStudioInstance();
                if( dte != null )
                {
                    foreach( dynamic proc in dte.Debugger.LocalProcesses )
                    {
                        if( proc.ProcessID == currentProcessId )
                        {
                            proc.Attach();
                            return;
                        }
                    }
                }

                // Fallback to standard prompt if no active VS instance is found
                Debugger.Launch();
            }
#endif
        }

        public static void PreDebugRun( EmbyInterfaces embyInterfaces )
        {
            if( !Debugger.IsAttached )
            {
                AttachDebugger();
            }

#if DEBUG_PLUGIN_IMAGES
            EmbyHelperFuncs.MoveMediaLocationsAsync( embyInterfaces ).GetAwaiter().GetResult();
#endif
        }

        private static readonly string[] _datetimeFormats = new string[] {
            "THHmmssK",
            "THHmmK",
            "HH:mm:ss.FFFFFFFK",
            "HH:mm:ssK",
            "HH:mmK",
            "yyyy-MM-dd HH:mm:ss.FFFFFFFK", /* NOTE: UTC default (5). */
            "yyyy-MM-dd HH:mm:ssK",
            "yyyy-MM-dd HH:mmK",
            "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
            "yyyy-MM-ddTHH:mmK",
            "yyyy-MM-ddTHH:mm:ssK",
            "yyyyMMddHHmmssK",
            "yyyyMMddHHmmK",
            "yyyyMMddTHHmmssFFFFFFFK",
            "THHmmss",
            "THHmm",
            "HH:mm:ss.FFFFFFF",
            "HH:mm:ss",
            "HH:mm",
            "yyyy-MM-dd HH:mm:ss.FFFFFFF", /* NOTE: Non-UTC default (19). */
            "yyyy-MM-dd HH:mm:ss",
            "yyyy-MM-dd HH:mm",
            "yyyy-MM-ddTHH:mm:ss.FFFFFFF",
            "yyyy-MM-ddTHH:mm",
            "yyyy-MM-ddTHH:mm:ss",
            "yyyyMMddHHmmss",
            "yyyyMMddHHmm",
            "yyyyMMddTHHmmssFFFFFFF",
            "yyyy-MM-dd",
            "yyyyMMdd",
            "yy-MM-dd",
            "o"
        };
        private static readonly string _datetimeFormatUtc = _datetimeFormats[ 5 ];
        private static readonly string _datetimeFormatLocal = _datetimeFormats[ 19 ];

        private static string GetDateTimeKindFormat( DateTimeKind kind )
        {
            return ( kind == DateTimeKind.Utc ) ? _datetimeFormatUtc : _datetimeFormatLocal;
        }

        private static bool TryParseUtcOffset( string tzOffset, out TimeSpan offset )
        {
            offset = TimeSpan.Zero;

            if( string.IsNullOrWhiteSpace( tzOffset ) )
            {
                return false;
            }

            // Handles "-08:00" (negative) and "+05:30" (explicit positive sign)
            string[] offsetFormats = { @"\+hh\:mm", @"\-hh\:mm" };

            if( TimeSpan.TryParseExact( tzOffset.Trim(), offsetFormats, CultureInfo.InvariantCulture, out offset ) )
            {
                // TimeSpan.TryParseExact ignores the leading '-' when escaped with '\-', so reapply the sign
                if( tzOffset.TrimStart().StartsWith( "-", StringComparison.Ordinal ) )
                {
                    offset = -offset;
                }

                return offset >= TimeSpan.FromHours( -14 ) && offset <= TimeSpan.FromHours( 14 );
            }

            return false;
        }

        public static DateTimeOffset? ReadDateTime( string? dateText, string tzOffset = "" ) // tzOffset of +-HH:mm
        {
            if( dateText == null )
                return null;

            try
            {
                foreach( string format in _datetimeFormats )
                {
                    bool hasTimeComponent = format.IndexOfAny( new[] { 'H', 'h', 'm', 's', 't', 'f', 'F' } ) >= 0;

                    if( !hasTimeComponent )
                    {
                        if( DateTime.TryParseExact(
                            dateText,
                            format,
                            DateTimeFormatInfo.InvariantInfo,
                            DateTimeStyles.None,
                            out DateTime parsedDate ) )
                        {
                            // 1. Date-only + tzInfo provided -> midnight on parsedDate in tzInfo's offset
                            if( TryParseUtcOffset( tzOffset, out TimeSpan offset ) )
                            {
                                return new DateTimeOffset( parsedDate, offset );
                            }

                            // 2. Date-only + tzInfo unset -> midnight on parsedDate in the local timezone
                            TimeSpan localOffset = TimeZoneInfo.Local.GetUtcOffset( parsedDate );
                            return new DateTimeOffset( parsedDate, localOffset );
                        }
                    }
                    else if( DateTimeOffset.TryParseExact(
                        dateText,
                        format,
                        DateTimeFormatInfo.InvariantInfo,
                        DateTimeStyles.None,
                        out DateTimeOffset parsed ) )
                    {
                        return parsed;
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static string? ToDateTimeParamValue( DateTimeOffset? dateValue )
        {
            if( dateValue == null )
                return null;

            return dateValue.Value.UtcDateTime.ToString( GetDateTimeKindFormat( DateTimeKind.Utc ) );
        }

        public static string StreamToString( Stream stream )
        {
            if( stream.CanSeek )
            {
                stream.Position = 0;
            }

            using( var reader = new StreamReader( stream ) )
            {
                return reader.ReadToEnd();
            }
        }

        public static string ToTZShortString( this DateTimeOffset dto, bool local, bool dateOnly = false )
        {
            TimeZoneInfo tz = local ? TimeZoneInfo.Local : TimeZoneInfo.Utc;
            TimeZoneValues abbreviations = TZNames.GetAbbreviationsForTimeZone( tz.Id, "en" );

            bool isDaylight = tz.IsDaylightSavingTime( dto );
            string? tzAbbreviation = isDaylight ? abbreviations.Daylight : abbreviations.Standard;

            DateTime dt = local ? dto.LocalDateTime : dto.UtcDateTime;

            string retVal = dt.ToShortDateString();
            if( !dateOnly )
                retVal += " " + dt.ToString( "HH:mm" ) + $" {tzAbbreviation}";
            return retVal;
        }

        public static List<string> JsonToStringArray( string json, char splitter = ',' )
        {
            List<string> retVal = [];
            try
            {
                var node = JsonNode.Parse( json );
                if( node != null && ( node is JsonArray jsonArray ) )
                {
                    foreach( JsonNode? studio in jsonArray )
                    {
                        if( studio == null )
                            continue;
                        retVal.Add( studio.ToString() );
                    }
                }
            }
            catch( Exception )
            {
                if( !json.IsNullOrEmpty() )
                    retVal = json.Split( splitter ).ToList();
            }

            retVal = retVal.Where( s => !string.IsNullOrWhiteSpace( s ) ).Select( s => s.Trim() ).ToList();
            return retVal;
        }

        public static async Task<string> GetCountryCodeAsync( IRequest? request, EmbyInterfaces embyInterfaces, CancellationToken? _cancellationToken = null )
        {
            if( request != null )
            {
                embyInterfaces.Logger().Debug( $"GetCountryCodeAsync - request: {request}" );
            }
            else
            {
                embyInterfaces.Logger().Debug( $"GetCountryCodeAsync - request: null request" );
            }

            IPAddress? clientIp = await HelperFuncs.GetCurrentIPClientAddressAsync( request, embyInterfaces, _cancellationToken ).ConfigureAwait( false );
            return await GetCountryCodeAsync( clientIp?.ToString() ?? "", embyInterfaces, _cancellationToken ).ConfigureAwait( false );
        }

        public static async Task<string> GetCountryCodeAsync( string ipAddress, EmbyInterfaces embyInterfaces, CancellationToken? _cancellationToken = null )
        {
            RegionInfo currentRegion = RegionInfo.CurrentRegion;
            string defaultIsoCode = currentRegion.TwoLetterISORegionName;
            string defaultTZOffset = DateTimeOffset.Now.ToString( "zzz" );
            embyInterfaces.Logger().Debug( $"GetCountryCodeAsync - ipaddress: {ipAddress} - default ISO Code: {defaultIsoCode} - default TZ Offset: {defaultTZOffset}" );
            (string countryCode, string tzOffset) retVal = await HelperFuncs.GetIPInfoAsync( ipAddress, embyInterfaces, defaultIsoCode, defaultTZOffset, _cancellationToken ).ConfigureAwait( false );

            return retVal.countryCode;
        }

        private static ConcurrentDictionary<string, (string countryCode, string tzOffset)> sIpLookup = [];
        private static readonly SemaphoreSlim _semaphore = new SemaphoreSlim( 1, 1 );

        public static void ClearCache()
        {
            sIpLookup.Clear();
        }

        private static async Task<(string countryCode, string tzOffset)> GetIPInfoAsync( string ipAddress, EmbyInterfaces embyInterfaces, string defaultCountryCode, string defaultTZOffset, CancellationToken? _cancellationToken = null )
        {
            await _semaphore.WaitAsync( _cancellationToken ?? CancellationToken.None ).ConfigureAwait( false );
            (string countryCode, string tzOffset) retVal = (defaultCountryCode, defaultTZOffset);
            if( string.IsNullOrWhiteSpace( ipAddress ) )
                return retVal;

            try
            {
                if( sIpLookup.TryGetValue( ipAddress, out (string countryCode, string tzOffset) value ) && ( value.countryCode != null ) )
                {
                    embyInterfaces.Logger().Debug( $"Using Cached Value" );
                    return value;
                }

                if( embyInterfaces == null || embyInterfaces.HttpClient() == null )
                {
                    return retVal;
                }

                bool found = false;
                try
                {
                    embyInterfaces.Logger().Info( $"Determining location via ipwho.is for IP address '{ipAddress}'" );
                    string path = $"/{ipAddress}";
                    var builder = new UriBuilder
                    {
                        Scheme = "https",
                        Host = "ipwho.is",
                        Path = path
                    };

                    string url = builder.Uri.ToString();
                    HttpRequestOptions options = getRequestOptions( url, _cancellationToken );

                    using( Stream response = await embyInterfaces.HttpClient().Get( options ).ConfigureAwait( false ) )
                    {
                        string rawResponse = HelperFuncs.StreamToString( response );
                        if( !string.IsNullOrWhiteSpace( rawResponse ) )
                        {
                            var jsonNode = JsonNode.Parse( rawResponse );
                            JsonObject? obj = jsonNode?.AsObject();
                            if( obj != null )
                            {
                                retVal.countryCode = obj[ "country_code" ]?.GetValue<string>() ?? defaultCountryCode;
                                retVal.tzOffset = obj[ "timezone" ]?[ "utc" ]?.GetValue<string>() ?? defaultTZOffset;
                                found = true;
                            }
                        }
                    }
                }
                catch( System.Exception ex )
                {
                    embyInterfaces.Logger().ErrorException( $"Error contacting ipapi.co for IP address '{ipAddress}'", ex );
                }

                if( found )
                {
                    embyInterfaces.Logger().Info( $"Location for '{ipAddress}' determined to be ISO Code: '{retVal.countryCode}' Timezone: '{retVal.tzOffset}'" );
                }
                else
                {
                    embyInterfaces.Logger().Warn( $"Location for '{ipAddress}' could not be determined" );
                }
                if( !sIpLookup.TryAdd( ipAddress, retVal ) )
                {
                    sIpLookup[ ipAddress ] = retVal;
                }
            }
            finally
            {
                _semaphore.Release();
            }

            return retVal;
        }

        public static string JoinWhereClauses( List<string> clauses )
        {
            if( clauses.IsNullOrEmpty() )
                return string.Empty;

            for( int ii = 0; ii < clauses.Count; ++ii )
            {
                clauses[ ii ] = $"( {clauses[ ii ]} )";
            }

            return $" WHERE {( string.Join( " AND ", clauses ) )} ";
        }

        static private readonly Dictionary<int, string> ProviderTemplates = new()
        {
            {  0, "https://justwatch.com/{isoCode}/search?q={searchInfo}" },
            {  1, "https://vudu.com" },
            {  2, "https://tv.apple.com/{isoCode}/search?term={searchInfo}" },
            {  3, "https://tv.google" },
            {  7, "https://viki.com" },
            {  8, "https://netflix.com/browse?q={searchInfo}" },
            {  9, "https://www.amazon.com/gp/video/storefront?k={searchInfo}" },
            { 10, "https://www.amazon.com/gp/video/storefront?k={searchInfo}" },
            { 11, "https://mubi.com" },
            { 15, "https://hulu.com" },
            { 26, "https://tv.youtube.com" },
            { 34, "https://mgmplus.com" },
            { 35, "https://rakuten.tv" },
            { 37, "https://paramountplus.com" },
            { 43, "https://starz.com" },
            { 68, "https://microsoft.com" },
            { 73, "https://tubitv.com" },
            { 76, "https://viaplay.com" },
            { 84, "https://unext.jp" },
            { 100, "https://bbc.co.uk" },
            { 118, "https://www.hbomax.com/search?q={searchInfo}" },
            { 119, "https://www.amazon.com/gp/video/storefront?k={searchInfo}" },
            { 124, "https://crave.ca" },
            { 130, "https://sky.com" },
            { 155, "https://cineplex.com" },
            { 175, "https://netflix.com/browse?q={searchInfo}" },
            { 177, "https://pantaflix.com" },
            { 182, "https://hollywoodsuite.ca" },
            { 190, "https://curiositystream.com/search" },
            { 192, "https://tv.youtube.com" },
            { 200, "https://www.film1.nl/zoeken" },
            { 207, "https://therokuchannel.roku.com/search" },
            { 209, "https://britbox.com" },
            { 210, "https://amcplus.com" },
            { 212, "https://hoopladigital.com" },
            { 215, "https://kanopy.com" },
            { 232, "https://www.hbomax.com/search?q={searchInfo}" },
            { 234, "https://hotstar.com" },
            { 243, "https://vudu.com" },
            { 257, "https://fubo.tv" },
            { 258, "https://criterionchannel.com" },
            { 268, "https://www.dazn.com/en-US/search" },
            { 283, "https://crunchyroll.com" },
            { 300, "https://pluto.tv/search/details/movies" },
            { 309, "https://sunnxt.com" },
            { 315, "https://hoichoi.tv" },
            { 329, "https://www.jiocinema.com/search" },
            { 337, "https://disneyplus.com" },
            { 341, "https://zee5.com" },
            { 350, "https://tv.apple.com/{isoCode}/search?term={searchInfo}" },
            { 352, "https://docplay.com" },
            { 358, "https://www.dailymotion.com/search" },
            { 384, "https://www.hbomax.com/search?q={searchInfo}" },
            { 386, "https://peacocktv.com" },
            { 387, "https://peacocktv.com" },
            { 393, "https://altt.co.in" },
            { 396, "https://shoutfactorytv.com" },
            { 424, "https://www.flixfling.com/search" },
            { 429, "https://cineverse.com" },
            { 430, "https://hiyahtv.com" },
            { 432, "https://flixole.com" },
            { 436, "https://fetchtv.com.au" },
            { 444, "https://topic.com" },
            { 445, "https://paramountplus.com" },
            { 454, "https://stan.com.au" },
            { 464, "https://kinonow.com" },
            { 475, "https://docsville.com" },
            { 521, "https://erosnow.com" },
            { 531, "https://paramountplus.com" },
            { 546, "https://wowpresentsplus.com" },
            { 551, "https://magellantv.com" },
            { 554, "https://broadpix.com" },
            { 559, "https://filmzie.com/search" },
            { 567, "https://truestory.film" },
            { 569, "https://cultpix.com" },
            { 606, "https://dekkoo.com" },
            { 613, "https://redbox.com" },
            { 632, "https://broadwayhd.com" },
            { 633, "https://filmatique.com" },
            { 634, "https://nightflightplus.com" },
            { 677, "https://classixapp.com" },
            { 692, "https://arrow-player.com" },
            { 1773, "https://plex.tv" },
            { 1794, "https://viendomovies.com" },
            { 1796, "https://semillitas.tv" },
            { 1853, "https://darkmatteritv.com" },
            { 1960, "https://www.amazon.com/gp/video/storefront?k={searchInfo}" },
            { 1962, "https://retrocrush.tv" },
            { 1967, "https://midnightpulp.com" },
            { 1973, "https://asiancrush.com" },
            { 1985, "https://www.amazon.co.uk/gp/video/storefront?k={searchInfo}" },
            { 2014, "https://cocoatv.com" },
            { 2016, "https://reby.com" },
            { 2065, "https://freemoviesplus.com" },
            { 2186, "https://fandor.com" },
            { 2187, "https://screambox.com" },
            { 2188, "https://cinehouse.tv" },
        };

        public static string GetProviderSearchUrl( int providerId, string isoCode, string title )
        {
            string encodedTitle = System.Uri.EscapeDataString( title );

            if( ProviderTemplates.TryGetValue( providerId, out string? template ) )
            {
                return template.Replace( "{searchInfo}", encodedTitle ).Replace( "{isoCode}", isoCode );
            }

            encodedTitle = System.Uri.EscapeDataString( title );
            return $"https://justwatch.com/{isoCode}/search?q={encodedTitle}";
        }


        public static string GetProviderTemplateUrl( int providerId )
        {
            if( ProviderTemplates.TryGetValue( providerId, out string? template ) )
            {
                return template;
            }

            return "https://justwatch.com/{isoCode}/search?q={searchInfo}";
        }

        public static string addToHtml( int depth, string _html )
        {
            if( _html.IsNullOrEmpty() )
                return string.Empty;

            string retVal = string.Empty;
            if( depth > 0 )
                retVal += new string( ' ', 4 * depth );
            retVal += _html;
            if( !retVal.EndsWith( "\n" ) )
                retVal += "\n";
            return retVal;
        }

        public static string MakeTableHtml( List<(string key, string value)> rows, bool inDiv = true, int depth = 0 )
        {
            if( rows.IsNullOrEmpty() )
                return string.Empty;

            string retVal = string.Empty;
            if( inDiv )
                retVal += addToHtml( depth++, "<div>" );

            retVal += addToHtml( depth++, "<ul class=\"dynamic-list\">" );
            foreach( (string key, string value) curr in rows )
            {
                retVal += addToHtml( depth++, "<li>" );
                retVal += addToHtml( depth++, "<div class=\"row\">" );
                retVal += addToHtml( depth, $"<span class=\"label\">{curr.key}</span>" );
                if( !curr.value.IsNullOrEmpty() )
                    retVal += addToHtml( depth, $"<span class=\"value\">{curr.value}</span>" );
                retVal += addToHtml( --depth, "</div>" );
                retVal += addToHtml( --depth, "</li>" );
            }
            retVal += addToHtml( --depth, "</ul>" );
            if( inDiv )
                retVal += addToHtml( --depth, "</div>" );
            return retVal;
        }

        public static string MakeTableHtml( List<string> values, bool inDiv = true, int depth = 0 )
        {
            List<(string key, string value)> rows = [];
            foreach( string curr in values )
            {
                rows.Add( (curr, "") );
            }
            return MakeTableHtml( rows, inDiv, depth );
        }

        public static string MakeTableHtml( string title, List<(string key, string value)> rows )
        {
            if( rows.IsNullOrEmpty() )
                return string.Empty;

            int depth = 0;
            string retVal = addToHtml( depth++, "<div>" );
            if( !title.IsEmpty() )
            {
                retVal += addToHtml( depth, $"<h3>{title}</h3>" );
            }

            retVal += MakeTableHtml( rows, false, depth );

            retVal += addToHtml( --depth, "</div>" );
            return retVal;
        }


        public static string MakeTableHtml( string title, List<string> values )
        {
            List<(string key, string value)> rows = [];
            foreach( string curr in values )
            {
                rows.Add( (curr, "") );
            }
            return MakeTableHtml( title, rows );
        }

        public static string PrettyPrintSize( this long bytes )
        {
            string[] suffixes = { "b", "Kb", "Mb", "Gb", "Tb", "Pb", "Eb" };

            if( bytes == 0 )
                return "0 b";

            long absBytes = Math.Abs( bytes );
            // Calculate the index in the suffixes array
            int place = Convert.ToInt32( Math.Floor( Math.Log( absBytes, 1024 ) ) );
            // Adjust the magnitude
            double num = Math.Round( absBytes / Math.Pow( 1024, place ), 1 );

            // Retain the original sign for negative byte configurations, if applicable
            return $"{Math.Sign( bytes ) * num} {suffixes[ place ]}";
        }

        public static SemaphoreSlim CreateSemaphoreSlim( bool forceSingleThread = false )
        {
            int numThreads = maxWorkers( forceSingleThread );
            return new SemaphoreSlim( numThreads, numThreads );
        }

        public static int maxWorkers( bool forceSingleThread = false )
        {
            int numThreads = forceSingleThread ? 1 : Math.Max( 1, Environment.ProcessorCount / 2 );
#if DEBUG_PLUGIN_ASYNC
            numThreads = 1;
#endif

            return numThreads;
        }

        static HashSet<string> AllowedTMDBSizes = new HashSet<string>( StringComparer.OrdinalIgnoreCase )
            {
                "w45", "w92", "w154", "w185", "w300", "w342", "w500", "w780", "h632", "original"
            };
        public static string GetTMDBUrl( string posterPath, string posterSize, bool proxy )
        {
            if( posterPath.IsNullOrEmpty() )
                return string.Empty;

            if( posterSize.IsNullOrEmpty() )
            {
                posterSize = "original";
            }

            if( !AllowedTMDBSizes.Contains( posterSize ) )
            {
                throw new ResourceNotFoundException( "Invalid image size." );
            }


            posterPath = posterPath.TrimStart( '/' ).TrimEnd( '/' );
            posterSize = posterSize.TrimStart( '/' ).TrimEnd( '/' );

            string urlBase = string.Empty;
            if( proxy )
            {
                urlBase = $"/emby/Statistics2026/tmdbimage";
            }
            else
            {
                urlBase = $"https://image.tmdb.org/t/p";
            }
            string retVal = $"{urlBase}/{posterSize}/{posterPath}";
            return retVal;
        }

        public static (string imageUrl, string itemText, string itemUrl) GetTMDBLink( string posterPath, string text, (string targetUrl, string targetHtml)? targetInfo = null, string posterSize = "w300", string? imageHeight = "105px", string? imageWidth = null, bool showImage = true )
        {
            string imageUrl = GetTMDBUrl( posterPath, posterSize, true );
            string itemText = string.Empty;
            if( !imageUrl.IsNullOrEmpty() && showImage )
            {
                itemText = $"<img loading=\"lazy\" class=\"image-proxy\" data-src=\"{imageUrl}\" ";
                if( imageHeight != null )
                {
                    itemText += $"height=\"{imageHeight}\" ";
                }
                if( imageWidth != null )
                {
                    itemText += "width=\"{imageWidth}\" ";
                }
                itemText += "/>";
            }
            itemText += text;

            string itemUrl = string.Empty;
            if( targetInfo != null )
            {
                itemUrl = targetInfo.Value.targetHtml;
                itemUrl = itemUrl.Replace( "<TARGET_URL>", targetInfo.Value.targetUrl );
                itemUrl = itemUrl.Replace( "<TARGET_TEXT>", itemText );
            }
            return (imageUrl, itemText, itemUrl);
        }

        public static HttpRequestOptions getRequestOptions( string url, CancellationToken? _cancellationToken, int? timeoutMs = null )
        {
            var options = new HttpRequestOptions
            {
                Url = url,
                CancellationToken = _cancellationToken ?? CancellationToken.None,
                CacheLength = System.TimeSpan.FromDays( 30 ),
                CacheMode = CacheMode.Unconditional,
                UserAgent = "Mozilla/5.0"
            };
            if( timeoutMs != null )
            {
                options.TimeoutMs = timeoutMs.Value;
            }
            return options;
        }

        public static void RunTimeSummary( long runtimeMS, string taskName, EmbyInterfaces embyInterfaces )
        {
            embyInterfaces.Logger().Info( $"=======================================" );
            embyInterfaces.Logger().Info( $"           {runtimeMS} ms" );
            embyInterfaces.Logger().Info( $"=======================================" );
            embyInterfaces.Logger().Info( $"Finished Statistics 2026 {taskName} task" );
        }

        static public async Task CheckForOODAsync( EmbyInterfaces embyInterfaces, List<string> reasons, System.Type okIfRunning, bool allowRunAll )
        {
            try
            {
                if( embyInterfaces == null )
                    return;
                if( TaskDef.IsStatistics2026TaskRunning( embyInterfaces, okIfRunning, false ) )
                {
                    embyInterfaces.Logger().Debug( $"System currently running" );
                    return;
                }

                embyInterfaces.Logger().Debug( $"System currently NOT running" );
                Statistics2026DB db = await Statistics2026DB.GetInstanceAsync( embyInterfaces, null, "CheckForOOD" ).ConfigureAwait( false );
                await using( db.ConfigureAwait( false ) )
                {
                    await db.InitializeAsync( null, null, null, false ).ConfigureAwait( false );

                    ILogger currLogger = embyInterfaces.Logger();
                    (bool runFullAnalysis, bool runMissingAnalysis, List<string>? oodReasons) = await EmbyHelperFuncs.AnalysisOutOfDateAsync( embyInterfaces, db ).ConfigureAwait( false );

                    embyInterfaces._logger = currLogger;
                    reasons.AddRange( oodReasons );
                    embyInterfaces.Logger().Debug( $"runFullAnalysis=${runFullAnalysis} runMissingAnalysis=${runMissingAnalysis} reasons={string.Join( ", ", reasons )}" );

                    List<TaskDef?> tasks = [];
                    if( ( !runFullAnalysis || !allowRunAll ) && runMissingAnalysis )
                    {
                        tasks.AddRange( TaskDef.GetKnownTasks( ETaskGroups.eMissing ) );
                    }
                    else if( runFullAnalysis && allowRunAll )
                    {
                        tasks.AddRange( TaskDef.GetKnownTasks( ETaskGroups.eRunAll ) );
                    }

                    if( tasks.Count != 0 )
                    {
                        _ = TaskDef.ExecuteSubTasksAsync( embyInterfaces, tasks, reasons, null, false );
                    }
                }
            }
            catch( Exception )
            {
                // Always wrap timer callbacks in try-catch blocks to keep the server stable
            }
        }

        public static async Task<T> HandleRequestAsync<T>( string requestName, EmbyInterfaces embyInterfaces, IRequest? request, Func<AutoTimer, Statistics2026DB, Task<T>> requestFunc )
        {
            using( Statistics2026DB.EnterHighPriorityScope() )
            using( var timer = new AutoTimer( $"Request: {requestName}", embyInterfaces.Logger() ) )
            {
                Statistics2026DB db = await Statistics2026DB.GetInstanceAsync( embyInterfaces, request, requestName ).ConfigureAwait( false );
                await using( db.ConfigureAwait( false ) )
                {
                    return await requestFunc( timer, db ).ConfigureAwait( false );
                }
            }
        }

        public static async Task<T> HandleRequestAsync<T>( string requestName, EmbyInterfaces embyInterfaces, Func<AutoTimer, Task<T>> requestFunc )
        {
            using( Statistics2026DB.EnterHighPriorityScope() )
            using( var timer = new AutoTimer( $"Request: {requestName}", embyInterfaces.Logger() ) )
            {
                return await requestFunc( timer ).ConfigureAwait( false );
            }
        }

        public static bool InvalidDateForMissingAnalysis( DateTimeOffset? dto, int? numDaysFutureForMissing )
        {
            if( dto == null )
                return true;

            DateTime maxDate = DateTimeOffset.Now.Date.AddDays( numDaysFutureForMissing ?? 0 );
            if( dto.Value.Date > maxDate )
                return true;

            if( dto == DateTimeOffset.MinValue )
                return true;

            return false;
        }

        public class MemoryUsage
        {
            public long _managedBefore { get; set; } = 0;
            public long _managedPeak { get; set; } = 0;
            public long _managedAfter { get; set; } = 0;
            public long _processBefore { get; set; } = 0;
            public long _processAfter { get; set; } = 0;

            public void Report( ILogger logger, string prefix, LogSeverity severity = LogSeverity.Debug )
            {
                StringBuilder builder = new();

                builder.AppendLine( $"{prefix}: --- Managed Heap Memory ---" );
                builder.AppendLine( $"{prefix}: Before: {PrettyPrintSize( _managedBefore )}" );
                builder.AppendLine( $"{prefix}: Peak:   {PrettyPrintSize( _managedPeak )}" );
                builder.AppendLine( $"{prefix}: After:  {PrettyPrintSize( _managedAfter )}" );
                builder.AppendLine( $"{prefix}: --- Total OS Process Memory (Task Manager) ---" );
                builder.AppendLine( $"{prefix}: Before: {PrettyPrintSize( _processBefore )}" );
                builder.AppendLine( $"{prefix}: After:  {PrettyPrintSize( _processAfter )}" );

                logger?.LogMultiline( "Memory Usage Report", severity, builder );
            }
        };

        public static async Task<MemoryUsage> RunAndReportMemoryAsync( bool debugLoggingEnabled, Func<Task> workload )
        {
            if( !debugLoggingEnabled )
            {
                await workload().ConfigureAwait( false );
                return new();
            }
            // Optional: Start with a clean baseline before measuring
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            var retVal = new MemoryUsage();

            // 1. Measure BEFORE
            retVal._managedBefore = GC.GetTotalMemory( forceFullCollection: false );
            retVal._processBefore = GetProcessMemory();

            // 2. Run the heavy function
            await workload().ConfigureAwait( false );

            // Measure PEAK (Optional: see how much it grew before cleanup)
            retVal._managedPeak = GC.GetTotalMemory( forceFullCollection: false );

            // 3. Force cleanup
            GC.Collect( 2, GCCollectionMode.Forced, blocking: true );
            GC.WaitForPendingFinalizers();
            GC.Collect( 2, GCCollectionMode.Forced, blocking: true );

            // 4. Measure AFTER
            retVal._managedAfter = GC.GetTotalMemory( forceFullCollection: false );
            retVal._processAfter = GetProcessMemory();

            return retVal;
        }

        private static void ForceFullCleanup()
        {
            GC.Collect( 2, GCCollectionMode.Forced, blocking: true );
            GC.WaitForPendingFinalizers();
            GC.Collect( 2, GCCollectionMode.Forced, blocking: true );
        }

        private static long GetProcessMemory()
        {
            using var currentProcess = Process.GetCurrentProcess();
            currentProcess.Refresh();
            return currentProcess.WorkingSet64;
        }

        public static StringBuilder getStackTrace( string? currentStack = null, IEnumerable<string>? ignoreCallList = null )
        {
            StringBuilder retVal = new();

            currentStack = currentStack ?? Environment.StackTrace;

            string[] list = currentStack.Split( new string[] { "\r\n" }, StringSplitOptions.None );
            for( int ii = 0; ii < list.Count(); ++ii )
            {
                list[ ii ] = list[ ii ].Trim();
                if( list[ ii ].Contains( "get_StackTrace" ) )
                    continue;
                if( list[ ii ].Contains( "getStackTrace" ) )
                    continue;

                if( ignoreCallList != null )
                {
                    foreach( string curr in ignoreCallList )
                    {
                        if( list[ ii ].Contains( curr ) )
                            continue;
                    }
                }

                retVal.AppendLine( $"    {list[ ii ]}" );
            }

            return retVal;
        }

        // returns the maximum line data of a string with end of lines in it
        // the prefix, will be removed from the string, if empty or only the prefix line length is considered = 0;
        public static int MaxLineLength( string text, string prefix = "" )
        {
            int maxWidth = -1;
            using( var reader = new StringReader( text ) )
            {
                string? line = null;
                while( ( line = reader.ReadLine() ) != null )
                {
                    line = line.Trim();
                    int currLineLength = line.Length;
                    if( line == prefix )
                        currLineLength = 0;
                    else if( line.StartsWith( prefix ) )
                        currLineLength -= prefix.Length;
                    maxWidth = Math.Max( maxWidth, currLineLength );
                }
            }
            return maxWidth;
        }

        public static void GetTitle( ref StringBuilder builder, string titleText, int width = 50 )
        {
            int borderWidth = 4;
            if( width <= 8 )
            {
                borderWidth = 1;
            }
            string border = new string( '-', borderWidth );
            string lhsBorder = border + " ";
            string rhsBorder = " " + border;
            borderWidth = lhsBorder.Length;

            width = Math.Max( width, MaxLineLength( titleText ) + 2 * ( borderWidth ) );

            string lineBreak = new string( '-', width );
            builder.AppendLine( lineBreak );

            using( var reader = new StringReader( titleText ) )
            {
                string? line;
                while( ( line = reader.ReadLine() ) != null )
                {
                    line = line.Trim();
                    string currLine = string.Empty;
                    if( line == "-" || line.IsEmpty() )
                    {
                        currLine = lineBreak;
                    }
                    else if( line.StartsWith( "-" ) )
                    {
                        line = line.Substring( 1 );
                        string paddedLine = line.PadCenter( width - ( 2 * borderWidth ) );
                        currLine = $"{lhsBorder}{paddedLine}{rhsBorder}";
                    }
                    else
                    {
                        if( char.IsWhiteSpace( line[ 0 ] ) )
                            currLine = line;
                        else
                            currLine = line.PadCenter( width );
                    }
                    builder.AppendLine( currLine );
                }
            }
            builder.AppendLine( lineBreak );
        }

        public static string PadCenter( this string text, int totalWidth, char paddingChar = ' ' )
        {
            if( string.IsNullOrEmpty( text ) || text.Length >= totalWidth )
            {
                return text;
            }

            int leftPadding = ( totalWidth - text.Length ) / 2;
            return text.PadLeft( text.Length + leftPadding, paddingChar )
                        .PadRight( totalWidth, paddingChar );
        }

        public static async Task ForEachAsync<TSource>(
            IEnumerable<TSource> source,
            int maxDegreeOfParallelism,
            CancellationToken cancellationToken,
            Func<TSource, CancellationToken, Task> body )
        {
            if( source == null )
                throw new ArgumentNullException( nameof( source ) );
            if( body == null )
                throw new ArgumentNullException( nameof( body ) );
            if( maxDegreeOfParallelism < 1 )
                throw new ArgumentOutOfRangeException( nameof( maxDegreeOfParallelism ) );

            var queue = new ConcurrentQueue<TSource>( source );
            int workerCount = Math.Min( maxDegreeOfParallelism, queue.Count );
            if( workerCount == 0 )
                return;

            var workers = new Task[ workerCount ];
            for( int ii = 0; ii < workerCount; ++ii )
            {
                workers[ ii ] = Task.Run( async () =>
                {
                    while( queue.TryDequeue( out TSource item ) )
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        await body( item, cancellationToken ).ConfigureAwait( false );
                    }
                }, cancellationToken );
            }

            await Task.WhenAll( workers ).ConfigureAwait( false );
        }

        public static async Task<bool> TableExistsAsync( Statistics2026DB db, string tableName )
        {
            string sql = $"SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=@TableName";
            List<(string name, object? value)> parameters = [ ("@TableName", tableName) ];

            bool exists = false;

            await db.ExecuteCommandAsync( new SQLCmdDef( sql, parameters ), statement =>
            {
                IResultSet row = statement.Current;
                long value = row.GetInt64( 0 );
                exists = value != 0;
                return Task.FromResult( true );
            } ).ConfigureAwait( false );

            return exists;
        }

        public class ColumnInfo
        {
            public string Name { get; set; } = string.Empty;
            public string Type { get; set; } = string.Empty;
            public bool NotNull { get; set; } = false;
            public string DefaultValue { get; set; } = string.Empty;
            public bool IsPrimaryKey { get; set; } = false;
        }

        public static async Task<Dictionary<string, ColumnInfo>> ColumnInfosAsync( Statistics2026DB db, string tableName, string? columnName = null )
        {
            string sql = $"SELECT name, type, \"notnull\", dflt_value, pk FROM pragma_table_info(@TableName)";
            List<(string name, object? value)> parameters =
                [
                    ("@TableName", tableName)
                ];

            if( columnName != null )
            {
                sql += " WHERE name=@ColumnName";
                parameters.Add( ("@ColumnName", columnName) );
            }

            Dictionary<string, ColumnInfo> retVal = [];
            await db.ExecuteCommandAsync( new SQLCmdDef( sql, parameters ), statement =>
            {
                IResultSet row = statement.Current;

                var colInfo = new ColumnInfo();

                int pos = 0;
                colInfo.Name = row.GetString( pos++ );
                colInfo.Type = row.GetString( pos++ );
                colInfo.NotNull = row.GetInt64( pos++ ) != 0;
                colInfo.DefaultValue = row.GetString( pos++ );
                if( !colInfo.DefaultValue.IsNullOrEmpty() )
                    colInfo.DefaultValue = colInfo.DefaultValue.Trim( '\'' );
                colInfo.IsPrimaryKey = row.GetInt64( pos++ ) != 0;
                retVal[ colInfo.Name ] = colInfo;
                return Task.FromResult( true );
            } ).ConfigureAwait( false );

            return retVal;
        }

        public static async Task<ColumnInfo?> ColumnInfoAsync( Statistics2026DB db, string tableName, string columnName )
        {
            Dictionary<string, ColumnInfo> colInfos = await ColumnInfosAsync( db, tableName, columnName ).ConfigureAwait( false );
            if( colInfos.TryGetValue( columnName, out ColumnInfo colInfo ) )
            {
                return colInfo;
            }
            return null;
        }

        // Inside your EmbyInterfaces class:
        private static IPAddress? _cachedPublicIp = null;
        private static DateTime _lastPublicIpCheckUtc = DateTime.MinValue;

        public static async Task<IPAddress?> GetServerPublicIpAsync( IHttpClient httpClient, CancellationToken cancellationToken = default )
        {
            if( _cachedPublicIp != null && ( DateTime.UtcNow - _lastPublicIpCheckUtc ) < TimeSpan.FromMinutes( 30 ) )
            {
                return _cachedPublicIp;
            }

            string[] endpoints =
            {
                new UriBuilder("https", "api.ipify.org").Uri.AbsoluteUri,
                new UriBuilder("https", "connect.emby.media") { Path = "/service/ip" }.Uri.AbsoluteUri,
            };

            foreach( string url in endpoints )
            {
                var options = new HttpRequestOptions
                {
                    Url = url,
                    CancellationToken = cancellationToken,
                    TimeoutMs = 5000
                };

                try
                {
                    using( HttpResponseInfo response = await httpClient.SendAsync( options, "GET" ).ConfigureAwait( false ) )
                    using( StreamReader reader = new StreamReader( response.Content ) )
                    {
                        string rawIp = ( await reader.ReadToEndAsync().ConfigureAwait( false ) ).Trim();

                        if( IPAddress.TryParse( rawIp, out IPAddress? parsedIp ) )
                        {
                            _cachedPublicIp = parsedIp;
                            _lastPublicIpCheckUtc = DateTime.UtcNow;
                            return parsedIp;
                        }
                    }
                }
                catch
                {
                    // Try next endpoint if this one fails
                }
            }

            return _cachedPublicIp;
        }

        public static async Task<IPAddress?> GetCurrentIPClientAddressAsync( IRequest? request, EmbyInterfaces embyInterfaces, CancellationToken? cancellationToken )
        {
            if( request == null )
                return IPAddress.None;
            embyInterfaces.Logger().Info( "Determining Client IP Address" );

            // Directly populated by Emby (handles reverse proxy headers if configured)
            IPAddress? clientIp = request.RemoteIp;

            // Fallback: manually inspect headers if proxy forwarding isn't enabled in Emby settings
            if( clientIp == null && request.Headers != null )
            {
                embyInterfaces.Logger().Debug( "The request is missing the remote IP: Checking forwarded data" );

                string forwardedFor = request.Headers[ "X-Forwarded-For" ];
                if( !string.IsNullOrWhiteSpace( forwardedFor ) )
                {
                    // X-Forwarded-For can contain a comma-separated list; the first is the original client
                    string firrstIp = forwardedFor.Split( ',' )[ 0 ].Trim();
                    if( TryParseClientIp( firrstIp, out clientIp ) && ( clientIp != null ) )
                    {
                        embyInterfaces.Logger().Debug( $"Forwarded IP found to be '{clientIp}'" );
                    }
                }
            }

            if( clientIp == null )
            {
                return IPAddress.None;
            }

            // Parse cleanly into an IPAddress (strips ports or IPv6-mapped IPv4 prefixes like ::ffff:)
            if( clientIp.IsIPv4MappedToIPv6 )
            {
                embyInterfaces.Logger().Debug( $"ClientIP is IPv4 mapped to IPv6" );
                clientIp = clientIp.MapToIPv4();
                embyInterfaces.Logger().Debug( $"IPv4 from IPv6 '{clientIp}'" );
            }

            if( IsPrivateOrLoopbackIp( clientIp ) )
            {
                embyInterfaces.Logger().Debug( $"IP is Private or the Loopback, getting Public IP address" );
                clientIp = await GetServerPublicIpAsync( embyInterfaces, cancellationToken ).ConfigureAwait( false );
                if( clientIp == null )
                {
                    embyInterfaces.Logger().Debug( $"Public IP address could nto be determined.'" );
                }
            }
            embyInterfaces.Logger().Info( $"IP was determined to be {clientIp}" );
            return clientIp;
        }

        private static bool IsPrivateOrLoopbackIp( IPAddress ipAddress )
        {
            if( IPAddress.IsLoopback( ipAddress ) )
            {
                return true;
            }

            if( ipAddress.AddressFamily == AddressFamily.InterNetwork )
            {
                byte[] bytes = ipAddress.GetAddressBytes();

                // 10.0.0.0/8
                if( bytes[ 0 ] == 10 )
                {
                    return true;
                }

                // 172.16.0.0/12 (172.16.0.0 - 172.31.255.255)
                if( bytes[ 0 ] == 172 && bytes[ 1 ] >= 16 && bytes[ 1 ] <= 31 )
                {
                    return true;
                }

                // 192.168.0.0/16
                if( bytes[ 0 ] == 192 && bytes[ 1 ] == 168 )
                {
                    return true;
                }

                // 169.254.0.0/16 (Link-local / APIPA)
                if( bytes[ 0 ] == 169 && bytes[ 1 ] == 254 )
                {
                    return true;
                }
            }
            else if( ipAddress.AddressFamily == AddressFamily.InterNetworkV6 )
            {
                // Link-local (fe80::/10), Site-local (fec0::/10), or Unique Local Address (fc00::/7)
                byte firstByte = ipAddress.GetAddressBytes()[ 0 ];
                bool isUniqueLocal = ( firstByte & 0xFE ) == 0xFC;

                return ipAddress.IsIPv6LinkLocal || ipAddress.IsIPv6SiteLocal || isUniqueLocal;
            }

            return false;
        }

        private static IPAddress GetServerIpAddress()
        {
            // Option A: Retrieve the server's active local LAN IPv4 address
            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            for( int ii = 0; ii < interfaces.Length; ii++ )
            {
                NetworkInterface adapter = interfaces[ ii ];
                if( adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback )
                {
                    continue;
                }

                IPInterfaceProperties properties = adapter.GetIPProperties();
                for( int jj = 0; jj < properties.UnicastAddresses.Count; jj++ )
                {
                    UnicastIPAddressInformation unicast = properties.UnicastAddresses[ jj ];
                    if( unicast.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback( unicast.Address ) )
                    {
                        return unicast.Address;
                    }
                }
            }

            return IPAddress.Loopback;
        }

        private static async Task<IPAddress?> GetServerPublicIpAsync( EmbyInterfaces embyInterfaces, CancellationToken? cancellationToken )
        {
            try
            {
                return await HelperFuncs.GetServerPublicIpAsync( embyInterfaces.HttpClient(), cancellationToken ?? CancellationToken.None ).ConfigureAwait( false );
            }
            catch( Exception ex )
            {
                embyInterfaces.Logger().ErrorException( "Error getting the server ip address", ex );
                // Fall through to local NIC lookup if WAN address is unavailable
            }

            return GetServerIpAddress();
        }

        private static bool TryParseClientIp( string ipString, out IPAddress parsedIp )
        {
            parsedIp = IPAddress.None;
            if( string.IsNullOrWhiteSpace( ipString ) )
            {
                return false;
            }

            string cleanIp = ipString.Trim();

            // Strip port from bracketed IPv6 like "[::1]:54321"
            if( cleanIp.StartsWith( "[", StringComparison.Ordinal ) )
            {
                int closingBracketIndex = cleanIp.IndexOf( ']' );
                if( closingBracketIndex > 1 )
                {
                    cleanIp = cleanIp.Substring( 1, closingBracketIndex - 1 );
                }
            }
            // Strip port from IPv4 like "192.168.1.50:54321" (ensure only one colon exists so raw IPv6 isn't cut)
            else
            {
                int firstColonIndex = cleanIp.IndexOf( ':' );
                if( firstColonIndex > 0 && firstColonIndex == cleanIp.LastIndexOf( ':' ) )
                {
                    cleanIp = cleanIp.Substring( 0, firstColonIndex );
                }
            }

            if( IPAddress.TryParse( cleanIp, out IPAddress tempIp ) )
            {
                parsedIp = tempIp;
                return true;
            }

            return false;
        }
    }
}
