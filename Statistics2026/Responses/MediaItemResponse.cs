using MediaBrowser.Controller.Entities;
using ServiceStack;
using ServiceStack.Text;
using SQLitePCL.pretty;
using Statistics2026.Configuration;
using Statistics2026.Data;
using Statistics2026.Utilities;
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using static Statistics2026.Data.Statistics2026DB;

namespace Statistics2026.Responses
{
    public class MediaItemResponse
    {
        public SortByText DisplayName { get; set; } = new();
        public string PremiereDate { get; set; } = string.Empty;
        public string ResolutionDetail { get; set; } = string.Empty;
        public string Codec { get; set; } = string.Empty;
        public string DolbyVisionProfile { get; set; } = string.Empty;
        public string SubtitleCodec { get; set; } = string.Empty;

        public SortByText StudioNames { get; set; } = new();
        public SortByText StreamingProviders { get; set; } = new();
        public SortByText ServerLocation { get; set; } = new();
        public SortByText SearchLocation { get; set; } = new();
        public SortByText ParentName { get; set; } = new();
        public string Validation { get; set; } = string.Empty;
        public List<string> ParentIds { get; set; } = [];
        public string Extra { get; set; } = string.Empty;
        public string Extra2 { get; set; } = string.Empty;
        public string ItemId { get; set; } = string.Empty;

        private string _itemurl = string.Empty;
        public string ItemUrl
        {
            get => _itemurl;
            set
            {
                _itemurl = value ?? string.Empty;
                if( value != null && value != string.Empty )
                    DisplayName.Text = value;
                else
                    DisplayName.Text = DisplayName.SortBy;
            }
        }

        public static async Task<List<(string id, string name, string sortName, string displayText, string url)>?> GetParentInfoAsync( User? user, string parentJson, bool? isEpisode, Func<string, string, string, Task<bool>>? isFiltered = null )
        {
            List<(string id, string name, string sortName, string displayText, string url)> retVal = [];

            if( string.IsNullOrWhiteSpace( parentJson ))
                return retVal;

            JsonArray? parentArray = null;
            try
            {
                var jsonNode = JsonNode.Parse( parentJson );
                parentArray = jsonNode?.AsArray();
            }
            catch( Exception )
            {
                return retVal;
            }

            if( parentArray == null )
                return retVal;

            for( int ii = 0; ii < parentArray.Count(); ++ii )
            {
                JsonNode? parentNode = parentArray[ ii ];
                if( parentNode == null )
                    continue;

                string name = parentNode[ "name" ]?.GetValue<string>() ?? string.Empty;
                string sortName = parentNode[ "sort_name" ]?.GetValue<string>() ?? string.Empty;
                string id = parentNode[ "id" ]?.GetValue<string>() ?? string.Empty;
                string url = parentNode[ "url" ]?.GetValue<string>() ?? string.Empty;
                if( name.IsNullOrEmpty() || sortName.IsNullOrEmpty() )
                    continue;

                if( isFiltered != null )
                {
                    if( await isFiltered( id, name, sortName ).ConfigureAwait( false ) )
                        return null;
                }

                string parentUrl = string.Empty;
                string displayText = name;

                string urlName = name;
                string currParentUrl = GetItemImageUrl.ItemHtmlFromItemId( id, url, text: urlName, showImage: await Plugin.Instance!.Configuration.ShowImagesAsync( user, ( isEpisode ?? true ) ? EReportType.eTVReport : EReportType.eMovieReport ).ConfigureAwait( false ) ) ?? string.Empty;

                if( currParentUrl.IsNullOrEmpty() )
                {
                    currParentUrl = string.Empty;
                }

                retVal.Add( (id, name, sortName, displayText, currParentUrl) );

            }
            return retVal;
        }

        public void setParentInfo( List<(string id, string name, string sortName, string displayText, string url)> parentInfo )
        {
            ParentIds = [];

            bool useList = parentInfo.Count > 1;

            string sortBy = string.Empty;
            string html = string.Empty;
            foreach( (string id, string name, string sortName, string displayText, string url) currParentInfo in parentInfo )
            {
                ParentIds.Add( currParentInfo.id );
                if( !sortBy.IsEmpty() )
                    sortBy += "_";
                sortBy += currParentInfo.sortName;

                string currUrl = currParentInfo.url;
                string currText = currParentInfo.displayText;
                string text = ( currUrl.IsNullOrEmpty() ? currText : currUrl );
                if( useList )
                {
                    html += $"    <li>{text}</li>\n";
                }
                else
                    html = text;
            }

            if( useList )
            {
                html = $"<ul>{html}</ul>";
            }
            ParentName = new() { SortBy = sortBy, Text = html };
        }

