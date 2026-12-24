using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Plugins;
using ServiceStack;
using Statistics2026.Utilities;
using System.Reflection;

namespace Statistics2026.Configuration
{
    public class ConfigSettings : IEquatable<ConfigSettings>
    {
        public bool beenConfigured { get; set; } = false;

        public bool trackUserWatchData { get; set; } = true;
        public bool trackActors { get; set; } = true;
        public bool trackMissingEpisodes { get; set; } = true;
        public bool trackCollections { get; set; } = true;
        public bool trackMissingMovies { get; set; } = true;
        public bool provideStreamingInfo { get; set; } = true;

        public static bool operator ==( ConfigSettings? left, ConfigSettings? right )
        {
            if( ReferenceEquals( left, right ) )
                return true;
            if( left is null || right is null )
                return false;
            return left.Equals( right );
        }
        public static bool operator !=( ConfigSettings? left, ConfigSettings? right ) => !( left == right );

        public bool Equals( ConfigSettings? rhs )
        {
            if( rhs is null )
                return false;

            if( ReferenceEquals( this, rhs ) )
                return true;

            return 
                trackUserWatchData == rhs.trackUserWatchData
                && trackActors == rhs.trackActors
                && trackMissingEpisodes == rhs.trackMissingEpisodes
                && trackCollections == rhs.trackCollections
                && trackMissingMovies == rhs.trackMissingMovies
                && provideStreamingInfo == rhs.provideStreamingInfo
                ;
        }

        public override bool Equals( object? obj ) => Equals( obj as ConfigSettings );

        public override int GetHashCode()
        {
            int hash = 17;
            hash = ( hash * 23 ) + beenConfigured.GetHashCode();
            hash = ( hash * 23 ) + trackUserWatchData.GetHashCode();
            hash = ( hash * 23 ) + trackActors.GetHashCode();
            hash = ( hash * 23 ) + trackMissingEpisodes.GetHashCode();
            hash = ( hash * 23 ) + trackCollections.GetHashCode();
            hash = ( hash * 23 ) + trackMissingMovies.GetHashCode();
            hash = ( hash * 23 ) + provideStreamingInfo.GetHashCode();
            return hash;
        }

        public void CopyData( ConfigSettings dataSource )
        {
            beenConfigured = dataSource.beenConfigured;
            trackUserWatchData = dataSource.trackUserWatchData;
            trackActors = dataSource.trackActors;
            trackMissingEpisodes = dataSource.trackMissingEpisodes;
            trackCollections = dataSource.trackCollections;
            trackMissingMovies = dataSource.trackMissingMovies;
            provideStreamingInfo = dataSource.provideStreamingInfo;
        }
    }

    public class TableInfoEntry
    {
        public string TableId { get; set; } = string.Empty;
        public string SortBy { get; set; } = string.Empty;
        public string SortOrder { get; set; } = string.Empty;
        public string ExtraFilter { get; set; } = string.Empty;
        public int PageSize { get; set; } = 0;
        public List<string> ColumnOrder { get; set; } = [];

        public TableInfoEntry Clone() => new()
        {
            TableId = TableId,
            SortBy = SortBy,
            SortOrder = SortOrder,
            ExtraFilter = ExtraFilter,
            PageSize = PageSize
        };
    }

    public class SystemSettings
    {
        public bool disableOODChecks { get; set; } = false;
        public bool showDebugInfo { get; set; } = false;
        public bool showDiagnosticInfo { get; set; } = false;
        public bool showLastRunInfo { get; set; } = false;
        public bool resetPlayCount { get; set; } = false;
        public int playCountDivider { get; set; } = 3;
        public bool resetDBState { get; set; } = false;
        public int numMostActiveUsers { get; set; } = 5;
        public bool showUnknownDVProfiles { get; set; } = false;
        public bool showAllResolutions { get; set; } = false;

