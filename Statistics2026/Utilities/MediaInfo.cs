using Emby.Media.Common.Extensions;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Providers;
using ServiceStack;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Statistics2026.Utilities
{
    public class MediaInfo
    {
        private static ConcurrentDictionary<(string, bool isUserVideo, bool minimal), MediaInfo> sMediaInfoCache = [];
        private static DateTimeOffset? DateCacheCreated = null;
        private static object _mediaInfoPadlock = new object();

        private static string KeyForVideo( Video video )
        {
            return video.Id.ToString();
        }

        private static bool OutOfDate( Video video, MediaInfo mediaInfo )
        {
            if( video == null )
                return true;

            if( video.HasDateModifiedChanged( mediaInfo.DateItemModified ) )
                return true;

            if( ( video.Played != ( mediaInfo.IsPlayed ?? false ) ) || ( video.PlayCount != ( mediaInfo.PlayCount ?? 0 ) ) )
                return true;

            return false;
        }

        public MediaInfo() { }

        public static void ClearCache()
        {
            sMediaInfoCache.Clear();
            DateCacheCreated = null;
        }

        private static void SetCachedValue( MediaInfo mediaInfo )
        {
            if( mediaInfo.aOK )
            {
                (string ItemId, bool HasUserData, bool IsMinimal) cacheKey = (mediaInfo.ItemId, mediaInfo.HasUserData, mediaInfo.IsMinimal);
                sMediaInfoCache[ cacheKey ] = mediaInfo;
            }
        }

        private static bool sIgnoreCache = false;
        public static void ClearCacheEntry( Video video )
        {
            (string, bool UserDataSet, bool minimalOnly) cacheKey = (KeyForVideo( video ), video.UserDataSet, true);
            sMediaInfoCache.TryRemove( cacheKey, out _ );

            cacheKey = (KeyForVideo( video ), video.UserDataSet, false);
            sMediaInfoCache.TryRemove( cacheKey, out _ );
        }

        private static MediaInfo? GetCachedValue( Video video, bool minimalOnly )
        {
            if( sIgnoreCache )
            {
                return null;
            }

            lock( _mediaInfoPadlock )
            {
                if( DateCacheCreated == null || DateCacheCreated.Value.AddHours( 24 * 7 ) < DateTimeOffset.Now )
                {
                    sMediaInfoCache.Clear();
                    DateCacheCreated = DateTimeOffset.Now;
                }
            }

            (string, bool UserDataSet, bool minimalOnly) cacheKey = (KeyForVideo( video ), video.UserDataSet, minimalOnly);
            MediaInfo? cachedValue = null;
            if( !sMediaInfoCache.TryGetValue( cacheKey, out cachedValue ) )
            {
                sMediaInfoCache.TryGetValue( (KeyForVideo( video ), video.UserDataSet, !minimalOnly), out cachedValue );
            }

            if( cachedValue == null )
                return null;

            if( OutOfDate( video, cachedValue ) )
            {
                if( cachedValue.IsMinimal )
                    sMediaInfoCache.Remove( cacheKey, out MediaInfo? currValue );
                else
                    sMediaInfoCache.Remove( (KeyForVideo( video ), video.UserDataSet, false), out MediaInfo? currValue );
                return null;
            }

            if( minimalOnly || ( !minimalOnly && !cachedValue.IsMinimal ) )
                return cachedValue;

            string json = System.Text.Json.JsonSerializer.Serialize( cachedValue );
            MediaInfo? copy = System.Text.Json.JsonSerializer.Deserialize<MediaInfo>( json );
            if( copy == null )
                throw new Exception( "Problem deserializing" );
            copy.IsMinimal = false;

            return copy;
        }

        public static MediaInfo CreateMinimal( ILogger logger, Video video )
        {
            return CreateMinimal( logger, video, true );
        }

        private static MediaInfo CreateMinimal( ILogger logger, Video video, bool minimalOnly )
        {
            MediaInfo? cachedValue = GetCachedValue( video, minimalOnly );
            if( cachedValue != null )
                return cachedValue;

            var retVal = new MediaInfo() { IsMinimal = true };
            retVal.aOK = false;
            if( video == null )
                return retVal;

            (string? primaryName, string? secondaryName, string? descName) = GetDescName( video );
            retVal.ItemId = video.Id.ToString();
            retVal.DescriptiveName = descName;
            retVal.PrimaryName = primaryName;
            retVal.SecondaryName = secondaryName;
            retVal.SortName = video.SortName;
            retVal.IsEpisode = video is Episode;
            retVal.NumEpisodes = numEpisodes( video );
            retVal.IsTVSpecial = isTVSpecial( video );
            retVal.SeriesId = seriesId( video );
            retVal.RunTimeTicks = video.RunTimeTicks ?? 0;
            retVal.DateItemModified = video.DateModified;
            retVal.HasUserData = video.UserDataSet;
            retVal.PlayCount = null;
            retVal.IsPlayed = null;
            retVal.TotalTicksPlayed = null;
            if( video.UserDataSet )
            {
                retVal.PlayCount = video.PlayCount;
                retVal.IsPlayed = video.Played;
                retVal.TotalTicksPlayed = 0;

                int playCount = retVal.PlayCount ?? 0;
                bool isPlayed = retVal.IsPlayed ?? false;
                if( isPlayed && ( playCount > 0 ) )
                {
                    int playCountDivider = Plugin.Instance!.Configuration.systemSettings.playCountDivider;
                    double playCountDb = ( 1.0 * video.PlayCount ) / ( 1.0 * playCountDivider );
                    int computedPlayCount = (int)Math.Round( playCountDb );
                    if( video.PlayCount > 0 && computedPlayCount == 0 )
                        computedPlayCount = 1;
                    retVal.TotalTicksPlayed = ( computedPlayCount * video.RunTimeTicks );
                }
            }

            if( video is Episode episode )
            {
                retVal.Season = video.ParentIndexNumber ?? 0;
                retVal.Episode = video.IndexNumber ?? 0;
                retVal.ListDisplayName = GetDisplayName( retVal.PrimaryName, secondaryName, retVal.Season, retVal.Episode );
                if( episode.Series != null )
                {
                    retVal.SortName = episode.Series.SortName + " - " + episode.SortName;
                    retVal.SeriesImageUrl = GetItemImageUrl.ItemImageUrlFromItem( episode.Series, logger );
                    if( retVal.PremiereDate == null && episode.Series.PremiereDate.HasValue )
                    {
                        retVal.PremiereDate = episode.Series.PremiereDate.Value;
                    }
                }
            }
            else
            {
                retVal.ListDisplayName = retVal.PrimaryName;
            }
            retVal.aOK = !string.IsNullOrWhiteSpace( retVal.ItemId ) && ( retVal.RunTimeTicks != 0 );

            SetCachedValue( retVal );

            if( minimalOnly )
                return retVal;

            string json = System.Text.Json.JsonSerializer.Serialize( retVal );
            MediaInfo? copy = System.Text.Json.JsonSerializer.Deserialize<MediaInfo>( json );
            if( copy == null )
                throw new Exception( "Problem deserializing" );
            return copy;
        }

        public static MediaInfo Create( ILogger logger, ILibraryManager libManager, Video video )
        {
            MediaInfo? cachedValue = GetCachedValue( video, false );
            if( cachedValue != null )
                return cachedValue;

            MediaInfo retVal = CreateMinimal( logger, video, false );
            if( !retVal.aOK || ( retVal.aOK && !retVal.IsMinimal ) )
                return retVal;
            retVal.IsMinimal = false;

            List<MediaStream> mediaStreams = video.GetMediaStreams();
            MediaStream? videoStream = mediaStreams.FirstOrDefault( s => s != null && s.Type == MediaStreamType.Video );

            (retVal.ResolutionBase, retVal.ResolutionWidth, retVal.ResolutionHeight) = GetMediaResolution( videoStream );

            string codec = videoStream?.Codec ?? "Unknown";
            string dvProfile = GetDolbyVisionProfile( videoStream );

            MediaStream? subtitleStream = mediaStreams.FirstOrDefault( s => s != null && s.Type == MediaStreamType.Subtitle );
            (string subtitleCodec, bool subtitleCodecBinary) = GetSubtitleCodec( subtitleStream );

            retVal.StartYear = video.ProductionYear?.ToString() ?? "Unknown";
            retVal.Season = video.ParentIndexNumber ?? -1;
            retVal.Episode = video.IndexNumber ?? -1;
            retVal.Codec = codec;
            retVal.DolbyVisionProfile = dvProfile;
            retVal.SubtitleCodec = subtitleCodec;
            retVal.SubtitleCodecBinary = subtitleCodecBinary;
            retVal.StudioNames = studioNames( video );
            retVal.Genres = genres( video );
            retVal.ActorIds = actorIds( video, libManager );
            retVal.Rating = communityRating( video );

            retVal.ServerLocation = video.Path ?? "Unknown";
            retVal.FileSize = video.Size;
            if( video.PremiereDate.HasValue )
                retVal.PremiereDate = video.PremiereDate.Value;

            retVal.ImageUrl = GetItemImageUrl.ItemImageUrlFromItem( video );

            if( retVal.PremiereDate == null )
            {
                BaseItem? curr = video;
                while( curr != null && curr.PremiereDate == null )
                {
                    curr = curr.Parent;
                }
                if( curr != null && curr.PremiereDate != null )
                {
                    retVal.PremiereDate = curr.PremiereDate.Value;
                }
            }

            string verboseMsg = string.Empty;
            if( retVal.IsEpisode && !retVal.IsTVSpecial )
            {
                (retVal.Validation, verboseMsg) = ValidateSeasonAndEpisode( video as Episode );
            }
            else if( !retVal.IsEpisode && ( video is Movie ) )
            {
                // movie validation???
            }
            if( verboseMsg.Length > 0 )
            {
                logger.Debug( $"Episode validation issue for {retVal.DescriptiveName}: {retVal.ServerLocation} - '{verboseMsg}'" );
            }

            retVal.TotalBitrate = video!.TotalBitrate;
            retVal.DateAdded = video!.DateCreated;

            retVal.aOK = !string.IsNullOrWhiteSpace( retVal.ItemId ) && ( retVal.RunTimeTicks != 0 );
            SetCachedValue( retVal );
            return retVal;
        }

        public static string[] studioNames( Video video )
        {
            string[] retVal = video.Studios;
            if( video is not Episode episode )
                return retVal;

            Series series = episode.Series;
            if( series != null )
            {
                retVal = series.Studios;
            }

            return retVal;
        }

        public static string[] genres( Video video )
        {
            string[] retVal = video.Genres;
            if( video is Episode episode )
            {
                Series series = episode.Series;
                if( series != null )
                {
                    retVal = series.Genres;
                }
            }
            return retVal;
        }

        public static string[] actorIds( Video video, ILibraryManager libraryManager )
        {
            Person[] actors = EmbyHelperFuncs.GetActorsForVideo( video, libraryManager );
            string[] retVal = actors.Select( person => person.Id.ToString() ).ToArray();

            return retVal;
        }

        public static double communityRating( Video video )
        {
            double retVal = video.CommunityRating ?? 0.0;
            if( video is not Episode episode )
                return retVal;

            Series series = episode.Series;
            if( series != null )
            {
                retVal = series.CommunityRating ?? 0.0;
            }

            return retVal;
        }

        public static string seriesId( Video video )
        {
            if( video is Episode episode )
            {
                return episode.Series != null ? episode.Series.Id.ToString() : string.Empty;
            }
            else
                return string.Empty;
        }


        public static bool isTVSpecial( RemoteSearchResult result )
        {
            return ( result.SortParentIndexNumber ?? result.ParentIndexNumber ) == 0;
        }

        private static readonly HashSet<string> sExtraFolderNames = new HashSet<string>( StringComparer.OrdinalIgnoreCase )
            {
                "season 00",
                "season 0",
                "extras",
                "specials",
                "shorts",
                "scenes",
                "featurettes",
                "behind the scenes",
                "deleted scenes",
                "interviews",
                "trailers"
            };

        public static bool isTVSpecial( Video? video )
        {
            if( video == null )
                return false;

            if( video is not Episode episode )
                return false;

            if( ( episode.SortParentIndexNumber ?? episode.ParentIndexNumber ?? -1 ) == 0 )
                return true;

            if( ( episode.ExtraType != null ) )
                return true;

            if( string.IsNullOrEmpty( video.Path ) )
                return false;

            string directoryPath = Path.GetDirectoryName( video.Path );
            while( !string.IsNullOrEmpty( directoryPath ) )
            {
                string folderName = Path.GetFileName( directoryPath );
                if( !string.IsNullOrEmpty( folderName ) && sExtraFolderNames.Contains( folderName.ToLower() ) )
                {
                    return true;
                }

                directoryPath = Path.GetDirectoryName( directoryPath );
            }

            return false;
        }

        public static int numEpisodes( Video video )
        {
            if( video is not Episode episode )
                return 0;


            int retVal = 1;
            if( episode.IndexNumber != null && episode.IndexNumberEnd != null )
            {
                int start = episode.IndexNumber ?? -1;
                int end = episode.IndexNumberEnd ?? start;
                retVal = end - start + 1;
            }

            return retVal;
        }

        public static string GetDisplayName( Video? video )
        {
            if( video == null )
                return string.Empty;

            string retVal = video.Name;
            var episode = video as Episode;
            if( episode == null )
                return video.Name;

            string primName = episode.SeriesName;
            string secName = episode.Name;
            int season = video.ParentIndexNumber ?? -1;
            int episodeNum = video.IndexNumber ?? -1;

            return GetDisplayName( primName, secName, season, episodeNum );
        }

        public static string GetDisplayName( string primaryName, string secondaryName, int season, int episode )
        {
            if( ( season >= 0 ) && ( episode >= 0 ) && !string.IsNullOrWhiteSpace( secondaryName ) )
                return $"{primaryName} - S{season:D2}E{episode:D2} - {secondaryName}";
            return primaryName;
        }

        public static (string primaryName, string secondaryName, string descName) GetDescName( BaseItem item )
        {
            if( item is Video video )
            {
                return GetDescName( video );
            }
            return (item.Name, string.Empty, item.Name);
        }

        public static (string primaryName, string secondaryName, string descName) GetDescName( Video video )
        {
            string primaryName = video.Name;
            string secondaryName = video.Name;
            string descName = video.Name;
            if( video is Episode episode )
            {
                primaryName = episode.SeriesName;
                descName = primaryName + " - " + secondaryName;
            }
            else
            {
                secondaryName = string.Empty;
            }

            return (primaryName, secondaryName, descName);
        }

        private static (string name, int width, int height) GetMediaResolution( MediaStream? typeInfo )
        {
            if( typeInfo == null || typeInfo.Width == null || typeInfo.Height == null )
                return (Constants.NoResolution, 0, 0);

            int width = typeInfo.Width.Value;

            if( width >= 1281 && width <= 1920 )
                return (Constants.HD, typeInfo.Width.Value, typeInfo.Height.Value);
            if( width >= 3841 && width <= 7680 )
                return (Constants._8k, typeInfo.Width.Value, typeInfo.Height.Value);
            if( width >= 1921 && width <= 3840 )
                return (Constants._4k, typeInfo.Width.Value, typeInfo.Height.Value);
            if( width >= 1200 && width <= 1280 )
                return (Constants._720p, typeInfo.Width.Value, typeInfo.Height.Value);
            //if (width < 1200)
            return (Constants.SD, typeInfo.Width.Value, typeInfo.Height.Value);
        }

        private static string GetDolbyVisionProfile( MediaStream? mediaStream )
        {
            if( mediaStream == null )
                return Constants.MissingVideoStream;

            if( mediaStream.Profile == null )
                return Constants.UnknownDolbyProfile;

            string codec = mediaStream.Codec.ToUpper();
            if( string.IsNullOrWhiteSpace( codec ) )
                return Constants.MissingVideoStream;

            if( codec != Constants.HEVC && codec != Constants.AV1 )
                return Constants.NonDolbyVisionCompatibleCodec;

            string dvProfile = mediaStream.ExtendedVideoSubTypeDescription;
            return dvProfile.ToLower() == "none" ? Constants.NoDolbyProfile : dvProfile;
        }

        private static (string codec, bool binary) GetSubtitleCodec( MediaStream? mediaStream )
        {
            if( mediaStream == null )
                return (Constants.MissingSubtitleStream, false);

            string codec = mediaStream.Codec.ToUpper();
            if( string.IsNullOrWhiteSpace( codec ) )
                return (Constants.MissingSubtitleStream, false);

            return (codec, !mediaStream.IsTextSubtitleStream);
        }


        // Matches "- S03E16 -", "- S03E16-E18 -", "- S03E16E17 -", "- S03E16,E18,E20 -", or "- S04E23"
        private static readonly Regex SeasonEpisodeRegex = new Regex(
            @"-\s*S(?<season>\d+)(?<episodes>E\d+(?:(?:-|,)?E\d+)*)\s*(?:-|$)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled );

        // Extracts individual E-prefixed numbers (and any preceding '-' to detect ranges)
        private static readonly Regex EpisodeTokenRegex = new Regex(
            @"(?<range>-)?E(?<num>\d+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled );

        public static (int season, List<int> episodes)? ParseSeasonAndEpisodes( string filePath )
        {
            var episodes = new List<int>();

            if( string.IsNullOrWhiteSpace( filePath ) )
            {
                return null;
            }

            string nameWithoutExtension = Path.GetFileNameWithoutExtension( filePath );

            Match match = SeasonEpisodeRegex.Match( nameWithoutExtension );
            if( !match.Success )
            {
                return null;
            }

            int season = int.Parse( match.Groups[ "season" ].Value );
            string episodeBlock = match.Groups[ "episodes" ].Value;

            foreach( Match token in EpisodeTokenRegex.Matches( episodeBlock ) )
            {
                int episodeNum = int.Parse( token.Groups[ "num" ].Value );

                if( token.Groups[ "range" ].Success && episodes.Count > 0 )
                {
                    // Format: ...-EZZ -> Fill continuous range from the previous episode up to ZZ
                    int previousEpisode = episodes[ episodes.Count - 1 ];
                    for( int currentEp = previousEpisode + 1; currentEp <= episodeNum; currentEp++ )
                    {
                        episodes.Add( currentEp );
                    }
                }
                else
                {
                    // Format: EXX, ,EYY, or EYYEZZ -> Add individual episode
                    episodes.Add( episodeNum );
                }
            }

            return (season, episodes);
        }

        static private (int season, List<int> episodes)? SeasonAndEpisodesFromNFO( Episode episode )
        {
            string nfoPath = Path.ChangeExtension( episode.Path, ".nfo" );
            if( !File.Exists( nfoPath ) )
            {
                return null;
            }

            int? season = null;
            List<int> episodes = [];
            XDocument doc = XDocument.Load( nfoPath );
            foreach( XElement episodeDetailNode in doc.Descendants( "episodedetails" ) )
            {
                //XElement? root = doc.Element( "episodedetails" );

                // Cast directly to int? (returns null if missing instead of throwing)
                int? seasonNum = (int?)episodeDetailNode.Element( "season" );
                int? episodeNum = (int?)episodeDetailNode.Element( "episode" );

                if( seasonNum == null || episodeNum == null )
                {
                    continue;
                }
                if( season == null )
                {
                    season = seasonNum;
                }
                else if( season != seasonNum )
                {
                    // If multiple episodes are listed, ensure they all have the same season number
                    throw new InvalidDataException( $"Inconsistent season numbers in NFO file: {nfoPath}" );
                }

                episodes.Add( episodeNum.Value );
            }
            if( season == null )
                return null;

            return (season.Value, episodes);
        }

        static private (string html, string verbose) ValidateSeasonAndEpisode( Episode? episode )
        {
            if( episode == null )
                return (string.Empty, string.Empty);

            (int season, List<int> episodes)? fromNFO = null;
            (int season, List<int> episodes)? fromFileName = null;
            (int season, List<int> episodes) inDB = (episode.ParentIndexNumber ?? 0, new List<int>());

            if( episode.IndexNumber != null )
            {
                inDB.episodes.Add( episode.IndexNumber.Value );
                if( episode.IndexNumberEnd != null )
                {
                    for( int ii = episode.IndexNumber.Value + 1; ii <= episode.IndexNumberEnd.Value; ++ii )
                    {
                        inDB.episodes.Add( ii );
                    }
                }
            }

            try
            {
                fromNFO = SeasonAndEpisodesFromNFO( episode );
                fromFileName = ParseSeasonAndEpisodes( episode.Path );
            }
            catch
            {
            }

            List<string> htmlList = [];
            string verbose = string.Empty;
            if( fromNFO == null && fromFileName != null )
            {
                htmlList.Add( "Invalid or Missing NFO" );
                verbose = $"Unable to parse season and episode information for '{episode.Name}' from NFO.";
            }
            else if( fromNFO != null && fromFileName == null )
            {
                htmlList.Add( "Invalid Filename" );
                verbose = $"Unable to parse season and episode information for '{episode.Name}' from filename.";
            }
            else if( fromNFO != null && fromFileName != null )
            {
                void compareData( (int season, List<int> episodes) lhs, string lhsName, (int season, List<int> episodes) rhs, string rhsName, ref List<string> htmlList, ref List<string> verboseList )
                {
                    string verbose = string.Empty;
                    if( lhs.season != rhs.season )
                    {
                        htmlList.Add( $"Season mismatch between {lhsName}: [{lhs.season}] and {rhsName}: [{rhs.season}]. " );
                        verbose += $"Season mismatch for episode '{episode.Name}': {lhsName} season {lhs.season}, {rhsName} season {rhs.season}. ";
                    }
                    lhs.episodes.Sort();
                    rhs.episodes.Sort();
                    if( lhs.episodes.Count != rhs.episodes.Count || !lhs.episodes.SequenceEqual( rhs.episodes ) )
                    {
                        string lhsEpisodes = string.Join( ", ", lhs.episodes );
                        string rhsEpisodes = string.Join( ", ", rhs.episodes );
                        htmlList.Add( $"Episodes are different: {lhsName}: [{lhsEpisodes}] {rhsName}: [{rhsEpisodes}]" );
                        verbose += $"Episode mismatch for episode '{episode.Name}': {lhsName} episodes [{lhsEpisodes}], {rhsName} episodes [{rhsEpisodes}].";
                    }

                    if( !string.IsNullOrWhiteSpace( verbose ) )
                        verboseList.Add( verbose );
                }

                List<string> verboseList = [];
                compareData( fromNFO.Value, "NFO", fromFileName.Value, "FileName", ref htmlList, ref verboseList );
                compareData( fromNFO.Value, "NFO", inDB, "DB", ref htmlList, ref verboseList );
                compareData( inDB, "DB", fromFileName.Value, "FileName", ref htmlList, ref verboseList );

                verbose = verboseList.Join( ", " );
            }

            string html = string.Empty;
            if( htmlList.Count > 0 )
            {
                html = "<ul>";
                foreach( string curr in htmlList )
                {
                    html += $"<li>{curr}</li>";
                }
                html += "</ul>";
            }
            return (html, verbose);
        }

        public int? PlayCount { get; set; }
        public bool? IsPlayed { get; set; }
        public long? TotalTicksPlayed { get; set; }

        public string ItemId { get; set; } = string.Empty;
        public string DescriptiveName { get; set; } = string.Empty;
        public string PrimaryName { get; set; } = string.Empty;// movie title or series name
        public string ListDisplayName { get; set; } = string.Empty;// name suitible for displaying

        public string SortName { get; set; } = string.Empty;
        public string SecondaryName { get; set; } = string.Empty; // episode name
        public string StartYear { get; set; } = string.Empty; // release year for movies, year of the of the first season of the TV show

        public bool IsEpisode { get; set; } = false;
        public bool IsTVSpecial { get; set; } = false;
        public string SeriesId { get; set; } = string.Empty;
        public string? SeriesImageUrl { get; set; } = null;
        public int Season { get; set; } = 0;
        public int Episode { get; set; } = 0;
        public int NumEpisodes { get; set; } = 1;

        public string ResolutionBase { get; set; } = string.Empty;// just SD/HD/4k/8k etc
        public int ResolutionHeight { get; set; } = 0;// just SD/HD/4k/8k etc
        public int ResolutionWidth { get; set; } = 0;// just SD/HD/4k/8k etc
        public string Codec { get; set; } = string.Empty;
        public string DolbyVisionProfile { get; set; } = string.Empty;
        public string SubtitleCodec { get; set; } = string.Empty;
        public bool SubtitleCodecBinary { get; set; } = false;
        public string[] StudioNames { get; set; } = { };
        public string[] Genres { get; set; } = { };
        public string[] ActorIds { get; set; } = { };
        public string ServerLocation { get; set; } = string.Empty;
        public long FileSize { get; set; } = 0;
        public string? ImageUrl { get; set; } = null;
        public long RunTimeTicks { get; set; } = 0;
        public double Rating { get; set; } = 0.0;
        public long TotalBitrate { get; set; } = 0;
        public DateTimeOffset? PremiereDate { get; set; } = null;
        public DateTimeOffset? DateAdded { get; set; } = null;
        public bool aOK { get; set; } = false;
        public DateTimeOffset DateItemModified { get; set; } = DateTimeOffset.MinValue;

        public bool IsMinimal { get; set; } = false;
        public bool HasUserData { get; set; } = false;
        public string Validation { get; set; } = string.Empty;
    }
}