        private static string CleanSortName( string sortName )
        {
            string retVal = Regex.Replace( sortName, @"^[^a-zA-Z0-9]+", "" );
            return retVal;
        }


        private struct SearchData
        {
            public SearchData() { }
            public string Name { get; set; } = string.Empty;
            public int Season { get; set; } = 0;
            public int Episode { get; set; } = 0;
            public int Year { get; set; } = 0;
        };

        private class SearchInfo
        {
            public string DisplayName { get; set; } = string.Empty;
            public string Url { get; set; } = string.Empty;
            public string PlainTextSearchKey { get; set; } = string.Empty;

            public SearchInfo( string? input, SearchData searchData, string? encodeSpaces = null )
            {
                if( input is null || string.IsNullOrWhiteSpace( input ) )
                {
                    throw new Exception( "Invalid input" );
                }

                Url = input.Trim();
                int openBracket = Url.LastIndexOf( '<' );
                int closeBracket = Url.LastIndexOf( '>' );

                // Check if there is a "<...>" section at the end
                if( openBracket >= 0 && ( closeBracket == -1 || ( closeBracket > openBracket ) ) )
                {
                    DisplayName = Url.Substring( 0, openBracket ).Trim();

                    if( closeBracket == -1 )
                    {
                        Url = Url.Substring( openBracket + 1 ).Trim();
                    }
                    else
                    {
                        Url = Url.Substring( openBracket + 1, closeBracket - openBracket - 1 ).Trim();
                    }

                    // Strip matching surrounding double quotes if present (e.g. "Doe, John" -> Doe, John)
                    if( DisplayName.Length >= 2 && DisplayName.StartsWith( "\"" ) && DisplayName.EndsWith( "\"" ) )
                    {
                        DisplayName = DisplayName.Substring( 1, DisplayName.Length - 2 ).Trim();
                    }
                }

                if( Url.IsEmpty() )
                {
                    throw new Exception( "Invalid input" );
                }

                if( DisplayName.IsEmpty() )
                {
                    try
                    {
                        var uri = new System.Uri( Url );
                        DisplayName = uri.Host.Trim();
                    }
                    catch
                    {
                        throw new Exception( "Invalid Input" );
                    }
                }


                string season = ( searchData.Season != 0 ) ? $"S{searchData.Season:D2}" : string.Empty;
                string episode = ( searchData.Episode != 0 ) ? $"E{searchData.Episode:D2}" : string.Empty;
                if( searchData.Year != 0 && searchData.Year < 100 )
                    searchData.Year += 1900;
                string year = ( searchData.Year != 0 ) ? $"{searchData.Year:D4}" : string.Empty;

                string subKey = season;
                if( !episode.IsEmpty() )
                {
                    subKey += episode;
                }

                string key = searchData.Name;
                if( !subKey.IsEmpty() )
                    key += $" {subKey}";
                if( !year.IsEmpty() )
                    key += $" {year}";
                string encodedSearchName = ( encodeSpaces == null ) ? Uri.EscapeDataString( key ) : key.Replace( " ", encodeSpaces );
                string encodedName = ( encodeSpaces == null ) ? Uri.EscapeDataString( searchData.Name ) : searchData.Name.Replace( " ", encodeSpaces );

                Dictionary<string, (string, string)> validKeys = new Dictionary<string, (string, string)>()
                                                {
                                                    { "{key}", ( encodedSearchName, key ) },
                                                    { "{name}", ( encodedName, searchData.Name ) },
                                                    { "{series}", ( encodedName, searchData.Name ) },
                                                    { "{movie}", ( encodedName, searchData.Name ) },
                                                    { "{season}", ( season, season ) },
                                                    { "{episode}", ( episode ,episode )},
                                                    { "{year}", ( year, year ) }
                                                };


                bool foundKey = false;
                foreach( string currKey in validKeys.Keys )
                {
                    foundKey = Url.Contains( currKey );
                    if( foundKey )
                        break;
                }

                if( !foundKey )
                {
                    if( !Url.EndsWith( "=" ) )
                    {
                        Url += "?q=";
                    }
                    Url += "{key}";
                }

                int firstCurly = Url.IndexOf( '{' );
                if( firstCurly != -1 )
                {
                    PlainTextSearchKey = Url.Substring( firstCurly ).Trim();
                }
                else
                    PlainTextSearchKey = "{key}";

                foreach( KeyValuePair<string, (string encoded, string plainText)> kvp in validKeys )
                {
                    Url = Url.Replace( kvp.Key, kvp.Value.encoded );
                    PlainTextSearchKey = PlainTextSearchKey.Replace( kvp.Key, kvp.Value.plainText );
                }
            }