        public void CopyData( SystemSettings dataSource )
        {
            resetPlayCount = dataSource.resetPlayCount;
            playCountDivider = dataSource.playCountDivider;
            resetDBState = dataSource.resetDBState;
            disableOODChecks = dataSource.disableOODChecks;
            showDebugInfo = dataSource.showDebugInfo;
            showDiagnosticInfo = dataSource.showDiagnosticInfo;
            showLastRunInfo = dataSource.showLastRunInfo;
            showUnknownDVProfiles = dataSource.showUnknownDVProfiles;
            showAllResolutions = dataSource.showAllResolutions;
            numMostActiveUsers = dataSource.numMostActiveUsers;
        }
    }

    public class MovieSettings : IEquatable<MovieSettings>
    {
        public int numDaysForMovieStreaming { get; set; } = 90;
        public bool showSearchTheMovieDB { get; set; } = true;

        public List<string> searchLocations { get; set; } = [];

        public bool showFilteredMissingSummaries { get; set; } = true;
        public bool alwaysShowJustWatch { get; set; } = true;
        public int maxNumStreamingProviders { get; set; } = 3;

        // a list of regular expressions, if the Collection name matches, the movie is NOT listed as missing
        // note, the db is complete just what is shown is changed
        public List<string> CollectionFiltersForMissingMovies { get; set; } = [];

        public bool showImages { get; set; } = true;
        public int numWatchedToReport { get; set; } = 5;
        public int numTiedToReport { get; set; } = 5;
        public int numGenresToReport { get; set; } = 5;
        public int numActorsToReport { get; set; } = 5;

        public static bool operator ==( MovieSettings? left, MovieSettings? right )
        {
            if( ReferenceEquals( left, right ) )
                return true;
            if( left is null || right is null )
                return false;
            return left.Equals( right );
        }
        public static bool operator !=( MovieSettings? left, MovieSettings? right ) => !( left == right );

        public override bool Equals( object? obj ) => Equals( obj as MovieSettings );
        public bool Equals( MovieSettings? other )
        {
            if( other is null )
                return false;

            if( ReferenceEquals( this, other ) )
                return true;

            bool searchLocationsEqual = ReferenceEquals( searchLocations, other.searchLocations )
                || ( searchLocations is not null
                     && other.searchLocations is not null
                     && searchLocations.SequenceEqual( other.searchLocations ) );

            bool collectionFiltersEqual = ReferenceEquals( CollectionFiltersForMissingMovies, other.CollectionFiltersForMissingMovies )
                || ( CollectionFiltersForMissingMovies is not null
                     && other.CollectionFiltersForMissingMovies is not null
                     && CollectionFiltersForMissingMovies.SequenceEqual( other.CollectionFiltersForMissingMovies ) );

            return AnalysisEquals( other )
                && showSearchTheMovieDB == other.showSearchTheMovieDB
                && searchLocationsEqual
                && showFilteredMissingSummaries == other.showFilteredMissingSummaries
                && alwaysShowJustWatch == other.alwaysShowJustWatch
                && maxNumStreamingProviders == other.maxNumStreamingProviders
                && collectionFiltersEqual
                && showImages == other.showImages
                && numWatchedToReport == other.numWatchedToReport
                && numTiedToReport == other.numTiedToReport
                && numGenresToReport == other.numGenresToReport
                && numActorsToReport == other.numActorsToReport
                ;
        }

        public bool AnalysisEquals( MovieSettings? other )
        {
            if( other is null )
                return false;

            return ( numDaysForMovieStreaming == other.numDaysForMovieStreaming );
        }