            public string DisplayText()
            {
                string retVal = $"{DisplayName} - Click to Search for '{PlainTextSearchKey}'";
                return retVal;
            }

            public string SearchLinkHTML()
            {
                string retVal = $"<a is=\"emby-linkbutton\" href=\"{Url}\" target=\"_blank\" rel=\"noopener noreferrer\" title=\"Search for {PlainTextSearchKey}\">{DisplayText()}</a>";
                return retVal;
            }
        }


        private static SortByText getSearchData( string searchLink, SearchData searchData )
        {
            SearchInfo searchInfo;
            try
            {
                searchInfo = new SearchInfo( searchLink, searchData );
            }
            catch
            {
                return new SortByText();
            }

            string sortBy = searchInfo.PlainTextSearchKey;
            string searchLocation = searchInfo.SearchLinkHTML();

            var retVal = new SortByText()
            {
                SortBy = sortBy,
                Text = searchLocation
            };

            return retVal;
        }

        private static async Task<(MediaItemResponse? response, int col)> SetMissingDataAsync( User? user, MediaItemResponse? retVal, IResultSet row, int col, DateTimeOffset? premiereDate, bool isEpisode )
        {
            if( col != (int)Statistics2026DB.EMediaTableResponseColumns.ePosterPath )
                throw new Exception( "SetMissingData called with the wrong column" );

            if( retVal == null )
            {
                return (null, col);
            }

            string tmdbPosterPath = row.GetString( col++ ); // blank for onServer
            int seasonNum = row.GetInt( col++ );
            int episodeNum = row.GetInt( col++ );
            string parentId = row.GetString( col++ );  // blank for onServer

            bool futureDate = HelperFuncs.InvalidDateForMissingAnalysis( premiereDate, null );
            if( !tmdbPosterPath.IsNullOrEmpty() )
            {
                string tmp = string.Empty;
                (retVal.ItemUrl, retVal.DisplayName.Text, tmp) = HelperFuncs.GetTMDBLink( tmdbPosterPath, retVal.DisplayName.Text );
            }

            var searchData = new SearchData() { Name = retVal.DisplayName.SortBy, Season = seasonNum, Episode = episodeNum, Year = premiereDate?.Year ?? 0 };
            if( isEpisode )
            {
                if( retVal.ParentName.SortBy.IsNullOrEmpty() )
                {
                    return (null, col);
                }

                searchData.Name = retVal.ParentName.SortBy;
            }

            if( futureDate )
            {
                retVal.SearchLocation = new SortByText( WebUtility.HtmlEncode( "<FUTURE RELEASE>" ) );
                if( premiereDate != null )
                {
                    double daysTo = Math.Ceiling( ( premiereDate.Value - DateTimeOffset.Now ).TotalDays );
                    if( daysTo == 0 && premiereDate.Value.Date != DateTimeOffset.Now.Date )
                        daysTo = 1;
                    string msg = $"Available in {daysTo} day";
                    if( daysTo != 1 )
                        msg += "s";
                    retVal.SearchLocation = new SortByText( msg );
                    retVal.PremiereDate = premiereDate.Value.ToString( "dddd" ) + $" {retVal.PremiereDate}";
                }
            }
            else
            {
                bool canSearch = await Plugin.Instance!.Configuration.CanSearchAsync( user, isEpisode ? EReportType.eTVReport : EReportType.eMovieReport ).ConfigureAwait( false );
                if( canSearch )
                {
                    if( premiereDate != null )
                    {
                        if( premiereDate.Value.LocalDateTime.Date == DateTimeOffset.Now.Date )
                        {
                            retVal.PremiereDate = "Today" + " " + retVal.PremiereDate;
                        }
                        else if( premiereDate.Value.LocalDateTime.Date == DateTimeOffset.Now.Date.AddDays( -1 ) )
                        {
                            retVal.PremiereDate = "Yesterday" + " " + retVal.PremiereDate;
                        }
                    }
                }

                List<SortByText> searchResults = [];
                if( isEpisode )
                {
                    if( await Plugin.Instance!.Configuration.ShowSearchTheTVDBAsync( user ).ConfigureAwait( false ) )
                    {
                        searchResults.Add( getSearchData( "TheTVDB.com<https://www.thetvdb.com/search?query={name}>", searchData ) );
                    }
                }
                else
                {
                    if( await Plugin.Instance!.Configuration.ShowSearchTheMovieDBAsync( user ).ConfigureAwait( false ) )
                    {
                        searchResults.Add( getSearchData( "The Movie Database (TMDB)<https://www.themoviedb.org/search?query={key}>", searchData ) );
                    }
                }

                if( await Plugin.Instance!.Configuration.HasCustomSearchesAsync( user, isEpisode ? EReportType.eTVReport : EReportType.eMovieReport ).ConfigureAwait( false ) )
                {
                    foreach( string curr in await Plugin.Instance!.Configuration.CustomSearchLocationsAsync( user, isEpisode ? EReportType.eTVReport : EReportType.eMovieReport ).ConfigureAwait( false ) )
                    {
                        if( string.IsNullOrWhiteSpace( curr ) )
                        {
                            continue;
                        }
                        searchResults.Add( getSearchData( curr, searchData ) );
                    }
                }

                retVal.SearchLocation = new();
                if( searchResults.Count == 1 )
                {
                    retVal.SearchLocation = searchResults[ 0 ];
                }
                else if( searchResults.Count > 1 )
                {
                    int depth = 0;
                    retVal.SearchLocation.SortBy = searchResults[ 0 ].SortBy;
                    retVal.SearchLocation.Text = HelperFuncs.addToHtml( depth++, "<ul>" );

                    foreach( SortByText curr in searchResults )
                    {
                        retVal.SearchLocation.Text += HelperFuncs.addToHtml( depth++, "<li>" );
                        retVal.SearchLocation.Text += HelperFuncs.addToHtml( depth, curr.Text );
                        retVal.SearchLocation.Text += HelperFuncs.addToHtml( --depth, "</li>" );
                    }
                    retVal.SearchLocation.Text += HelperFuncs.addToHtml( --depth, "</ul>" );
                }
            }

            return (retVal, col);
        }