        public override int GetHashCode()
        {
            int hash = 17;

            hash = ( hash * 23 ) + numDaysForMovieStreaming.GetHashCode();
            hash = ( hash * 23 ) + showSearchTheMovieDB.GetHashCode();
            if( searchLocations is not null )
            {
                foreach( string location in searchLocations )
                {
                    if( string.IsNullOrWhiteSpace( location ) )
                        continue;

                    hash = ( hash * 23 ) + location.GetHashCode();
                }
            }

            hash = ( hash * 23 ) + showFilteredMissingSummaries.GetHashCode();
            hash = ( hash * 23 ) + alwaysShowJustWatch.GetHashCode();
            hash = ( hash * 23 ) + maxNumStreamingProviders.GetHashCode();
            if( CollectionFiltersForMissingMovies is not null )
            {
                foreach( string location in CollectionFiltersForMissingMovies )
                {
                    if( string.IsNullOrWhiteSpace( location ) )
                        continue;
                    hash = ( hash * 23 ) + location.GetHashCode();
                }
            }
            hash = ( hash * 23 ) + showImages.GetHashCode();
            hash = ( hash * 23 ) + numWatchedToReport.GetHashCode();
            hash = ( hash * 23 ) + numTiedToReport.GetHashCode();
            hash = ( hash * 23 ) + numGenresToReport.GetHashCode();
            hash = ( hash * 23 ) + numActorsToReport.GetHashCode();

            return hash;
        }

        public void CopyData( MovieSettings dataSource )
        {
            numDaysForMovieStreaming = dataSource.numDaysForMovieStreaming;
            showSearchTheMovieDB = dataSource.showSearchTheMovieDB;

            searchLocations = [];
            if( dataSource.searchLocations != null )
                searchLocations.AddRange( dataSource.searchLocations );

            showFilteredMissingSummaries = dataSource.showFilteredMissingSummaries;
            alwaysShowJustWatch = dataSource.alwaysShowJustWatch;
            maxNumStreamingProviders = dataSource.maxNumStreamingProviders;

            CollectionFiltersForMissingMovies = [];
            if( dataSource.CollectionFiltersForMissingMovies != null )
                CollectionFiltersForMissingMovies.AddRange( dataSource.CollectionFiltersForMissingMovies );

            showImages = dataSource.showImages;
            numWatchedToReport = dataSource.numWatchedToReport;
            numTiedToReport = dataSource.numTiedToReport;
            numGenresToReport = dataSource.numGenresToReport;
            numActorsToReport = dataSource.numActorsToReport;
        }
    }

    public class TVSettings : IEquatable<TVSettings>
    {
        public int numDaysFutureForMissing { get; set; } = 0;
        public bool showSearchTheTVDB { get; set; } = true;
        public List<string> searchLocations { get; set; } = [];
        public bool showFilteredMissingSummaries { get; set; } = true;
        public bool reportOnMissingSpecials { get; set; } = false;
        public bool alwaysShowJustWatch { get; set; } = true;
        public int maxNumStreamingProviders { get; set; } = 3;
        public bool showImages { get; set; } = true;
        public int numWatchedToReport { get; set; } = 5;
        public int numTiedToReport { get; set; } = 5;
        public int numGenresToReport { get; set; } = 5;
        public int numActorsToReport { get; set; } = 5;

        public static bool operator ==( TVSettings? left, TVSettings? right )
        {
            if( ReferenceEquals( left, right ) )
                return true;
            if( left is null || right is null )
                return false;
            return left.Equals( right );
        }

        public static bool operator !=( TVSettings? left, TVSettings? right ) => !( left == right );

        public override bool Equals( object? obj ) => Equals( obj as TVSettings );
        public bool Equals( TVSettings? other )
        {
            if( other is null )
                return false;
            if( ReferenceEquals( this, other ) )
                return true;

            bool searchLocationsEqual = ReferenceEquals( searchLocations, other.searchLocations )
                || ( searchLocations is not null
                     && other.searchLocations is not null
                     && searchLocations.SequenceEqual( other.searchLocations ) );

            return AnalysisEquals( other )
                && showSearchTheTVDB == other.showSearchTheTVDB
                && searchLocationsEqual
                && showFilteredMissingSummaries == other.showFilteredMissingSummaries
                && alwaysShowJustWatch == other.alwaysShowJustWatch
                && maxNumStreamingProviders == other.maxNumStreamingProviders
                && showImages == other.showImages
                && numWatchedToReport == other.numWatchedToReport
                && numTiedToReport == other.numTiedToReport
                && numGenresToReport == other.numGenresToReport
                && numActorsToReport == other.numActorsToReport
                ;
        }

        public bool AnalysisEquals( TVSettings? other )
        {
            if( other is null )
                return false;

            return ( numDaysFutureForMissing == other.numDaysFutureForMissing )
                && ( reportOnMissingSpecials == other.reportOnMissingSpecials );
        }

        public override int GetHashCode()
        {
            int hash = 17;

            hash = ( hash * 23 ) + numDaysFutureForMissing.GetHashCode();
            hash = ( hash * 23 ) + showSearchTheTVDB.GetHashCode();

            if( searchLocations is not null )
            {
                foreach( string location in searchLocations )
                {
                    if( string.IsNullOrWhiteSpace( location ) )
                        continue;
                    hash = ( hash * 23 ) + location.GetHashCode();
                }
            }

            hash = ( hash * 23 ) + showFilteredMissingSummaries.GetHashCode();
            hash = ( hash * 23 ) + reportOnMissingSpecials.GetHashCode();
            hash = ( hash * 23 ) + alwaysShowJustWatch.GetHashCode();
            hash = ( hash * 23 ) + maxNumStreamingProviders.GetHashCode();
            hash = ( hash * 23 ) + showImages.GetHashCode();
            hash = ( hash * 23 ) + numWatchedToReport.GetHashCode();
            hash = ( hash * 23 ) + numTiedToReport.GetHashCode();
            hash = ( hash * 23 ) + numGenresToReport.GetHashCode();
            hash = ( hash * 23 ) + numActorsToReport.GetHashCode();

            return hash;
        }

        public void CopyData( TVSettings dataSource )
        {
            numDaysFutureForMissing = dataSource.numDaysFutureForMissing;
            showSearchTheTVDB = dataSource.showSearchTheTVDB;

            searchLocations = [];
            if( dataSource.searchLocations != null )
                searchLocations.AddRange( dataSource.searchLocations );

            showFilteredMissingSummaries = dataSource.showFilteredMissingSummaries;
            reportOnMissingSpecials = dataSource.reportOnMissingSpecials;
            alwaysShowJustWatch = dataSource.alwaysShowJustWatch;
            maxNumStreamingProviders = dataSource.maxNumStreamingProviders;

            // series/tv filters are stored in the DB

            showImages = dataSource.showImages;
            numWatchedToReport = dataSource.numWatchedToReport;
            numTiedToReport = dataSource.numTiedToReport;
            numGenresToReport = dataSource.numGenresToReport;
            numActorsToReport = dataSource.numActorsToReport;
        }
    }
    public class ReportSettings
    {
        public bool excludeAdmin { get; set; } = true;
        public bool hasConnectUserID { get; set; } = false;
        public bool showImages { get; set; } = true;
        public int numFavoriteYears { get; set; } = 5;
        public int numGenresToReport { get; set; } = 5;
        public int numLastSeenToReport { get; set; } = 5;
        public int numWatchedToReport { get; set; } = 5;
        public int numTiedToReport { get; set; } = 5;

        public bool useServerSeriesFilterDefaults { get; set; } = true;
        public bool useServerCollectionFilterDefaults { get; set; } = true;

        public void CopyData( ReportSettings dataSource )
        {
            hasConnectUserID = dataSource.hasConnectUserID;
            excludeAdmin = dataSource.excludeAdmin;
            showImages = dataSource.showImages;
            numFavoriteYears = dataSource.numFavoriteYears;
            numGenresToReport = dataSource.numGenresToReport;
            numLastSeenToReport = dataSource.numLastSeenToReport;
            numWatchedToReport = dataSource.numWatchedToReport;
            numTiedToReport = dataSource.numTiedToReport;
        }
    }