        private static async Task<MediaItemResponse?> AddStreamingProvidersAsync( User? user, MediaItemResponse retVal, bool? isEpisode, string isoCode, string streamingProvidersString, EmbyInterfaces embyInterfaces, Statistics2026DB db, bool locked )
        {
            List<(int, string)>? streamingProviders = null;

            try
            {
                Dictionary<string, Dictionary<int, string>> allStreamingProviders = embyInterfaces.JsonSerializer().DeserializeFromString<Dictionary<string, Dictionary<int, string>>>( streamingProvidersString );
                if( allStreamingProviders != null )
                {
                    if( allStreamingProviders.TryGetValue( isoCode, out Dictionary<int, string>? streamingProvidersMap ) )
                    {
                        streamingProviders = streamingProvidersMap.Select( kvp => (kvp.Key, kvp.Value) ).ToList();
                    }
                }
            }
            catch
            {
            }

            if( streamingProviders == null )
                streamingProviders = [];

            PluginConfiguration? config = Plugin.Instance?.Configuration ?? null;

            bool alwaysShowJustWatch = ( config != null ) ? await config.AlwaysShowJustWatchAsync( user, ( isEpisode ?? true ) ? EReportType.eTVReport : EReportType.eMovieReport ).ConfigureAwait( false ) : true;

            string[] tmp = retVal.DisplayName.SortBy.Split( '-' );
            string primName = string.Empty;
            string secName = string.Empty;
            if( tmp.Count() > 0 )
                primName = tmp[ 0 ].Trim();
            if( isEpisode != null && isEpisode.Value )
            {
                if( tmp.Count() > 1 )
                    secName = tmp[ 1 ].Trim();
            }

            List<StreamingProvider> providerInfos = await db.GetStreamingProvidersAsync( streamingProviders, alwaysShowJustWatch, isoCode, primName, secName, locked ).ConfigureAwait( false );

            int depth = 0;
            string html = HelperFuncs.addToHtml( depth++, "<ul>" );
            List<string> providerNames = [];
            int maxNumProviders = ( config != null ) ? await config.MaxNumStreamingProvidersAsync( user, ( isEpisode ?? true ) ? EReportType.eTVReport : EReportType.eMovieReport ).ConfigureAwait( false ) : 3;
            for( int ii = 0; ( ( maxNumProviders == -1 ) || ( providerNames.Count < maxNumProviders ) ) && ii < providerInfos.Count(); ++ii )
            {
                StreamingProvider provider = providerInfos[ ii ];
                string? providerUrl = provider.TargetUrl();
                if( providerUrl == null )
                    continue;

                providerNames.Add( provider.ProviderName );

                string htmlTemplate =
                    "<a is=\"emby-linkbutton\" target=\"_blank\" referrerpolicy=\"no-referrer\" rel=\"noopener noreferrer\" href=\"<TARGET_URL>\" class=\"emby-button emby-button-focusscale\">" +
                    "   <TARGET_TEXT>" +
                    "</a>";
                (string? imageUrl, string? itemText, string? itemUrl) = provider.ImageUrl( targetUrl: providerUrl, targetHtml: htmlTemplate, imageHeight: "45px", showImage: await Plugin.Instance!.Configuration.ShowImagesAsync( user, ( isEpisode ?? true ) ? EReportType.eTVReport : EReportType.eMovieReport ).ConfigureAwait( false ) );
                html += HelperFuncs.addToHtml( depth++, "<li>" );
                html += HelperFuncs.addToHtml( depth, itemUrl );
                html += HelperFuncs.addToHtml( --depth, "</li>" );
            }
            html += HelperFuncs.addToHtml( --depth, "</ul>" );

            retVal.StreamingProviders = new SortByText( providerNames.Join( ", " ), html );
            return retVal;
        }