    public interface IDataForConfig
    {
        MovieSettings movieSettings { get; set; }
        TVSettings tvSettings { get; set; }
        ReportSettings reportSettings { get; set; }
    }

    public enum EReportType
    {
        eTVReport,
        eMovieReport,
        eUserReport
    };

    public static class DataForConfigExtensions
    {
        public async static Task<int> GetNumLastSeenToReportAsync( this IDataForConfig target, User? user )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            return target.reportSettings.numLastSeenToReport;
        }

        public async static Task<int> GetNumFavoriteYearsAsync( this IDataForConfig target, User? user )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            return target.reportSettings.numFavoriteYears;
        }

        public async static Task<bool> ShowImagesAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            switch( reportType )
            {
                case EReportType.eTVReport:
                    return target.tvSettings.showImages;
                case EReportType.eMovieReport:
                    return target.movieSettings.showImages;
                case EReportType.eUserReport:
                    return target.reportSettings.showImages;
            }
            return true;
        }

        public async static Task<List<string>> CollectionFiltersForMissingMoviesAsync( this IDataForConfig target, User? user )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }

            return target?.movieSettings.CollectionFiltersForMissingMovies ?? [];
        }

        public async static Task<List<string>> CustomSearchLocationsAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            switch( reportType )
            {
                case EReportType.eTVReport:
                    return target.tvSettings.searchLocations;
                case EReportType.eMovieReport:
                    return target.movieSettings.searchLocations;
            }
            return [];
        }

        public async static Task<bool> HasCustomSearchesAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            bool retVal = false;
            List<string> searchLocations = await target.CustomSearchLocationsAsync( user, reportType ).ConfigureAwait( false );
            for( int ii = 0; !retVal && ( ii < searchLocations.Count ); ++ii )
            {
                retVal = !string.IsNullOrWhiteSpace( searchLocations[ ii ] );
            }
            return retVal;
        }

        public async static Task<bool> ShowSearchTheMovieDBAsync( this IDataForConfig target, User? user )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            return target.movieSettings.showSearchTheMovieDB;
        }

        public async static Task<bool> ShowSearchTheTVDBAsync( this IDataForConfig target, User? user )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            return target.tvSettings.showSearchTheTVDB;
        }

        public async static Task<bool> AlwaysShowJustWatchAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            switch( reportType )
            {
                case EReportType.eTVReport:
                    return target.tvSettings.alwaysShowJustWatch;
                case EReportType.eMovieReport:
                    return target.movieSettings.alwaysShowJustWatch;
            }
            return true;
        }

        public async static Task<int> MaxNumStreamingProvidersAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            switch( reportType )
            {
                case EReportType.eTVReport:
                    return target.tvSettings.maxNumStreamingProviders;
                case EReportType.eMovieReport:
                    return target.movieSettings.maxNumStreamingProviders;
            }
            return 0;
        }

        public static async Task<int> NumGenresToReportAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }

            switch( reportType )
            {
                case EReportType.eTVReport:
                    return target.tvSettings.numGenresToReport;
                case EReportType.eMovieReport:
                    return target.movieSettings.numGenresToReport;
                case EReportType.eUserReport:
                    return target.reportSettings.numGenresToReport;
            }
            return 0;
        }

        public static async Task<int> NumActorsToReportAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            switch( reportType )
            {
                case EReportType.eTVReport:
                    return target.tvSettings.numActorsToReport;
                case EReportType.eMovieReport:
                    return target.movieSettings.numActorsToReport;
            }
            return 0;
        }

        public static async Task<int> NumWatchedToReportAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }

            switch( reportType )
            {
                case EReportType.eTVReport:
                    return target.tvSettings.numWatchedToReport;
                case EReportType.eMovieReport:
                    return target.movieSettings.numWatchedToReport;
                case EReportType.eUserReport:
                    return target.reportSettings.numWatchedToReport;
            }
            return 0;
        }

        public static async Task<int> NumTiedToReportAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }
            switch( reportType )
            {
                case EReportType.eTVReport:
                    return target.tvSettings.numTiedToReport;
                case EReportType.eMovieReport:
                    return target.movieSettings.numTiedToReport;
                case EReportType.eUserReport:
                    return target.reportSettings.numTiedToReport;

            }
            return 0;
        }

        public async static Task<bool> CanSearchAsync( this IDataForConfig target, User? user, EReportType reportType )
        {
            if( user != null )
            {
                target = await Plugin.Instance!.ConfigForUserAsync( user ).ConfigureAwait( false );
            }

            bool retVal = false;
            switch( reportType )
            {
                case EReportType.eTVReport:
                    retVal = target.tvSettings.showSearchTheTVDB;
                    break;
                case EReportType.eMovieReport:
                    retVal = target.movieSettings.showSearchTheMovieDB;
                    break;
            }

            List<string> searchLocations = await CustomSearchLocationsAsync( target, user, reportType ).ConfigureAwait( false );
            for( int ii = 0; !retVal && ( ii < searchLocations.Count ); ++ii )
            {
                retVal = !string.IsNullOrWhiteSpace( searchLocations[ ii ] );
            }
            return retVal;
        }

        public static void CopyData( this IDataForConfig target, IDataForConfig dataSource )
        {
            if( target == null || dataSource == null )
            {
                return;
            }

            target.movieSettings.CopyData( dataSource.movieSettings );
            target.tvSettings.CopyData( dataSource.tvSettings );
            target.reportSettings.CopyData( dataSource.reportSettings );
        }
    }

    public class PluginConfiguration : BasePluginConfiguration, IDataForConfig
    {
        public PluginConfiguration() { }

        public void UpdateBuildDateAndVersionInfo()
        {
            string gitHash = Assembly.GetExecutingAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split( '+' ).LastOrDefault() ?? String.Empty;
            gitHash = gitHash.Length >= 8 ? gitHash[ ..8 ] : gitHash;
            if( !gitHash.IsEmpty() )
                gitHash = "+" + gitHash;

            string newVersion = Plugin.Instance?.Version.ToString( 4 ) + gitHash ?? "<UNKNOWN>";
            string newBuildDate = HelperFuncs.ToDateTimeParamValue( BuildDateInfo.GetBuildDate() )!;

            if( ( newVersion != Version ) || ( newBuildDate != BuildDate ) )
            {
                Version = newVersion;
                BuildDate = newBuildDate;
                Plugin.Instance?.UpdateConfiguration( this );
            }
        }

        public string BuildDate { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;

        public ConfigSettings configSettings { get; set; } = new();
        public SystemSettings systemSettings { get; set; } = new();
        public MovieSettings movieSettings { get; set; } = new();
        public TVSettings tvSettings { get; set; } = new();
        public ReportSettings reportSettings { get; set; } = new();

        public bool ShowDebugInfo( EmbyInterfaces _ )
        {
            return systemSettings.showDebugInfo;
        }

        public bool ShowDiagnosticInfo( EmbyInterfaces embyInterfaces )
        {
            return systemSettings.showDiagnosticInfo && ShowDebugInfo( embyInterfaces ) && ( embyInterfaces.ConfigManager().CommonConfiguration?.EnableDebugLevelLogging ?? false );
        }
    }

    public class UserConfig : IDataForConfig
    {
        public string UserId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public List<TableInfoEntry> TableInfoEntries { get; set; } = [];

        public SystemSettings systemSettings { get; set; } = new();
        public MovieSettings movieSettings { get; set; } = new();
        public TVSettings tvSettings { get; set; } = new();
        public ReportSettings reportSettings { get; set; } = new();

        public void CopyData( UserConfig dataSource )
        {
            if( dataSource == null )
            {
                return;
            }

            ( (IDataForConfig)this ).CopyData( dataSource );

            TableInfoEntries = [];
            TableInfoEntries.AddRange( dataSource.TableInfoEntries.Select( entry => entry.Clone() ) );
        }
    }

}