        // if isEpisode is null its a series item, true its an episode item, false movie
        public static async Task<MediaItemResponse?> CreateFromStatementRowAsync( User? user, IResultSet row, bool? isEpisode, string isoCode, EmbyInterfaces? embyInterfaces, Statistics2026DB db )
        {
            if( embyInterfaces == null )
                return null;

            int col = 0;
            bool isMissing = row.GetBoolean( col++ );
            string title = CleanSortName( row.GetString( col++ ) );
            string sortName = row.GetString( col++ );

            DateTimeOffset premiereDate = HelperFuncs.ReadDateTime( row.GetString( col++ ) ) ?? DateTimeOffset.MinValue;
            string studioNames = HelperFuncs.JsonToStringArray( row.GetString( col++ ) ).Join( ", " );
            string streamingProvidersString = row.GetString( col++ );

            string resolutionDetail = row.GetString( col++ ); // blank for missing
            string codec = row.GetString( col++ ); // blank for missing
            string dolbyVisionProfile = row.GetString( col++ ); // blank for missing
            string subtitleCodec = row.GetString( col++ ); // blank for missing
            string serverLocation = row.GetString( col++ ); // blank for missing
            string itemId = row.GetString( col++ ); // blank for missing
            string itemImageUrl = row.GetString( col++ ); // blank for missing
            string validation = row.GetString( (int)EMediaTableResponseColumns.eValidation );  // blank for missing none 
            var retVal = new MediaItemResponse();
            retVal.DisplayName = new SortByText( title );
            retVal.PremiereDate = ( premiereDate == DateTimeOffset.MinValue ) ? string.Empty : premiereDate.ToTZShortString( true, true );
            retVal.StudioNames = new SortByText( studioNames );

            retVal.ResolutionDetail = resolutionDetail;
            retVal.SubtitleCodec = subtitleCodec;
            retVal.Codec = codec;
            retVal.DolbyVisionProfile = dolbyVisionProfile;
            retVal.Validation = validation ?? string.Empty;
            if( retVal.Codec.IsNullOrEmpty() || ( retVal.Codec != "hevc" && retVal.Codec != "av1" ) )
                retVal.DolbyVisionProfile = string.Empty;
            retVal.ServerLocation = new SortByText( serverLocation );
            retVal.ItemId = itemId;
            if( itemId != null && !itemId.IsEmpty() )
                retVal.ItemUrl = GetItemImageUrl.ItemHtmlFromItemId( itemId, itemImageUrl, text: title, showImage: await Plugin.Instance!.Configuration.ShowImagesAsync( user, ( isEpisode ?? true ) ? EReportType.eTVReport : EReportType.eMovieReport ).ConfigureAwait( false ) );

            string parentInfoJSON = row.GetString( col++ );
            int seasonNum = row.GetInt( (int)EMediaTableResponseColumns.eSeasonNum );

            List<(string id, string name, string sortName, string displayText, string url)>? parentInfo = await GetParentInfoAsync( user, parentInfoJSON, isEpisode ).ConfigureAwait( false );

            if( parentInfo == null || parentInfo.Count == 0 )
            {
                if( isMissing )
                    return null;
            }
            if( isEpisode != null )
                retVal.setParentInfo( parentInfo! );

            if( isMissing && isEpisode != null )
            {
                (retVal, col) = await SetMissingDataAsync( user, retVal, row, col, premiereDate, isEpisode.Value ).ConfigureAwait( false );
                if( retVal == null )
                    return null;
            }
            retVal = await AddStreamingProvidersAsync( user, retVal, isEpisode, isoCode, streamingProvidersString, embyInterfaces, db, true ).ConfigureAwait( false );

            return retVal;
        }
    }
}
